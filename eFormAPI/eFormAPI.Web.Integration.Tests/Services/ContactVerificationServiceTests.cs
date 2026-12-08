using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.CentralLogin;
using eFormAPI.Web.Hosting.Security;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Infrastructure.Models.Users;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.CentralLogin;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services;

/// <summary>
/// Phone and e-mail confirmation (host side), over the REAL Identity store with the production
/// wiring of <see cref="CentralUserSyncTests"/>: a pooled BaseDbContext carrying the sync interceptor.
/// Only my.microting.com (<see cref="ICentralIdentityClient"/>) is substituted.
/// Fixture hygiene: GUID-unique addresses, teardown deletes the users this fixture created.
/// </summary>
[TestFixture]
public class ContactVerificationServiceTests : DbTestFixture
{
    private const string Phone = "+4512345678";

    private ServiceProvider _provider;
    private IServiceScope _scope;
    private ICentralIdentityClient _client;
    private IdentityModeOptions _mode;
    private readonly List<int> _created = new();
    private readonly List<(string Provider, string Key)> _links = new();

    [SetUp]
    public void BuildHost()
    {
        _created.Clear();
        _links.Clear();
        _client = Substitute.For<ICentralIdentityClient>();
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.Accepted);
        _client.CreateAccountAsync(default, default).ReturnsForAnyArgs(new CentralCreateAccountResult(null, true));
        _client.SendContactCodeAsync(default, default, default, default)
            .ReturnsForAnyArgs(new CentralContactReply(true, true, null, 60, null));
        _client.ConfirmContactAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new CentralContactReply(true, true, null, null, null));
        _mode = new IdentityModeOptions { Mode = "Central" };
        var monitor = Substitute.For<IOptionsMonitor<IdentityModeOptions>>();
        monitor.CurrentValue.Returns(_ => _mode);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["EformTokenOptions:Issuer"] = "contact-verification-tests",
                ["EformTokenOptions:SigningKey"] = "contact-verification-tests-signing-key-long-enough-for-hmac"
            })
            .Build();
        var serverVersion = new MariaDbServerVersion(ServerVersion.AutoDetect(ConnectionString));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddSingleton(monitor);
        services.AddSingleton(_client);
        services.AddSingleton<CentralUserSyncInterceptor>();
        services.AddDbContextPool<BaseDbContext>((sp, o) => o
            .UseMySql(ConnectionString, serverVersion, b => b.EnableRetryOnFailure())
            .WithCentralSync(sp));
        services.AddIdentity<EformUser, EformRole>()
            .AddEntityFrameworkStores<BaseDbContext>()
            .AddDefaultTokenProviders();
        services.AddEFormAuth(configuration, new List<PluginPermissionModel>());
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddScoped<IContactVerificationService, ContactVerificationService>();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    [TearDown]
    public async Task DisposeHost()
    {
        _scope.Dispose();
        await using (var scope = _provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
            // Links added to a user this fixture did not create (user Id 1 of a seeded database).
            foreach (var (provider, key) in _links)
            {
                await db.Set<IdentityUserLogin<int>>()
                    .Where(l => l.LoginProvider == provider && l.ProviderKey == key).ExecuteDeleteAsync();
            }

            await db.Users.Where(u => _created.Contains(u.Id)).ExecuteDeleteAsync();
        }

        await _provider.DisposeAsync();
    }

    private UserManager<EformUser> UserManager => _scope.ServiceProvider.GetRequiredService<UserManager<EformUser>>();

    private IContactVerificationService Service =>
        _scope.ServiceProvider.GetRequiredService<IContactVerificationService>();

    private static string UniqueEmail() => $"jane.doe+{Guid.NewGuid():N}@example.org";

    /// <summary>A user built in Local mode (no account creation), linked unless <paramref name="linked"/> is false.</summary>
    private async Task<EformUser> CreateUserAsync(bool linked = true, string phone = null)
    {
        var mode = _mode.Mode;
        _mode.Mode = "Local";
        var email = UniqueEmail();
        var user = new EformUser
        {
            UserName = email, Email = email, FirstName = "Jane", LastName = "Doe", Locale = "en",
            TimeZone = "Europe/Copenhagen", Formats = "de-DE", EmailConfirmed = true, PhoneNumber = phone,
        };
        var created = await UserManager.CreateAsync(user, "Correct-horse-1");
        Assert.That(created.Succeeded, Is.True, string.Join(" ", created.Errors.Select(e => e.Description)));
        _created.Add(user.Id);
        if (linked)
        {
            await using var scope = _provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
            db.Set<IdentityUserLogin<int>>().Add(new IdentityUserLogin<int>
            {
                LoginProvider = ExternalLoginProviders.MyMicrotingCentral, ProviderKey = $"central-{Guid.NewGuid():N}",
                ProviderDisplayName = ExternalLoginProviders.MyMicrotingCentral, UserId = user.Id
            });
            await db.SaveChangesAsync();
        }

        _mode.Mode = mode;
        _client.ClearReceivedCalls();
        return user;
    }

    /// <summary>A phone-only user (UserName = E.164, synthetic e-mail), built in Local mode, linked unless told not.</summary>
    private async Task<EformUser> CreatePhoneOnlyUserAsync(string e164, bool linked = true)
    {
        var mode = _mode.Mode;
        _mode.Mode = "Local";
        var user = new EformUser
        {
            UserName = e164, Email = PhoneOnlyLogin.SyntheticEmail(e164), FirstName = "Jane", LastName = "Doe",
            Locale = "en", TimeZone = "Europe/Copenhagen", Formats = "de-DE", EmailConfirmed = true,
            PhoneNumber = e164,
        };
        var created = await UserManager.CreateAsync(user, "Correct-horse-1");
        Assert.That(created.Succeeded, Is.True, string.Join(" ", created.Errors.Select(e => e.Description)));
        _created.Add(user.Id);
        _mode.Mode = mode;
        if (linked)
        {
            await AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral);
        }

        _client.ClearReceivedCalls();
        return user;
    }

    private static string UniquePhone() => "+45" + (20000000 + Math.Abs(Guid.NewGuid().GetHashCode()) % 70000000);

    private async Task AddLinkAsync(int userId, string provider)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        var key = $"contact-test-{Guid.NewGuid():N}";
        db.Set<IdentityUserLogin<int>>().Add(new IdentityUserLogin<int>
        {
            LoginProvider = provider, ProviderKey = key, ProviderDisplayName = provider, UserId = userId
        });
        await db.SaveChangesAsync();
        _links.Add((provider, key));
    }

    /// <summary>User Id 1 (made when the test database has none) with a my.microting.com/central link.</summary>
    private async Task<EformUser> UserOneWithCentralLinkAsync()
    {
        var mode = _mode.Mode;
        _mode.Mode = "Local";
        var userOne = await UserManager.FindByIdAsync("1");
        if (userOne == null)
        {
            var email = UniqueEmail();
            userOne = new EformUser
            {
                Id = 1, UserName = email, Email = email, FirstName = "Jane", LastName = "Doe", Locale = "en",
                TimeZone = "Europe/Copenhagen", Formats = "de-DE", EmailConfirmed = true,
            };
            var created = await UserManager.CreateAsync(userOne, "Correct-horse-1");
            Assert.That(created.Succeeded, Is.True, string.Join(" ", created.Errors.Select(e => e.Description)));
            _created.Add(1);
        }

        _mode.Mode = mode;
        await AddLinkAsync(1, ExternalLoginProviders.MyMicrotingCentral);
        _client.ClearReceivedCalls();
        return userOne;
    }

    private async Task<(string Phone, string Email)> StoredContactAsync(int userId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        var row = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.PhoneNumber, u.Email }).SingleAsync();
        return (row.PhoneNumber, row.Email);
    }

    private async Task<string> StoredPhoneAsync(int userId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        return await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.PhoneNumber).SingleAsync();
    }

    private List<string> CallNames => _client.ReceivedCalls().Select(c => c.GetMethodInfo().Name).ToList();

    private static ContactSendModel Sms(string target) => new() { Channel = ContactChannels.Sms, Target = target };

    private static ContactSendModel Mail(string target) => new() { Channel = ContactChannels.Email, Target = target };

    // ---------------- not available ----------------

    [Test]
    public async Task Local_ReturnsNotAvailable_NoPortalCall()
    {
        var user = await CreateUserAsync();
        _mode.Mode = "Local";

        var status = await Service.GetStatusAsync(user.Id, CancellationToken.None);
        var rows = await Service.GetStatusByEmailsAsync([user.Email], CancellationToken.None);
        var sent = await Service.SendCodeAsync(user.Id, Sms(Phone), CancellationToken.None);
        var confirmed = await Service.ConfirmAsync(user.Id,
            new ContactConfirmModel { Channel = ContactChannels.Sms, Target = Phone, Code = "123456" },
            CancellationToken.None);
        var adminSent = await Service.SendCodeByEmailAsync(
            new ContactAdminSendModel { Email = user.Email, Channel = ContactChannels.Sms, Target = Phone },
            CancellationToken.None);

        Assert.That(status.Success, Is.True);
        Assert.That(status.Model.Available, Is.False);
        Assert.That(rows.Model.Single().Available, Is.False);
        Assert.That(rows.Model.Single().UserId, Is.EqualTo(user.Id));
        Assert.That(sent.Success, Is.False);
        Assert.That(sent.Message, Is.EqualTo(ContactReasons.NotLinked));
        Assert.That(confirmed.Message, Is.EqualTo(ContactReasons.NotLinked));
        Assert.That(adminSent.Message, Is.EqualTo(ContactReasons.NotLinked));
        Assert.That(_client.ReceivedCalls(), Is.Empty, "Local mode never asks my.microting.com");
        Assert.That(await StoredPhoneAsync(user.Id), Is.Null, "nothing is stored when nothing is available");
    }

    [Test]
    public async Task Unlinked_ReturnsNotAvailable()
    {
        var user = await CreateUserAsync(linked: false);

        var status = await Service.GetStatusAsync(user.Id, CancellationToken.None);
        var rows = await Service.GetStatusByEmailsAsync([user.Email], CancellationToken.None);
        var sent = await Service.SendCodeAsync(user.Id, Sms(Phone), CancellationToken.None);

        Assert.That(status.Success, Is.True);
        Assert.That(status.Model.Available, Is.False);
        Assert.That(rows.Model.Single().Available, Is.False);
        Assert.That(sent.Message, Is.EqualTo(ContactReasons.NotLinked));
        Assert.That(_client.ReceivedCalls(), Is.Empty, "no central account: my.microting.com is not asked");
    }

    // ---------------- sms ----------------

    [Test]
    public async Task SendCode_Sms_SendsNormalisedTarget()
    {
        var user = await CreateUserAsync();

        var result = await Service.SendCodeAsync(user.Id, Sms("12 34 56 78"), CancellationToken.None);

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Model.Sent, Is.True);
        Assert.That(result.Model.ResendInSeconds, Is.EqualTo(60));
        Assert.That(CallNames, Is.EqualTo(new[] { nameof(ICentralIdentityClient.SendContactCodeAsync) }),
            "straight to the send: no sync for the SMS channel");
        await _client.Received(1).SendContactCodeAsync(user.Id, ContactChannels.Sms, Phone, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SendCode_Sms_DoesNotChangeStoredPhone()
    {
        var user = await CreateUserAsync(phone: "87654321");

        var sent = await Service.SendCodeAsync(user.Id, Sms(Phone), CancellationToken.None);
        Assert.That(sent.Success, Is.True, sent.Message);
        Assert.That(await StoredPhoneAsync(user.Id), Is.EqualTo("87654321"),
            "the portal sets the number on a confirm and mirrors it back; a send stores nothing");

        _client.SendContactCodeAsync(default, default, default, default)
            .ReturnsForAnyArgs(new CentralContactReply(true, false, "ContactDisabled", null, null));
        var refused = await Service.SendCodeAsync(user.Id, Sms("+4511223344"), CancellationToken.None);
        Assert.That(refused.Message, Is.EqualTo("ContactDisabled"));
        Assert.That(await StoredPhoneAsync(user.Id), Is.EqualTo("87654321"));

        var unlinkedUser = await CreateUserAsync(linked: false);
        await Service.SendCodeAsync(unlinkedUser.Id, Sms(Phone), CancellationToken.None);
        Assert.That(await StoredPhoneAsync(unlinkedUser.Id), Is.Null);
        await _client.DidNotReceiveWithAnyArgs().SyncAsync(default, default);
    }

    [TestCase("")]
    [TestCase("1234")]
    [TestCase("not a number")]
    public async Task SendCode_Sms_NotANumber_IsInvalidTarget_NothingStored(string target)
    {
        var user = await CreateUserAsync();

        var result = await Service.SendCodeAsync(user.Id, Sms(target), CancellationToken.None);

        Assert.That(result.Message, Is.EqualTo(ContactReasons.InvalidTarget));
        Assert.That(_client.ReceivedCalls(), Is.Empty);
        Assert.That(await StoredPhoneAsync(user.Id), Is.Null);
    }

    // ---------------- e-mail ----------------

    [Test]
    public async Task SendCode_Email_UsesUsersOwnEmail()
    {
        var user = await CreateUserAsync();

        var other = await Service.SendCodeAsync(user.Id, Mail("john.doe@example.org"), CancellationToken.None);
        Assert.That(other.Success, Is.False);
        Assert.That(other.Message, Is.EqualTo(ContactReasons.InvalidTarget));
        Assert.That(_client.ReceivedCalls(), Is.Empty, "another address is refused without asking my.microting.com");

        var own = await Service.SendCodeAsync(user.Id, Mail(" " + user.Email.ToUpperInvariant() + " "),
            CancellationToken.None);
        Assert.That(own.Success, Is.True, own.Message);
        Assert.That(CallNames, Is.EqualTo(new[]
        {
            nameof(ICentralIdentityClient.SyncAsync), nameof(ICentralIdentityClient.SendContactCodeAsync)
        }), "the user's e-mail is pushed before the send");
        var payload = (CentralSyncPayload)_client.ReceivedCalls().First().GetArguments()[0];
        Assert.That(payload.Email, Is.EqualTo(user.Email));
        await _client.Received(1).SendContactCodeAsync(user.Id, ContactChannels.Email, user.Email,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task UnknownChannel_IsInvalidTarget()
    {
        var user = await CreateUserAsync();

        var result = await Service.SendCodeAsync(user.Id,
            new ContactSendModel { Channel = "fax", Target = Phone }, CancellationToken.None);

        Assert.That(result.Message, Is.EqualTo(ContactReasons.InvalidTarget));
        Assert.That(_client.ReceivedCalls(), Is.Empty);
    }

    // ---------------- self / admin ----------------

    [Test]
    public async Task Self_CannotTargetOtherUser()
    {
        var self = await CreateUserAsync();
        var other = await CreateUserAsync();

        // The self models carry no user: a request cannot name anyone but the signed-in user.
        var names = typeof(ContactConfirmModel).GetProperties().Select(p => p.Name).ToList();
        Assert.That(names, Is.EquivalentTo(new[] { "Channel", "Target", "Code" }));

        var sent = await Service.SendCodeAsync(self.Id, Mail(other.Email), CancellationToken.None);
        var confirmed = await Service.ConfirmAsync(self.Id,
            new ContactConfirmModel { Channel = ContactChannels.Email, Target = other.Email, Code = "123456" },
            CancellationToken.None);

        Assert.That(sent.Message, Is.EqualTo(ContactReasons.InvalidTarget));
        Assert.That(confirmed.Message, Is.EqualTo(ContactReasons.InvalidTarget));
        Assert.That(_client.ReceivedCalls(), Is.Empty);

        await Service.SendCodeAsync(self.Id, Sms(Phone), CancellationToken.None);
        await _client.Received(1).SendContactCodeAsync(self.Id, ContactChannels.Sms, Phone,
            Arg.Any<CancellationToken>());
        await _client.DidNotReceive().SendContactCodeAsync(other.Id, Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        Assert.That(await StoredPhoneAsync(other.Id), Is.Null);
    }

    [Test]
    public async Task Admin_ByEmail_FindsUser()
    {
        var worker = await CreateUserAsync(phone: "12345678");
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new()
            {
                TenantUserId = worker.Id, Email = worker.Email, EmailConfirmed = true, Phone = Phone,
                PhoneConfirmed = true,
            }
        });

        var sent = await Service.SendCodeByEmailAsync(
            new ContactAdminSendModel { Email = worker.Email.ToUpperInvariant(), Channel = ContactChannels.Sms, Target = Phone },
            CancellationToken.None);
        var confirmed = await Service.ConfirmByEmailAsync(
            new ContactAdminConfirmModel { Email = worker.Email, Channel = ContactChannels.Sms, Target = Phone, Code = " 123456 " },
            CancellationToken.None);
        var unknown = await Service.SendCodeByEmailAsync(
            new ContactAdminSendModel { Email = UniqueEmail(), Channel = ContactChannels.Sms, Target = Phone },
            CancellationToken.None);
        var rows = await Service.GetStatusByEmailsAsync([worker.Email, "nobody@example.org"], CancellationToken.None);

        Assert.That(sent.Success, Is.True, sent.Message);
        Assert.That(confirmed.Success, Is.True, confirmed.Message);
        Assert.That(confirmed.Model.Confirmed, Is.True);
        await _client.Received(1).SendContactCodeAsync(worker.Id, ContactChannels.Sms, Phone, Arg.Any<CancellationToken>());
        await _client.Received(1).ConfirmContactAsync(worker.Id, ContactChannels.Sms, Phone, "123456",
            Arg.Any<CancellationToken>());
        Assert.That(await StoredPhoneAsync(worker.Id), Is.EqualTo("12345678"), "a send stores nothing");
        Assert.That(unknown.Message, Is.EqualTo(ContactReasons.NotLinked));

        Assert.That(rows.Success, Is.True);
        Assert.That(rows.Model, Has.Count.EqualTo(2));
        var row = rows.Model[0];
        Assert.That(row.Email, Is.EqualTo(worker.Email));
        Assert.That(row.UserId, Is.EqualTo(worker.Id));
        Assert.That(row.Available, Is.True);
        Assert.That(row.Phone, Is.EqualTo("12345678"), "the tenant's number");
        Assert.That(row.PhoneConfirmed, Is.True, "the portal's confirmed +4512345678 is the same number");
        Assert.That(row.EmailConfirmed, Is.True);
        Assert.That(rows.Model[1].UserId, Is.Null);
        Assert.That(rows.Model[1].Available, Is.False);
    }

    [Test]
    public async Task Status_CarriesTheProvidersEnabledOnThePortal()
    {
        var user = await CreateUserAsync();
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new() { TenantUserId = user.Id, Email = user.Email, Methods = ["password"] }
        });
        _client.ProvidersAsync(default).ReturnsForAnyArgs(new List<string> { "apple" });

        var status = await Service.GetStatusAsync(user.Id, CancellationToken.None);

        Assert.That(status.Model.Available, Is.True);
        Assert.That(status.Model.EnabledProviders, Is.EqualTo(new[] { "apple" }));
    }

    [Test]
    public async Task Status_ShadowTenant_OffersNoProviders_AndDoesNotAskThePortal()
    {
        // Owner's rule: providers are connected only once the tenant logs in through my.microting.com (Central).
        _mode.Mode = "Shadow";
        var user = await CreateUserAsync();
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new() { TenantUserId = user.Id, Email = user.Email, Methods = ["password"] }
        });
        _client.ProvidersAsync(default).ReturnsForAnyArgs(new List<string> { "apple" });

        var status = await Service.GetStatusAsync(user.Id, CancellationToken.None);

        Assert.That(status.Model.Available, Is.True, "phone and e-mail verification stay available in Shadow");
        Assert.That(status.Model.EnabledProviders, Is.Empty);
        await _client.DidNotReceiveWithAnyArgs().ProvidersAsync(default);
    }

    [Test]
    public async Task Status_ProvidersUnknown_OffersNone_ButStaysAvailable()
    {
        var user = await CreateUserAsync();
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new() { TenantUserId = user.Id, Email = user.Email, Methods = ["password", "google"] }
        });
        _client.ProvidersAsync(default).ReturnsForAnyArgs((List<string>)null);

        var status = await Service.GetStatusAsync(user.Id, CancellationToken.None);

        Assert.That(status.Model.Available, Is.True);
        Assert.That(status.Model.EnabledProviders, Is.Empty, "unknown: offer no connect button rather than a dead one");
        Assert.That(status.Model.Methods, Is.EqualTo(new[] { "password", "google" }));
    }

    [Test]
    public async Task Status_ConfirmedOnlyForTheNumberTheTenantHoldsNow()
    {
        var user = await CreateUserAsync(phone: "87654321");
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new()
            {
                TenantUserId = user.Id, Email = user.Email, EmailConfirmed = true, Phone = Phone, PhoneConfirmed = true,
                Methods = ["password", "sms"],
            }
        });

        var status = await Service.GetStatusAsync(user.Id, CancellationToken.None);

        Assert.That(status.Success, Is.True);
        Assert.That(status.Model.Available, Is.True);
        Assert.That(status.Model.Phone, Is.EqualTo("87654321"));
        Assert.That(status.Model.PhoneConfirmed, Is.False, "the confirmed number is not the user's number any more");
        Assert.That(status.Model.Email, Is.EqualTo(user.Email));
        Assert.That(status.Model.EmailConfirmed, Is.True);
        Assert.That(status.Model.Methods, Is.EqualTo(new[] { "password", "sms" }));
    }

    // ---------------- portal answers ----------------

    [Test]
    public async Task PortalUnreachable_ReturnsContactSendFailed()
    {
        var user = await CreateUserAsync(phone: "87654321");
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.Unreachable);

        var pushFailed = await Service.SendCodeAsync(user.Id, Mail(user.Email), CancellationToken.None);

        Assert.That(pushFailed.Success, Is.False);
        Assert.That(pushFailed.Message, Is.EqualTo(ContactReasons.SendFailed));
        await _client.DidNotReceiveWithAnyArgs().SendContactCodeAsync(default, default, default, default);

        _client.SendContactCodeAsync(default, default, default, default)
            .ReturnsForAnyArgs(new CentralContactReply(false, false, null, null, null));
        _client.ConfirmContactAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new CentralContactReply(false, false, null, null, null));

        var sendFailed = await Service.SendCodeAsync(user.Id, Sms(Phone), CancellationToken.None);
        var confirmFailed = await Service.ConfirmAsync(user.Id,
            new ContactConfirmModel { Channel = ContactChannels.Sms, Target = Phone, Code = "123456" },
            CancellationToken.None);
        _client.StatusAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<CentralStatusItem>)null);
        var status = await Service.GetStatusAsync(user.Id, CancellationToken.None);

        Assert.That(sendFailed.Message, Is.EqualTo(ContactReasons.SendFailed));
        Assert.That(confirmFailed.Message, Is.EqualTo(ContactReasons.SendFailed));
        Assert.That(status.Success, Is.False);
        Assert.That(status.Model.Available, Is.False);
        var (phone, email) = await StoredContactAsync(user.Id);
        Assert.That(phone, Is.EqualTo("87654321"), "nothing stored when my.microting.com did not answer");
        Assert.That(email, Is.EqualTo(user.Email));
    }

    [Test]
    public async Task Email_SyncNotAccepted_StillSends_ThePortalDecides()
    {
        var user = await CreateUserAsync();
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.NotAccepted);

        var result = await Service.SendCodeAsync(user.Id, Mail(user.Email), CancellationToken.None);

        Assert.That(result.Success, Is.True);
        await _client.ReceivedWithAnyArgs(1).SendContactCodeAsync(default, default, default, default);
    }

    // ---------------- never available: user Id 1, delegated principals ----------------

    [Test]
    public async Task UserOne_WithCentralLink_IsNeverAvailable()
    {
        var userOne = await UserOneWithCentralLinkAsync();
        await AssertNeverAvailableAsync(userOne);
    }

    [Test]
    public async Task DelegatedPrincipal_WithCentralLink_IsNeverAvailable()
    {
        var delegated = await CreateUserAsync();
        await AddLinkAsync(delegated.Id, ExternalLoginProviders.MyMicrotingDelegated);
        await AssertNeverAvailableAsync(delegated);
    }

    /// <summary>Self and admin send, confirm and status: refused, nothing written, my.microting.com not asked.</summary>
    private async Task AssertNeverAvailableAsync(EformUser user)
    {
        var before = await StoredContactAsync(user.Id);
        var confirm = new ContactConfirmModel { Channel = ContactChannels.Sms, Target = Phone, Code = "123456" };
        var results = new[]
        {
            (await Service.SendCodeAsync(user.Id, Sms(Phone), CancellationToken.None)).Message,
            (await Service.SendCodeAsync(user.Id, Mail(user.Email), CancellationToken.None)).Message,
            (await Service.ConfirmAsync(user.Id, confirm, CancellationToken.None)).Message,
            (await Service.SendCodeByEmailAsync(
                new ContactAdminSendModel { Email = user.Email, Channel = ContactChannels.Sms, Target = Phone },
                CancellationToken.None)).Message,
            (await Service.ConfirmByEmailAsync(
                new ContactAdminConfirmModel
                {
                    Email = user.Email, Channel = ContactChannels.Sms, Target = Phone, Code = "123456"
                }, CancellationToken.None)).Message,
        };
        var self = await Service.GetStatusAsync(user.Id, CancellationToken.None);
        var rows = await Service.GetStatusByEmailsAsync([user.Email], CancellationToken.None);

        Assert.That(results, Is.All.EqualTo(ContactReasons.NotLinked));
        Assert.That(self.Model.Available, Is.False);
        Assert.That(rows.Model.Single().Available, Is.False);
        Assert.That(_client.ReceivedCalls(), Is.Empty, "my.microting.com is never asked");
        Assert.That(await StoredContactAsync(user.Id), Is.EqualTo(before), "nothing is written");
    }

    [Test]
    public async Task PortalRefusals_ArePassedThrough_WithResendAndTries()
    {
        var user = await CreateUserAsync();
        _client.SendContactCodeAsync(default, default, default, default)
            .ReturnsForAnyArgs(new CentralContactReply(true, false, "ContactTooSoon", 42, null));
        _client.ConfirmContactAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new CentralContactReply(true, false, "ContactCodeWrong", null, 3));

        var sent = await Service.SendCodeAsync(user.Id, Sms(Phone), CancellationToken.None);
        var confirmed = await Service.ConfirmAsync(user.Id,
            new ContactConfirmModel { Channel = ContactChannels.Sms, Target = "12345678", Code = "000000" },
            CancellationToken.None);

        Assert.That(sent.Success, Is.False);
        Assert.That(sent.Message, Is.EqualTo("ContactTooSoon"));
        Assert.That(sent.Model.ResendInSeconds, Is.EqualTo(42));
        Assert.That(confirmed.Success, Is.False);
        Assert.That(confirmed.Message, Is.EqualTo("ContactCodeWrong"));
        Assert.That(confirmed.Model.TriesLeft, Is.EqualTo(3));
        await _client.Received(1).ConfirmContactAsync(user.Id, ContactChannels.Sms, Phone, "000000",
            Arg.Any<CancellationToken>());
    }

    // ---------------- phone keys, not linked, pending ----------------

    [Test]
    public async Task AdminSend_ByPhoneKey_FindsPhoneOnlyUser()
    {
        var phone = UniquePhone();
        var worker = await CreatePhoneOnlyUserAsync(phone);

        var sent = await Service.SendCodeByEmailAsync(
            new ContactAdminSendModel { Email = phone, Channel = ContactChannels.Sms, Target = phone },
            CancellationToken.None);
        var confirmed = await Service.ConfirmByEmailAsync(
            new ContactAdminConfirmModel { Email = phone[3..], Channel = ContactChannels.Sms, Target = phone, Code = "123456" },
            CancellationToken.None);

        Assert.That(sent.Success, Is.True, sent.Message);
        Assert.That(confirmed.Success, Is.True, confirmed.Message);
        await _client.Received(1).SendContactCodeAsync(worker.Id, ContactChannels.Sms, phone, Arg.Any<CancellationToken>());
        await _client.Received(1).ConfirmContactAsync(worker.Id, ContactChannels.Sms, phone, "123456",
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task AdminStatus_ByPhoneKey_ReturnsRowWithEmptyEmail()
    {
        var phone = UniquePhone();
        var worker = await CreatePhoneOnlyUserAsync(phone);
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new() { TenantUserId = worker.Id, Phone = phone, PhoneConfirmed = true }
        });

        var rows = await Service.GetStatusByEmailsAsync([phone, phone[3..], "+4500000000"], CancellationToken.None);

        Assert.That(rows.Success, Is.True);
        Assert.That(rows.Model, Has.Count.EqualTo(2), "the same number twice is one row");
        var row = rows.Model[0];
        Assert.That(row.UserId, Is.EqualTo(worker.Id));
        Assert.That(row.Email, Is.Empty, "the synthetic address is never returned");
        Assert.That(row.Phone, Is.EqualTo(phone));
        Assert.That(row.Available, Is.True);
        Assert.That(row.PhoneConfirmed, Is.True);
        Assert.That(row.NotLinked, Is.False);
        Assert.That(rows.Model[1].UserId, Is.Null);
        Assert.That(rows.Model[1].Email, Is.Empty);
    }

    [Test]
    public async Task Status_UnlinkedUser_NotLinkedTrue()
    {
        var user = await CreateUserAsync(linked: false);
        var phoneOnly = await CreatePhoneOnlyUserAsync(UniquePhone(), linked: false);
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>());

        var rows = await Service.GetStatusByEmailsAsync([user.Email, phoneOnly.UserName], CancellationToken.None);

        Assert.That(rows.Success, Is.True);
        Assert.That(rows.Model.Select(r => r.NotLinked), Is.All.True);
        Assert.That(rows.Model.Select(r => r.Available), Is.All.False);
    }

    [Test]
    public async Task Status_LinkedUser_NotLinkedFalse_StaffUserTrue()
    {
        var linked = await CreateUserAsync();
        _mode.StaffEmailDomains = ["example.org"];
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new() { TenantUserId = linked.Id }
        });

        var asStaff = await Service.GetStatusByEmailsAsync([linked.Email], CancellationToken.None);
        var selfAsStaff = await Service.GetStatusAsync(linked.Id, CancellationToken.None);
        _mode.StaffEmailDomains = [];
        var asCustomer = await Service.GetStatusByEmailsAsync([linked.Email], CancellationToken.None);

        Assert.That(asStaff.Model.Single().NotLinked, Is.True, "a staff address never has a central account");
        Assert.That(asStaff.Model.Single().Available, Is.False);
        Assert.That(selfAsStaff.Model.Available, Is.False, "self status agrees with the admin status");
        Assert.That(asCustomer.Model.Single().NotLinked, Is.False);
        Assert.That(asCustomer.Model.Single().Available, Is.True);
    }

    [Test]
    public async Task AdminStatus_EchoesAskedKey_ForFoundAndUnfoundRows()
    {
        var phone = UniquePhone();
        await CreatePhoneOnlyUserAsync(phone);
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>());

        var rows = await Service.GetStatusByEmailsAsync([" " + phone[3..] + " ", "+4500000001"], CancellationToken.None);

        Assert.That(rows.Model.Select(r => r.Key), Is.EqualTo(new[] { phone[3..], "+4500000001" }));
        Assert.That(rows.Model[0].UserId, Is.Not.Null);
        Assert.That(rows.Model[1].UserId, Is.Null);
    }

    [Test]
    public async Task AdminStatus_PhoneKey_UserWithoutEmail_DoesNotBreakTheCall()
    {
        var phone = UniquePhone();
        var mode = _mode.Mode;
        _mode.Mode = "Local";
        // Written straight to the table: Identity itself refuses a user without an address.
        var user = new EformUser
        {
            UserName = phone, NormalizedUserName = phone, Email = null, NormalizedEmail = null, FirstName = "Jane",
            LastName = "Doe", Locale = "en", TimeZone = "Europe/Copenhagen", Formats = "de-DE", PhoneNumber = phone,
            SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString("N"),
        };
        await using (var scope = _provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        _created.Add(user.Id);
        _mode.Mode = mode;
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>());

        var rows = await Service.GetStatusByEmailsAsync([phone], CancellationToken.None);

        Assert.That(rows.Success, Is.True, rows.Message);
        Assert.That(rows.Model.Single().UserId, Is.EqualTo(user.Id));
        Assert.That(rows.Model.Single().Email, Is.Empty);
        Assert.That(rows.Model.Single().NotLinked, Is.True);
    }

    [Test]
    public async Task Status_LocalMode_NotLinkedFalse_NoPortalCall()
    {
        var user = await CreateUserAsync(linked: false);
        _mode.Mode = "Local";

        var rows = await Service.GetStatusByEmailsAsync([user.Email], CancellationToken.None);

        Assert.That(rows.Model.Single().NotLinked, Is.False);
        Assert.That(_client.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public async Task Status_PortalDown_NotLinkedFalse()
    {
        var linked = await CreateUserAsync();
        var unlinked = await CreateUserAsync(linked: false);
        _client.StatusAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<CentralStatusItem>)null);

        var rows = await Service.GetStatusByEmailsAsync([linked.Email, unlinked.Email], CancellationToken.None);

        Assert.That(rows.Success, Is.False);
        Assert.That(rows.Message, Is.EqualTo(ContactReasons.StatusUnavailable));
        Assert.That(rows.Model.Select(r => r.NotLinked), Is.All.False);
    }

    [Test]
    public async Task Status_PassesSmsPendingEmailPending()
    {
        var worker = await CreateUserAsync(phone: "12345678");
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new() { TenantUserId = worker.Id, SmsPending = true, EmailPending = true }
        });

        var rows = await Service.GetStatusByEmailsAsync([worker.Email], CancellationToken.None);
        var self = await Service.GetStatusAsync(worker.Id, CancellationToken.None);

        Assert.That(rows.Model.Single().SmsPending, Is.True);
        Assert.That(rows.Model.Single().EmailPending, Is.True);
        Assert.That(self.Model.SmsPending, Is.True);
        Assert.That(self.Model.EmailPending, Is.True);
    }

    [Test]
    public async Task SelfStatus_PhoneOnly_EmailEmpty()
    {
        var phone = UniquePhone();
        var worker = await CreatePhoneOnlyUserAsync(phone);
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>
        {
            new() { TenantUserId = worker.Id, Phone = phone, PhoneConfirmed = true }
        });

        var self = await Service.GetStatusAsync(worker.Id, CancellationToken.None);

        Assert.That(self.Model.Email, Is.Empty);
        Assert.That(self.Model.Phone, Is.EqualTo(phone));
        Assert.That(self.Model.PhoneConfirmed, Is.True);
    }

    [Test]
    public async Task SendEmailChannel_PhoneOnlyUser_InvalidTarget()
    {
        var worker = await CreatePhoneOnlyUserAsync(UniquePhone());

        var sent = await Service.SendCodeAsync(worker.Id, Mail(worker.Email), CancellationToken.None);

        Assert.That(sent.Success, Is.False);
        Assert.That(sent.Message, Is.EqualTo(ContactReasons.InvalidTarget));
        await _client.DidNotReceive().SendContactCodeAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public void AdminUsersList_PhoneOnly_EmailBlank()
    {
        var phone = UniquePhone();
        var rows = new List<UserInfoViewModel>
        {
            new() { Id = 2, Email = PhoneOnlyLogin.SyntheticEmail(phone) },
            new() { Id = 3, Email = "jane.doe@example.org" },
            new() { Id = 4, Email = null },
        };

        AdminService.BlankSyntheticEmails(rows);

        Assert.That(rows.Select(r => r.Email), Is.EqualTo(new[] { "", "jane.doe@example.org", null }));
    }

    [Test]
    public void AdminUserRead_PhoneOnly_EmailBlank()
    {
        Assert.That(AdminService.DisplayEmail(PhoneOnlyLogin.SyntheticEmail(UniquePhone())), Is.Empty);
        Assert.That(AdminService.DisplayEmail("jane.doe@example.org"), Is.EqualTo("jane.doe@example.org"));
    }

    [TestCase("")]
    [TestCase(null)]
    [TestCase("same")]
    public void AdminUserUpdate_PhoneOnly_BlankOrSameAddress_KeepsLogin(string incoming)
    {
        var phone = UniquePhone();
        var synthetic = PhoneOnlyLogin.SyntheticEmail(phone);
        var user = new EformUser { UserName = phone, Email = synthetic };

        AdminService.ApplyLoginEmail(user, incoming == "same" ? synthetic.ToUpperInvariant() : incoming);

        Assert.That(user.UserName, Is.EqualTo(phone));
        Assert.That(user.Email, Is.EqualTo(synthetic));
    }

    [Test]
    public void AdminUserUpdate_PhoneOnly_RealAddress_MovesToEmailShape_NormalUserUnchanged()
    {
        var phone = UniquePhone();
        var phoneOnly = new EformUser { UserName = phone, Email = PhoneOnlyLogin.SyntheticEmail(phone) };
        var normal = new EformUser { UserName = "jane.doe@example.org", Email = "jane.doe@example.org" };

        AdminService.ApplyLoginEmail(phoneOnly, "jane.doe@example.org");
        AdminService.ApplyLoginEmail(normal, "john.doe@example.org");

        Assert.That((phoneOnly.UserName, phoneOnly.Email), Is.EqualTo(("jane.doe@example.org", "jane.doe@example.org")));
        Assert.That((normal.UserName, normal.Email), Is.EqualTo(("john.doe@example.org", "john.doe@example.org")));
    }

    [TestCase("12345678", Phone)]
    [TestCase("12 34-56 78", Phone)]
    [TestCase("004512345678", Phone)]
    [TestCase("+4512345678", Phone)]
    [TestCase("+46701234567", "+46701234567")]
    [TestCase("01234567", null)]
    [TestCase("1234567", null)]
    [TestCase("+0451234567", null)]
    [TestCase("phone", null)]
    [TestCase(null, null)]
    public void ToE164_DanishByDefault(string input, string expected)
        => Assert.That(ContactVerificationService.ToE164(input), Is.EqualTo(expected));
}
