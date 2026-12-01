using System;
using System.Collections.Generic;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Tests;

/// <summary>
/// The central half of the shared assertion validator (central-login spec §13.7): a central
/// assertion is accepted only at <see cref="AssertionKind.Central"/>, a delegated one only at
/// <see cref="AssertionKind.Delegated"/>, and the central trust settings (mode gate, default
/// issuer and JWKS, the tenant's customer number as audience) are applied. The signature,
/// algorithm and claim-shape attacks the two kinds share are covered by
/// <see cref="DelegatedAssertionValidatorTests"/>.
/// </summary>
[TestFixture]
public sealed class CentralAssertionValidatorTests : IDisposable
{
    private const string CustomerNo = "1043";

    private RSA _rsa;
    private string _kid;
    private StubJwksHandler _handler;
    private IHttpClientFactory _httpClientFactory;
    private MemoryCache _cache;
    private DelegatedAccessOptions _delegated;
    private IdentityModeOptions _identity;
    private ISiteAddressProvider _siteAddress;

    [SetUp]
    public void SetUp()
    {
        _rsa = RSA.Create(2048);
        _kid = "portal-key-" + Guid.NewGuid().ToString("N")[..8];
        _handler = new StubJwksHandler { Body = JwksFor(_rsa, _kid) };

        _httpClientFactory = Substitute.For<IHttpClientFactory>();
        _httpClientFactory.CreateClient(Arg.Any<string>())
            .Returns(_ => new HttpClient(_handler, disposeHandler: false));

        _cache = new MemoryCache(new MemoryCacheOptions());

        // A tenant switched to Central with nothing else configured: delegated access off,
        // so issuer and JWKS come from the central defaults.
        _delegated = new DelegatedAccessOptions();
        _identity = new IdentityModeOptions { Mode = "Central", CustomerNo = CustomerNo };
        _siteAddress = Substitute.For<ISiteAddressProvider>();
        _siteAddress.GetSiteAddressAsync().Returns("");
    }

    [TearDown]
    public void TearDown() => Dispose();

    public void Dispose()
    {
        _cache?.Dispose();
        _handler?.Dispose();
        _rsa?.Dispose();
    }

    private DelegatedAssertionValidator CreateValidator()
    {
        var delegated = Substitute.For<IOptionsMonitor<DelegatedAccessOptions>>();
        delegated.CurrentValue.Returns(_ => _delegated);
        var identity = Substitute.For<IOptionsMonitor<IdentityModeOptions>>();
        identity.CurrentValue.Returns(_ => _identity);

        return new DelegatedAssertionValidator(delegated, identity, _siteAddress, _httpClientFactory, _cache,
            NullLogger<DelegatedAssertionValidator>.Instance);
    }

    private static void AssertRefused(OperationDataResult<DelegatedAssertion> result)
    {
        Assert.That(result.Success, Is.False);
        Assert.That(result.Model, Is.Null);
        Assert.That(result.Message, Is.EqualTo("DelegatedAssertionRejected"));
    }

    private Task<OperationDataResult<DelegatedAssertion>> ValidateCentral(string token)
        => CreateValidator().ValidateAsync(token, AssertionKind.Central, CancellationToken.None);

    // ----------------------------------------------------------------- happy paths

    [Test]
    public async Task Central_WellFormedAssertion_Succeeds()
    {
        var jti = Guid.NewGuid().ToString();

        var result = await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: jti, tuid: "42", expires: null));

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Model.Kind, Is.EqualTo("central"));
        Assert.That(result.Model.TenantUserId, Is.EqualTo(42));
        Assert.That(result.Model.Subject, Is.EqualTo("account-1"));
        Assert.That(result.Model.JwtId, Is.EqualTo(jti));
        Assert.That(result.Model.RoleTemplate, Is.Empty);
        Assert.That(result.Model.State, Is.EqualTo("tenant-nonce-1"));
    }

    [Test]
    public async Task Central_UsesTheDefaultJwks_WhenDelegatedAccessHasNone()
    {
        var result = await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null));

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(_handler.LastUri, Is.EqualTo(DelegatedAssertionValidator.DefaultCentralJwksUri));
    }

    [Test]
    public async Task Central_UsesDelegatedAccessIssuerAndJwks_WhenSet()
    {
        _delegated.Issuer = "https://portal.example.org";
        _delegated.JwksUri = "https://portal.example.org/jwks.json";

        AssertRefused(await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null)));
        Assert.That(_handler.LastUri, Is.EqualTo("https://portal.example.org/jwks.json"));

        var result = await ValidateCentral(MintCentral(issuer: "https://portal.example.org", audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null));
        Assert.That(result.Success, Is.True, result.Message);
    }

    [Test]
    public async Task Central_DoesNotNeedDelegatedAccessEnabled()
    {
        _delegated.Enabled = false;

        var result = await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null));

        Assert.That(result.Success, Is.True, result.Message);
    }

    [Test]
    public async Task Central_ShadowMode_IsAccepted()
    {
        _identity.Mode = "Shadow";

        var result = await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null));

        Assert.That(result.Success, Is.True, result.Message);
    }

    [Test]
    public async Task Delegated_ExplicitKindDelegated_IsAccepted()
    {
        UseDelegatedAccess();

        var result = await CreateValidator().ValidateAsync(
            MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: "delegated", roleTemplate: "advisor", tuid: null, expires: null), CancellationToken.None);

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Model.Kind, Is.EqualTo("delegated"));
        Assert.That(result.Model.TenantUserId, Is.Zero);
    }

    // ----------------------------------------------------------------- kind separation

    [Test]
    public async Task CentralEndpoint_RefusesDelegatedAssertion()
    {
        // A perfectly valid delegated assertion for this tenant: no kind, a role template.
        AssertRefused(await ValidateCentral(MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: null, roleTemplate: "advisor", tuid: null, expires: null)));
        AssertRefused(await ValidateCentral(MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: "delegated", roleTemplate: "advisor", tuid: null, expires: null)));
        // Even with a tuid added, the missing kind is what refuses it.
        AssertRefused(await ValidateCentral(MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: null, roleTemplate: null, tuid: "42", expires: null)));
    }

    [Test]
    public async Task DelegatedEndpoint_RefusesKindCentral()
    {
        UseDelegatedAccess();

        // Carries everything the delegated path needs, role template included: only the
        // kind can be what refuses it.
        var token = MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: "central", roleTemplate: "advisor", tuid: "42", expires: null);

        AssertRefused(await CreateValidator().ValidateAsync(token, CancellationToken.None));
        AssertRefused(await CreateValidator().ValidateAsync(
            MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: "central", roleTemplate: "advisor", tuid: "42", expires: null), AssertionKind.Delegated,
            CancellationToken.None));
    }

    [TestCase("Central")]
    [TestCase("central ")]
    [TestCase("other")]
    public async Task Central_KindNotExactlyCentral_IsRefused(string kind)
        => AssertRefused(await ValidateCentral(MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: kind, roleTemplate: null, tuid: "42", expires: null)));

    [Test]
    public async Task Central_WithARoleTemplate_IsRefused()
        => AssertRefused(await ValidateCentral(MintToken(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, kind: "central", roleTemplate: "advisor", tuid: "42", expires: null)));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0")]
    [TestCase("-3")]
    [TestCase("abc")]
    [TestCase("1.5")]
    [TestCase(" 7")]
    [TestCase("99999999999")]
    public async Task Central_WithoutAValidTuid_IsRefused(string tuid)
        => AssertRefused(await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: tuid, expires: null)));

    // ----------------------------------------------------------------- trust settings

    [TestCase("Local")]
    [TestCase("")]
    [TestCase("bogus")]
    public async Task Central_LocalMode_Refused(string mode)
    {
        _identity.Mode = mode;

        AssertRefused(await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null)));
        Assert.That(_handler.RequestCount, Is.Zero, "a tenant not in central login must not even fetch keys");
    }

    [Test]
    public async Task Central_WrongAudience_IsRefused()
        => AssertRefused(await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: "1054", subject: "account-1", jti: null, tuid: "42", expires: null)));

    [Test]
    public async Task Central_AudienceFallsBackToDelegatedAccessAudience()
    {
        _identity.CustomerNo = "";
        _delegated.Audience = "1054";

        var result = await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: "1054", subject: "account-1", jti: null, tuid: "42", expires: null));

        Assert.That(result.Success, Is.True, result.Message);
    }

    [Test]
    public async Task Central_AudienceFallsBackToTheSiteAddress()
    {
        _identity.CustomerNo = "";
        _siteAddress.GetSiteAddressAsync().Returns("https://966.microting.com");

        var result = await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: "966", subject: "account-1", jti: null, tuid: "42", expires: null));

        Assert.That(result.Success, Is.True, result.Message);
    }

    [Test]
    public async Task Central_SiteAddressIsReadOnce_AcrossRequests()
    {
        _identity.CustomerNo = "";
        _siteAddress.GetSiteAddressAsync().Returns("https://966.microting.com");
        var validator = CreateValidator();

        for (var i = 0; i < 3; i++)
        {
            var result = await validator.ValidateAsync(MintCentral(issuer: DefaultIssuer, audience: "966", subject: "account-1", jti: null, tuid: "42", expires: null), AssertionKind.Central,
                CancellationToken.None);
            Assert.That(result.Success, Is.True, result.Message);
        }

        await _siteAddress.Received(1).GetSiteAddressAsync();
    }

    [Test]
    public async Task Central_NoResolvableCustomerNumber_IsRefused()
    {
        _identity.CustomerNo = "";
        _siteAddress.GetSiteAddressAsync().Returns("localhost");

        AssertRefused(await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null)));
        Assert.That(_handler.RequestCount, Is.Zero);
    }

    [Test]
    public async Task Central_LifetimeBeyondFiveMinutes_IsRefused()
        => AssertRefused(await ValidateCentral(MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: DateTime.UtcNow.AddMinutes(30))));

    [Test]
    public async Task Central_Replay_Refused()
    {
        var token = MintCentral(issuer: DefaultIssuer, audience: CustomerNo, subject: "account-1", jti: null, tuid: "42", expires: null);
        var validator = CreateValidator();

        var first = await validator.ValidateAsync(token, AssertionKind.Central, CancellationToken.None);
        var second = await validator.ValidateAsync(token, AssertionKind.Central, CancellationToken.None);

        Assert.That(first.Success, Is.True, first.Message);
        AssertRefused(second);
    }

    // ----------------------------------------------------------------- helpers

    private void UseDelegatedAccess()
    {
        _delegated.Enabled = true;
        _delegated.Issuer = DelegatedAssertionValidator.DefaultCentralIssuer;
        _delegated.JwksUri = "https://my.microting.com/.well-known/jwks.json";
        _delegated.Audience = CustomerNo;
    }

    private const string DefaultIssuer = "https://my.microting.com";

    private string MintCentral(
        string issuer,
        string audience,
        string subject,
        string jti,
        string tuid,
        DateTime? expires)
        => MintToken(issuer, audience, subject, jti, "central", null, tuid, expires);

    private string MintToken(
        string issuer,
        string audience,
        string subject,
        string jti,
        string kind,
        string roleTemplate,
        string tuid,
        DateTime? expires)
    {
        var claims = new List<Claim>
        {
            new("sub", subject),
            new("jti", jti ?? Guid.NewGuid().ToString()),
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
        var descriptor = new JwtSecurityToken(
            issuer, audience, claims, now.AddSeconds(-5), expires ?? now.AddSeconds(120),
            new SigningCredentials(new RsaSecurityKey(_rsa) { KeyId = _kid }, SecurityAlgorithms.RsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(descriptor);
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

    private sealed class StubJwksHandler : HttpMessageHandler
    {
        private int _requestCount;

        public string Body { get; init; } = "{\"keys\":[]}";
        public string LastUri { get; private set; }
        public int RequestCount => Volatile.Read(ref _requestCount);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requestCount);
            LastUri = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Body, Encoding.UTF8, "application/json")
            });
        }
    }
}
