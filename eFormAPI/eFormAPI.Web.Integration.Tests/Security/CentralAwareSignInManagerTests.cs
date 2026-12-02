using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Hosting.Security;
using eFormAPI.Web.Infrastructure.Models.Auth;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Integration.Tests.Identity;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.Cache.AuthCache;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Security;

/// <summary>
/// The single password-check hook, over the REAL Identity store: a real UserManager, the
/// real hasher and the real lockout counter, with only my.microting.com substituted.
///
/// The claims under test are the ones the spec makes about the tenant mode (§8.3, §8.5,
/// §13.6): Local and unlinked users never reach my.microting.com; Shadow lets the local
/// hash decide and only measures; Central lets my.microting.com decide and falls back to
/// the local hash only when it cannot be reached; a stale central copy is answered
/// locally and re-pushed.
///
/// Fixture hygiene as in IdentityTestHost: GUID-unique addresses, the host deletes what
/// it created.
/// </summary>
[TestFixture]
public sealed class CentralAwareSignInManagerTests : DbTestFixture, IDisposable
{
    private const string RightPhrase = "Correct-horse-1";
    private const string WrongPhrase = "Other-horse-2";

    private IdentityTestHost _host;
    private ICentralIdentityClient _client;
    private IdentityModeOptions _mode;
    private MetricRecorder _metrics;
    private RecordingLogger<SignInManager<EformUser>> _log;

    [SetUp]
    public void BuildHost()
    {
        _client = Substitute.For<ICentralIdentityClient>();
        _mode = new IdentityModeOptions();
        var monitor = Substitute.For<IOptionsMonitor<IdentityModeOptions>>();
        monitor.CurrentValue.Returns(_ => _mode);
        _log = new RecordingLogger<SignInManager<EformUser>>();

        _host = new IdentityTestHost(DbContext, services =>
        {
            services.AddSingleton(_client);
            services.AddSingleton(monitor);
            services.AddSingleton<ILogger<SignInManager<EformUser>>>(_log);
        });
        _metrics = new MetricRecorder(CentralLoginMetrics.MeterName);
    }

    [TearDown]
    public async Task DisposeHost()
    {
        _metrics.Dispose();
        await _host.DisposeAsync();
    }

    public void Dispose()
    {
        _metrics?.Dispose();
    }

    private SignInManager<EformUser> SignInManager
        => _host.Services.GetRequiredService<SignInManager<EformUser>>();

    private async Task<EformUser> CreateUserAsync()
    {
        var email = $"jane.doe+{Guid.NewGuid():N}@example.org";
        var user = new EformUser
        {
            UserName = email,
            Email = email,
            FirstName = "Jane",
            LastName = "Doe",
            Locale = "en",
            TimeZone = "Europe/Copenhagen",
            Formats = "de-DE",
            EmailConfirmed = true
        };
        var created = await _host.UserManager.CreateAsync(user, RightPhrase);
        Assert.That(created.Succeeded, Is.True, string.Join(" ", created.Errors.Select(e => e.Description)));
        _host.TrackForCleanup(user.Id);
        return user;
    }

    /// <summary>A user with a central link; returns the central account id.</summary>
    private async Task<(EformUser User, string AccountId)> CreateLinkedUserAsync()
    {
        var user = await CreateUserAsync();
        var accountId = $"central-{Guid.NewGuid():N}";
        await _host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, accountId);
        return (user, accountId);
    }

    private void CentralAnswers(CentralVerifyOutcome outcome)
        => _client.VerifyAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(outcome);

    private Task<int> StoredAccessFailedCountAsync(int userId)
        => DbContext.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => u.AccessFailedCount).SingleAsync();

    /// <summary>Waits for the single background shadow comparison and returns its result tag.</summary>
    private async Task<object> ShadowResultAsync()
    {
        await EventuallyAsync(() => _metrics.Count("central_login_shadow") == 1, "the shadow comparison is counted");
        return _metrics.Tags("central_login_shadow").Single()["result"];
    }

    private static async Task EventuallyAsync(Func<bool> condition, string because)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(50);
        }

        Assert.That(condition(), Is.True, because);
    }

    [Test]
    public async Task NoIdentityRows_BehavesAsLocal()
    {
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Invalid);

        var right = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);
        var wrong = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);

        Assert.That(right.Succeeded, Is.True);
        Assert.That(wrong.Succeeded, Is.False);
        Assert.That(_client.ReceivedCalls(), Is.Empty, "a tenant with no Identity:* rows never calls out");
    }

    [Test]
    public async Task Local_LinkedUser_UsesLocalHash()
    {
        _mode.Mode = "Local";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Ok);

        var right = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);
        var wrong = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);

        Assert.That(right.Succeeded, Is.True);
        Assert.That(wrong.Succeeded, Is.False);
        Assert.That(_client.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public async Task Shadow_UsesLocalResult_AndCallsVerify()
    {
        _mode.Mode = "shadow";
        var (user, accountId) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Ok);

        var result = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);

        Assert.That(result.Succeeded, Is.False, "in Shadow the local hash decides");
        Assert.That(await ShadowResultAsync(), Is.EqualTo("disagree"));
        await EventuallyAsync(() => _log.At(LogLevel.Warning).Contains($"Central shadow disagree for user {user.Id}"),
            "a disagreement is logged at Warning, by user id");
        await _client.Received(1).VerifyAsync(user.Id, accountId, WrongPhrase, user.SecurityStamp,
            Arg.Any<CancellationToken>());
        await _client.DidNotReceiveWithAnyArgs().SyncAsync(default, default);
    }

    [Test]
    public async Task Shadow_Agree_IsCounted()
    {
        _mode.Mode = "Shadow";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Ok);

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(await ShadowResultAsync(), Is.EqualTo("agree"));
        await EventuallyAsync(() => _log.At(LogLevel.Debug).Contains($"Central shadow agree for user {user.Id}"),
            "agreement is logged at Debug");
        Assert.That(_log.At(LogLevel.Warning).Where(m => m.StartsWith("Central shadow")), Is.Empty);
    }

    [Test]
    public async Task Shadow_Unreachable_IsCounted()
    {
        _mode.Mode = "Shadow";
        var (user, _) = await CreateLinkedUserAsync();
        _client.VerifyAsync(default, default, default, default, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("boom"));

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(await ShadowResultAsync(), Is.EqualTo("unreachable"));
        await EventuallyAsync(() => _log.At(LogLevel.Warning).Contains($"Central shadow unreachable for user {user.Id}"),
            "an unreachable comparison is logged at Warning");
    }

    [Test]
    public async Task Shadow_Stale_IsLoggedAndResynced_NotAcceptedIsLogged()
    {
        _mode.Mode = "Shadow";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Stale);
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.NotAccepted);

        await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(await ShadowResultAsync(), Is.EqualTo("stale"));
        await EventuallyAsync(
            () => _log.At(LogLevel.Warning).Contains($"Central resync not accepted for user {user.Id}: NotAccepted"),
            "a resync that is not accepted is logged by user id");
        Assert.That(_log.At(LogLevel.Warning), Does.Contain($"Central shadow stale for user {user.Id}"));
    }

    [Test]
    public async Task Shadow_LockedOutLocally_SkipsCentralVerify()
    {
        _mode.Mode = "Shadow";
        var (user, _) = await CreateLinkedUserAsync();
        await _host.LockOutAsync(user.Id);
        CentralAnswers(CentralVerifyOutcome.Ok);

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.IsLockedOut, Is.True);
        await Task.Delay(500);
        Assert.That(_client.ReceivedCalls(), Is.Empty, "no comparison to measure while locked out");
        Assert.That(_metrics.Count("central_login_shadow"), Is.EqualTo(0));
    }

    private void RequestWith(string localLoginHeader)
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        if (localLoginHeader != null)
        {
            context.Request.Headers[CentralAwareSignInManager.LocalLoginHeader] = localLoginHeader;
        }

        _host.Services.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext = context;
    }

    [Test]
    public async Task Central_LocalEscapeHatch_IsAuditedAtWarning_ByUserIdOnly()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Unreachable);
        RequestWith("1");

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.Succeeded, Is.True);
        var audit = _log.At(LogLevel.Warning).Where(m => m.Contains("local escape hatch")).ToList();
        Assert.That(audit, Has.Count.EqualTo(1));
        Assert.That(audit[0], Does.Contain($"user {user.Id}").And.Contain("?local=1"));
        Assert.That(audit[0], Does.Not.Contain(user.Email).And.Not.Contain(user.FirstName));
    }

    [TestCase("Central", null)]
    [TestCase("Central", "0")]
    [TestCase("Shadow", "1")]
    [TestCase("Local", "1")]
    public async Task LocalEscapeHatch_NotAudited_WithoutHeaderOrOutsideCentral(string mode, string header)
    {
        _mode.Mode = mode;
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Unreachable);
        RequestWith(header);

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(_log.At(LogLevel.Warning).Where(m => m.Contains("local escape hatch")), Is.Empty);
    }

    [Test]
    public async Task Central_LocalEscapeHatch_FailedPassword_IsNotAudited()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Invalid);
        RequestWith("1");

        var result = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(_log.At(LogLevel.Warning).Where(m => m.Contains("local escape hatch")), Is.Empty);
    }

    [Test]
    public async Task Central_Ok_Succeeds_EvenIfLocalHashDiffers()
    {
        _mode.Mode = "Central";
        var (user, accountId) = await CreateLinkedUserAsync();
        await _host.UserManager.AccessFailedAsync(user);
        CentralAnswers(CentralVerifyOutcome.Ok);

        var result = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(await StoredAccessFailedCountAsync(user.Id), Is.EqualTo(0), "success resets the failure count");
        await _client.Received(1).VerifyAsync(user.Id, accountId, WrongPhrase, user.SecurityStamp,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Central_Invalid_Fails_EvenIfLocalHashMatches()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Invalid);

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.IsLockedOut, Is.False);
        Assert.That(await StoredAccessFailedCountAsync(user.Id), Is.EqualTo(1), "the failure is counted locally");
        Assert.That(_metrics.Count("central_login_fallback"), Is.EqualTo(0), "a refusal is never a fallback");
    }

    [Test]
    public async Task Central_NotLinked_FailsLikeInvalid()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.NotLinked);

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, false);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(await StoredAccessFailedCountAsync(user.Id), Is.EqualTo(0),
            "lockoutOnFailure=false counts nothing");
    }

    [Test]
    public async Task Central_PortalTimeout_FallsBackToLocal()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Unreachable);

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(_metrics.Count("central_login_fallback"), Is.EqualTo(1));
        Assert.That(_log.At(LogLevel.Warning).Single(m => m.StartsWith("Central login fallback")),
            Does.StartWith($"Central login fallback for user {user.Id}:"), "the fallback is logged at Warning, by user id");
    }

    [Test]
    public async Task Central_ClientThrows_FallsBackToLocal()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        _client.VerifyAsync(default, default, default, default, default)
            .ThrowsAsyncForAnyArgs(new ClientFailure());

        var right = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);
        var wrong = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);

        Assert.That(right.Succeeded, Is.True);
        Assert.That(wrong.Succeeded, Is.False, "the fallback is the local hash, not an open door");
        Assert.That(_metrics.Count("central_login_fallback"), Is.EqualTo(2));
    }

    [Test]
    public async Task Central_LockedAndDisabled_NoFallback()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();

        CentralAnswers(CentralVerifyOutcome.Locked);
        var locked = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);
        CentralAnswers(CentralVerifyOutcome.Disabled);
        var disabled = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(locked.Succeeded, Is.False);
        Assert.That(locked.IsLockedOut, Is.True);
        Assert.That(disabled.Succeeded, Is.False);
        Assert.That(disabled.IsNotAllowed, Is.True);
        Assert.That(_metrics.Count("central_login_fallback"), Is.EqualTo(0));
    }

    [Test]
    public async Task Central_Stale_UsesLocalAndResyncs()
    {
        _mode.Mode = "Central";
        var (user, accountId) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Stale);
        var payloads = new ConcurrentQueue<CentralSyncPayload>();
        _client.SyncAsync(Arg.Do<CentralSyncPayload>(payloads.Enqueue), Arg.Any<CancellationToken>())
            .Returns(CentralSyncOutcome.Accepted);

        var right = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(right.Succeeded, Is.True, "the tenant's copy is the newer one, so it decides");
        await EventuallyAsync(() => payloads.Count == 1, "the newer local copy is re-pushed");
        var payload = payloads.Single();
        Assert.That(payload.TenantUserId, Is.EqualTo(user.Id));
        Assert.That(payload.AccountId, Is.EqualTo(accountId));
        Assert.That(payload.PasswordHash, Is.EqualTo(await _host.StoredHashAsync(user.Id)));
        Assert.That(payload.SecurityStamp, Is.EqualTo(await _host.StoredSecurityStampAsync(user.Id)));
        Assert.That(payload.Email, Is.EqualTo(user.Email));

        var wrong = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);
        Assert.That(wrong.Succeeded, Is.False);
    }

    [Test]
    public async Task Central_Stale_ResyncUnreachable_IsLogged()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Stale);
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.Unreachable);

        var result = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(result.Succeeded, Is.True);
        await EventuallyAsync(
            () => _log.At(LogLevel.Warning).Contains($"Central resync not accepted for user {user.Id}: Unreachable"),
            "a resync that did not land is logged by user id");
    }

    [Test]
    public async Task Central_UnlinkedUser_UsesLocal()
    {
        _mode.Mode = "Central";
        var user = await CreateUserAsync();
        // A link under ANOTHER provider is not a central link.
        await _host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingDelegated, $"sub-{Guid.NewGuid():N}");
        CentralAnswers(CentralVerifyOutcome.Invalid);

        var right = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);
        var wrong = await SignInManager.CheckPasswordSignInAsync(user, WrongPhrase, true);

        Assert.That(right.Succeeded, Is.True);
        Assert.That(wrong.Succeeded, Is.False);
        Assert.That(_client.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public async Task Central_InvalidTenTimes_LocksOutLocally()
    {
        _mode.Mode = "Central";
        var (user, _) = await CreateLinkedUserAsync();
        CentralAnswers(CentralVerifyOutcome.Invalid);

        var results = new List<SignInResult>();
        for (var i = 0; i < 10; i++)
        {
            results.Add(await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true));
        }

        Assert.That(results.Take(9).All(r => !r.Succeeded && !r.IsLockedOut), Is.True);
        Assert.That(results[9].IsLockedOut, Is.True, "the tenth failure locks the account, as in Local mode");
        Assert.That(await _host.UserManager.IsLockedOutAsync(user), Is.True);

        _client.ClearReceivedCalls();
        CentralAnswers(CentralVerifyOutcome.Ok);
        var afterwards = await SignInManager.CheckPasswordSignInAsync(user, RightPhrase, true);

        Assert.That(afterwards.IsLockedOut, Is.True, "a local lockout holds even if central would say ok");
        Assert.That(_client.ReceivedCalls(), Is.Empty, "a locked-out account does not reach my.microting.com");
    }

    [Test]
    public async Task TokenIssuedInLocal_StillRefreshes_AfterSwitchToCentral()
    {
        _mode.Mode = "Local";
        var (user, _) = await CreateLinkedUserAsync();
        await _host.EnsureRoleAsync("user");
        await _host.UserManager.AddToRoleAsync(user, "user");
        CentralAnswers(CentralVerifyOutcome.Invalid);

        var userService = Substitute.For<IUserService>();
        userService.GetByUsernameAsync(user.Email).Returns(user);
        userService.UserId.Returns(user.Id);
        userService.GetByIdAsync(user.Id).Returns(user);
        userService.GetFirstUserIdInDb().Returns(1);
        var authService = BuildAuthService(userService);

        var login = await authService.AuthenticateUser(new LoginModel { Username = user.Email, Password = RightPhrase });
        Assert.That(login.Success, Is.True, login.Message);

        _mode.Mode = "Central";
        var refresh = await authService.RefreshToken();

        Assert.That(refresh.Success, Is.True, "a token from Local mode stays valid after the switch");
        Assert.That(refresh.Model.AccessToken, Is.Not.Empty);
        Assert.That(_client.ReceivedCalls(), Is.Empty, "refresh stays local");
    }

    private AuthService BuildAuthService(IUserService userService)
    {
        var tokenOptions = Substitute.For<IOptions<EformTokenOptions>>();
        tokenOptions.Value.Returns(new EformTokenOptions
        {
            SigningKey = "central-sign-in-test-signing-key-long-enough-for-hmac-sha256",
            Issuer = "central-sign-in-test"
        });
        var appSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
        appSettings.Value.Returns(new ApplicationSettings());
        var claimsService = Substitute.For<IClaimsService>();
        claimsService.GetUserPermissions(Arg.Any<int>(), Arg.Any<bool>())
            .Returns(new List<System.Security.Claims.Claim>());

        return new AuthService(
            tokenOptions,
            Substitute.For<ILogger<AuthService>>(),
            appSettings,
            _host.RoleManager,
            SignInManager,
            _host.UserManager,
            userService,
            Substitute.For<ILocalizationService>(),
            claimsService,
            Substitute.For<IAuthCacheService>());
    }

    /// <summary>Any exception type at all; the hook must treat it as unreachable.</summary>
    public sealed class ClientFailure : Exception;

    /// <summary>Collects the measurements of one meter, by instrument name.</summary>
    private sealed class MetricRecorder : IDisposable
    {
        private readonly MeterListener _listener = new();
        private readonly ConcurrentQueue<(string Name, long Value, Dictionary<string, object> Tags)> _seen = new();

        public MetricRecorder(string meterName)
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == meterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                var copy = new Dictionary<string, object>();
                foreach (var tag in tags)
                {
                    copy[tag.Key] = tag.Value;
                }

                _seen.Enqueue((instrument.Name, value, copy));
            });
            _listener.Start();
        }

        public long Count(string name) => _seen.Where(m => m.Name == name).Sum(m => m.Value);

        public List<Dictionary<string, object>> Tags(string name)
            => _seen.Where(m => m.Name == name).Select(m => m.Tags).ToList();

        public void Dispose() => _listener.Dispose();
    }
}
