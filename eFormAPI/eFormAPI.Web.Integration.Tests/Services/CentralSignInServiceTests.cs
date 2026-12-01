using System;
using System.Collections.Generic;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using eFormAPI.Web.Controllers;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Infrastructure.Models.Auth;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Integration.Tests.Identity;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.Cache.AuthCache;
using eFormAPI.Web.Services.CentralLogin;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services;

/// <summary>
/// Central web sign-in end to end, over the REAL Identity store: an RS256 assertion minted
/// the way my.microting.com mints it goes through the real <see cref="CentralSignInController"/>,
/// the real <see cref="DelegatedAssertionValidator"/> (JWKS served from a stub handler) and the
/// real <see cref="CentralSignInService"/>, and comes back as the tenant's own token from the
/// real <see cref="AuthService"/>.
///
/// DbTestFixture.ClearDb() truncates a schema this project does not use, so every test uses
/// GUID-unique accounts and IdentityTestHost deletes the users it made.
/// </summary>
[TestFixture]
public class CentralSignInServiceTests : DbTestFixture
{
    private const string CustomerNo = "1043";
    private const string Issuer = "https://my.microting.com";

    private RSA _rsa;
    private string _kid;
    private MemoryCache _cache;
    private IdentityModeOptions _identity;
    private DelegatedAccessOptions _delegated;
    private ApplicationSettings _appSettings;

    [SetUp]
    public void SetUpKeys()
    {
        _rsa = RSA.Create(2048);
        _kid = "portal-key-" + Guid.NewGuid().ToString("N")[..8];
        _cache = new MemoryCache(new MemoryCacheOptions());
        _identity = new IdentityModeOptions { Mode = "Central", CustomerNo = CustomerNo };
        _delegated = new DelegatedAccessOptions();
        _appSettings = new ApplicationSettings();
    }

    [TearDown]
    public void TearDownKeys()
    {
        _cache.Dispose();
        _rsa.Dispose();
    }

    // ----------------------------------------------------------------- wiring

    private static IOptionsMonitor<T> Monitor<T>(Func<T> value)
    {
        var monitor = Substitute.For<IOptionsMonitor<T>>();
        monitor.CurrentValue.Returns(_ => value());
        return monitor;
    }

    private DelegatedAssertionValidator Validator()
    {
        var handlerBody = JwksFor(_rsa, _kid);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>())
            .Returns(_ => new HttpClient(new StubJwksHandler(handlerBody)));

        return new DelegatedAssertionValidator(
            Monitor(() => _delegated), Monitor(() => _identity), Substitute.For<ISiteAddressProvider>(),
            factory, _cache, NullLogger<DelegatedAssertionValidator>.Instance);
    }

    private CentralSignInService Service(IdentityTestHost host)
    {
        var tokenOptions = Substitute.For<IOptions<EformTokenOptions>>();
        tokenOptions.Value.Returns(new EformTokenOptions
        {
            SigningKey = "central-sign-in-test-signing-key-long-enough-for-hmac-sha256",
            Issuer = "tenant-under-test"
        });
        var appSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
        appSettings.Value.Returns(_ => _appSettings);
        var userService = Substitute.For<IUserService>();
        userService.GetFirstUserIdInDb().Returns(1);
        var claimsService = Substitute.For<IClaimsService>();
        claimsService.GetUserPermissions(Arg.Any<int>(), Arg.Any<bool>()).Returns(new List<Claim>());

        var authService = new AuthService(
            tokenOptions,
            Substitute.For<ILogger<AuthService>>(),
            appSettings,
            host.RoleManager,
            Substitute.For<SignInManager<EformUser>>(
                Substitute.For<UserManager<EformUser>>(
                    Substitute.For<IUserStore<EformUser>>(), null, null, null, null, null, null, null, null),
                Substitute.For<Microsoft.AspNetCore.Http.IHttpContextAccessor>(),
                Substitute.For<IUserClaimsPrincipalFactory<EformUser>>(),
                null, null, null, null),
            host.UserManager,
            userService,
            Substitute.For<ILocalizationService>(),
            claimsService,
            Substitute.For<IAuthCacheService>());

        return new CentralSignInService(host.UserManager, authService, userService, appSettings,
            NullLogger<CentralSignInService>.Instance);
    }

    private CentralSignInController Controller(IdentityTestHost host)
        => Controller(Service(host));

    private CentralSignInController Controller(ICentralSignInService service)
        => new(Monitor(() => _identity), Validator(), service, NullLogger<CentralSignInController>.Instance);

    private async Task<IdentityTestHost> NewHostAsync()
    {
        var host = new IdentityTestHost(DbContext);
        await host.EnsureRoleAsync(EformRole.User);
        await host.EnsureRoleAsync(EformRole.Admin);
        return host;
    }

    /// <summary>An active, confirmed tenant user in <paramref name="role"/>, linked to a fresh central account.</summary>
    private static async Task<(EformUser User, string AccountId)> LinkedUserAsync(IdentityTestHost host, string role)
    {
        var user = await host.CreateUserAsync("Jane-Doe-Pass-1!");
        Assert.That((await host.UserManager.AddToRoleAsync(user, role)).Succeeded, Is.True);
        var accountId = Guid.NewGuid().ToString();
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, accountId);
        return (user, accountId);
    }

    private static Task<IActionResult> Post(CentralSignInController controller, string assertion)
        => controller.SignInCentral(new DelegatedSignInModel { Assertion = assertion }, CancellationToken.None);

    private static EformAuthorizeResult AssertToken(IActionResult response)
    {
        var ok = response as OkObjectResult;
        Assert.That(ok, Is.Not.Null, $"expected 200, got {response?.GetType().Name}");
        var result = (OperationDataResult<EformAuthorizeResult>)ok!.Value!;
        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Model.AccessToken, Is.Not.Empty);
        return result.Model;
    }

    private static void AssertRefused(IActionResult response)
    {
        var refused = response as UnauthorizedObjectResult;
        Assert.That(refused, Is.Not.Null, $"expected 401, got {response?.GetType().Name}");
        var body = (OperationResult)refused!.Value!;
        Assert.That(body.Success, Is.False);
        Assert.That(body.Message, Is.EqualTo("CentralSignInRefused"));
    }

    // ----------------------------------------------------------------- the endpoint

    [Test]
    public async Task CentralEndpoint_ValidAssertion_ReturnsToken()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);

        var model = AssertToken(await Post(Controller(host), MintCentral(accountId, user.Id)));

        Assert.That(model.Id, Is.EqualTo(user.Id));
        Assert.That(model.UserName, Is.EqualTo(user.UserName));
        Assert.That(model.Role, Is.EqualTo(EformRole.User));
        var issued = new JwtSecurityTokenHandler().ReadJwtToken(model.AccessToken);
        Assert.That(issued.Issuer, Is.EqualTo("tenant-under-test"), "the tenant's own token, not the portal's");
    }

    [Test]
    public async Task Central_ShadowMode_ReturnsToken()
    {
        _identity.Mode = "Shadow";
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);

        AssertToken(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_TenantAdmin_IsAllowed()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.Admin);

        var model = AssertToken(await Post(Controller(host), MintCentral(accountId, user.Id)));

        Assert.That(model.Role, Is.EqualTo(EformRole.Admin));
    }

    [Test]
    public async Task CentralEndpoint_RefusesDelegatedAssertion()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);

        // The same account and user, minted the delegated way (no kind, a role template).
        AssertRefused(await Post(Controller(host),
            MintToken(accountId, kind: null, roleTemplate: "advisor", tuid: user.Id.ToString())));
        AssertRefused(await Post(Controller(host),
            MintToken(accountId, kind: "delegated", roleTemplate: "advisor", tuid: null)));
    }

    [Test]
    public async Task DelegatedEndpoint_RefusesKindCentral()
    {
        _delegated.Enabled = true;
        _delegated.Issuer = Issuer;
        _delegated.JwksUri = "https://my.microting.com/.well-known/jwks.json";
        _delegated.Audience = CustomerNo;
        var signIn = Substitute.For<IDelegatedSignInService>();
        var controller = new DelegatedSignInController(Monitor(() => _delegated), Validator(), signIn);

        // Everything the delegated endpoint needs, role template included; only kind=central differs.
        var response = await controller.SignInDelegated(
            new DelegatedSignInModel { Assertion = MintToken("account-1", kind: "central", roleTemplate: "advisor", tuid: "42") },
            CancellationToken.None);

        Assert.That(response, Is.InstanceOf<UnauthorizedObjectResult>());
        await signIn.DidNotReceiveWithAnyArgs().SignInAsync(default!, default);
    }

    [Test]
    public async Task Central_TuidMismatch_Refused()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        var (other, _) = await LinkedUserAsync(host, EformRole.User);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, other.Id)));
        Assert.That(user.Id, Is.Not.EqualTo(other.Id));
    }

    [Test]
    public async Task Central_UnknownLink_Refused_NoProvisioning()
    {
        await using var host = await NewHostAsync();
        var (user, _) = await LinkedUserAsync(host, EformRole.User);
        var usersBefore = await DbContext.Users.AsNoTracking().CountAsync();
        var linksBefore = await DbContext.Set<IdentityUserLogin<int>>().AsNoTracking().CountAsync();

        AssertRefused(await Post(Controller(host), MintCentral(Guid.NewGuid().ToString(), user.Id)));

        Assert.That(await DbContext.Users.AsNoTracking().CountAsync(), Is.EqualTo(usersBefore), "no user is created");
        Assert.That(await DbContext.Set<IdentityUserLogin<int>>().AsNoTracking().CountAsync(), Is.EqualTo(linksBefore),
            "no link is created");
    }

    [Test]
    public async Task Central_DelegatedLinkOnly_Refused()
    {
        // Matching is on (central provider, account id) only: the same key under the
        // delegated provider resolves nothing here.
        await using var host = await NewHostAsync();
        var user = await host.CreateUserAsync("Jane-Doe-Pass-1!");
        await host.UserManager.AddToRoleAsync(user, EformRole.User);
        var accountId = Guid.NewGuid().ToString();
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingDelegated, accountId);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_DelegatedPrincipal_Refused()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingDelegated, Guid.NewGuid().ToString());

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_InactiveUser_Refused()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        user.IsActive = false;
        await host.UserManager.UpdateAsync(user);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_UnconfirmedEmail_Refused()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        user.EmailConfirmed = false;
        await host.UserManager.UpdateAsync(user);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_UserWithoutRole_Refused()
    {
        await using var host = await NewHostAsync();
        var user = await host.CreateUserAsync("Jane-Doe-Pass-1!");
        var accountId = Guid.NewGuid().ToString();
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, accountId);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_TenantLockedUser_Refused()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        await host.LockOutAsync(user.Id);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_TwoFactorForced_NotEnrolled_Refused()
    {
        _appSettings.IsTwoFactorForced = true;
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task Central_TwoFactorForced_Enrolled_ReturnsToken(bool twoFactorEnabled, bool authenticatorEnabled)
    {
        _appSettings.IsTwoFactorForced = true;
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        user.TwoFactorEnabled = twoFactorEnabled;
        user.IsGoogleAuthenticatorEnabled = authenticatorEnabled;
        Assert.That((await host.UserManager.UpdateAsync(user)).Succeeded, Is.True);

        AssertToken(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_SignInServiceThrows_RefusedUniformly()
    {
        var service = Substitute.For<ICentralSignInService>();
        service.SignInAsync(Arg.Any<DelegatedAssertion>(), Arg.Any<CancellationToken>())
            .Returns<Task<OperationDataResult<EformAuthorizeResult>>>(_ => throw new InvalidOperationException("db down"));

        AssertRefused(await Post(Controller(service), MintCentral(Guid.NewGuid().ToString(), 42)));
    }

    [Test]
    public async Task Central_CancelledRequest_IsNotSwallowed()
    {
        var service = Substitute.For<ICentralSignInService>();
        service.SignInAsync(Arg.Any<DelegatedAssertion>(), Arg.Any<CancellationToken>())
            .Returns<Task<OperationDataResult<EformAuthorizeResult>>>(_ => throw new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Post(Controller(service), MintCentral(Guid.NewGuid().ToString(), 42)));
    }

    [TestCase("Local")]
    [TestCase("")]
    public async Task Central_LocalMode_Refused(string mode)
    {
        _identity.Mode = mode;
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);

        AssertRefused(await Post(Controller(host), MintCentral(accountId, user.Id)));
    }

    [Test]
    public async Task Central_Replay_Refused()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        var assertion = MintCentral(accountId, user.Id);

        AssertToken(await Post(Controller(host), assertion));
        AssertRefused(await Post(Controller(host), assertion));
    }

    [Test]
    public async Task Central_SignInService_RefusesADelegatedAssertionHandedToItDirectly()
    {
        await using var host = await NewHostAsync();
        var (user, accountId) = await LinkedUserAsync(host, EformRole.User);
        var delegatedShaped = new DelegatedAssertion(accountId, "", "advisor", "jti-1",
            DateTimeOffset.UtcNow.AddMinutes(2), "state-1", TenantUserId: user.Id);

        var result = await Service(host).SignInAsync(delegatedShaped, CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("CentralSignInRefused"));
    }

    // ----------------------------------------------------------------- minting

    private string MintCentral(string accountId, int tenantUserId)
        => MintToken(accountId, kind: "central", roleTemplate: null, tuid: tenantUserId.ToString());

    private string MintToken(string accountId, string kind, string roleTemplate, string tuid)
    {
        var claims = new List<Claim>
        {
            new("sub", accountId),
            new("jti", Guid.NewGuid().ToString()),
            new("state", "tenant-nonce-1")
        };
        foreach (var (type, value) in new[] { ("kind", kind), ("role_template", roleTemplate) })
        {
            if (value != null)
            {
                claims.Add(new Claim(type, value));
            }
        }

        if (tuid != null)
        {
            // The portal mints tuid as a JSON number; a non-numeric value stays a string.
            claims.Add(long.TryParse(tuid, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)
                ? new Claim("tuid", tuid, ClaimValueTypes.Integer)
                : new Claim("tuid", tuid));
        }

        var now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            Issuer, CustomerNo, claims, now.AddSeconds(-5), now.AddSeconds(120),
            new SigningCredentials(new RsaSecurityKey(_rsa) { KeyId = _kid }, SecurityAlgorithms.RsaSha256)));
    }

    private static string JwksFor(RSA rsa, string kid)
    {
        var parameters = rsa.ExportParameters(false);
        return JsonSerializer.Serialize(new
        {
            keys = new[]
            {
                new
                {
                    kty = "RSA", use = "sig", alg = "RS256", kid,
                    n = Base64UrlEncoder.Encode(parameters.Modulus),
                    e = Base64UrlEncoder.Encode(parameters.Exponent)
                }
            }
        });
    }

    private sealed class StubJwksHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
    }
}
