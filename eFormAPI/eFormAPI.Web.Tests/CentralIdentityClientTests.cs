using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using eFormAPI.Web.Services.CentralLogin;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Tests;

[TestFixture]
public sealed class CentralIdentityClientTests
{
    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();
        public List<string> Bodies { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));
            return respond(request);
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK)
        => new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static CentralIdentityClient Make(
        HttpMessageHandler handler, string serverUrl = "https://portal.example.org/central", string secret = "s3cret",
        string customerNo = "855", string audience = "", string siteAddress = "", ISiteAddressProvider? site = null,
        ILogger<CentralIdentityClient>? logger = null)
    {
        if (site == null)
        {
            site = Substitute.For<ISiteAddressProvider>();
            site.GetSiteAddressAsync().Returns(siteAddress);
        }
        return new CentralIdentityClient(
            new HttpClient(handler),
            Monitor(new IdentityModeOptions { ServerUrl = serverUrl, ClientSecret = secret, CustomerNo = customerNo }),
            Monitor(new DelegatedAccessOptions { Audience = audience }),
            site,
            logger ?? NullLogger<CentralIdentityClient>.Instance);
    }

    /// <summary>The levels the client logged, read from an NSubstitute logger's received calls.</summary>
    private static List<LogLevel> Levels(ILogger<CentralIdentityClient> log) =>
        log.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(c => (LogLevel)c.GetArguments()[0]!)
            .ToList();

    private static IOptionsMonitor<T> Monitor<T>(T v)
    {
        var m = Substitute.For<IOptionsMonitor<T>>();
        m.CurrentValue.Returns(v);
        return m;
    }

    private static Task<CentralVerifyOutcome> Verify(CentralIdentityClient c)
        => c.VerifyAsync(7, "acc-1", "pw", "stamp", CancellationToken.None);

    [TestCase("ok", CentralVerifyOutcome.Ok)]
    [TestCase("invalid", CentralVerifyOutcome.Invalid)]
    [TestCase("locked", CentralVerifyOutcome.Locked)]
    [TestCase("disabled", CentralVerifyOutcome.Disabled)]
    [TestCase("stale", CentralVerifyOutcome.Stale)]
    [TestCase("not_linked", CentralVerifyOutcome.NotLinked)]
    [TestCase("surprise", CentralVerifyOutcome.Unreachable)]
    public async Task Verify_MapsEveryResult(string result, CentralVerifyOutcome expected)
    {
        var c = Make(new Stub(_ => Json($"{{\"result\":\"{result}\"}}")));
        Assert.That(await Verify(c), Is.EqualTo(expected));
    }

    private static IEnumerable<Exception> TransportFailures()
    {
        yield return new TaskCanceledException();
        yield return new HttpRequestException("down");
    }

    [TestCase(HttpStatusCode.RequestTimeout)]
    [TestCase(HttpStatusCode.TooManyRequests)]
    public async Task Verify_408And429_AreUnreachable(HttpStatusCode code)
    {
        var c = Make(new Stub(_ => Json("{\"result\":\"invalid\"}", code)));
        Assert.That(await Verify(c), Is.EqualTo(CentralVerifyOutcome.Unreachable));
    }

    [Test]
    public async Task CallerCancelled_IsLoggedBelowWarning()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var log = Substitute.For<ILogger<CentralIdentityClient>>();
        log.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var c = Make(new ThrowingHandler(new OperationCanceledException()), logger: log);
        Assert.That(await c.VerifyAsync(7, "acc-1", "pw", "stamp", cts.Token), Is.EqualTo(CentralVerifyOutcome.Unreachable));
        Assert.That(Levels(log), Is.Not.Empty);
        Assert.That(Levels(log), Has.None.EqualTo(LogLevel.Warning));
    }

    [Test]
    public async Task TimeoutWithoutCallerCancel_IsStillAWarning()
    {
        var log = Substitute.For<ILogger<CentralIdentityClient>>();
        log.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var c = Make(new ThrowingHandler(new TaskCanceledException()), logger: log);
        Assert.That(await Verify(c), Is.EqualTo(CentralVerifyOutcome.Unreachable));
        Assert.That(Levels(log), Does.Contain(LogLevel.Warning));
    }

    [TestCaseSource(nameof(TransportFailures))]
    public async Task Verify_TransportFailure_IsUnreachable(Exception failure)
    {
        var c = Make(new ThrowingHandler(failure));
        Assert.That(await Verify(c), Is.EqualTo(CentralVerifyOutcome.Unreachable));
    }

    [Test]
    public async Task SiteAddressLookupThrows_IsUnreachable()
    {
        var stub = new Stub(_ => Json("{\"result\":\"ok\"}"));
        var site = Substitute.For<ISiteAddressProvider>();
        site.GetSiteAddressAsync().Returns<string>(_ => throw new InvalidOperationException("db down"));
        var c = Make(stub, customerNo: "", site: site);
        Assert.That(await Verify(c), Is.EqualTo(CentralVerifyOutcome.Unreachable));
        Assert.That(await c.SyncAsync(new CentralSyncPayload(), CancellationToken.None),
            Is.EqualTo(CentralSyncOutcome.Unreachable));
        Assert.That(stub.Requests, Is.Empty);
    }

    [Test]
    public async Task Verify_500_IsUnreachable()
    {
        var c = Make(new Stub(_ => Json("{}", HttpStatusCode.InternalServerError)));
        Assert.That(await Verify(c), Is.EqualTo(CentralVerifyOutcome.Unreachable));
    }

    [TestCase("", "s3cret")]
    [TestCase("https://portal.example.org/central", "")]
    public async Task Verify_NoConfig_IsUnreachable_WithoutCallingNetwork(string url, string secret)
    {
        var stub = new Stub(_ => Json("{\"result\":\"ok\"}"));
        var c = Make(stub, url, secret);
        Assert.That(await Verify(c), Is.EqualTo(CentralVerifyOutcome.Unreachable));
        Assert.That(await c.SyncAsync(new CentralSyncPayload(), CancellationToken.None),
            Is.EqualTo(CentralSyncOutcome.Unreachable));
        await c.ForgotAsync("jane.doe@example.org", CancellationToken.None);
        Assert.That(await c.StatusAsync(new[] { 1 }, CancellationToken.None), Is.Null);
        Assert.That(stub.Requests, Is.Empty);
    }

    [Test]
    public async Task NoCustomerNo_IsUnreachable_WithoutCallingNetwork()
    {
        var stub = new Stub(_ => Json("{\"result\":\"ok\"}"));
        var c = Make(stub, customerNo: "", siteAddress: "https://tenant.example.org");
        Assert.That(await Verify(c), Is.EqualTo(CentralVerifyOutcome.Unreachable));
        Assert.That(stub.Requests, Is.Empty);
    }

    [TestCase("855", "", "", "855")]
    [TestCase("855", "922", "966.microting.com", "855")]
    [TestCase("", "922", "966.microting.com", "922")]
    [TestCase("", "", "https://966.microting.com", "966")]
    [TestCase("", "", "966.microting.com", "966")]
    [TestCase("abc", "0", "https://966.microting.com/x", "966")]
    public async Task SendsBasicAuth_WithCustomerNo(string cfg, string aud, string site, string expectedNo)
    {
        var stub = new Stub(_ => Json("{\"result\":\"ok\"}"));
        var c = Make(stub, customerNo: cfg, audience: aud, siteAddress: site);
        await Verify(c);
        var header = stub.Requests[0].Headers.Authorization!;
        Assert.That(header.Scheme, Is.EqualTo("Basic"));
        Assert.That(Encoding.UTF8.GetString(Convert.FromBase64String(header.Parameter!)), Is.EqualTo($"{expectedNo}:s3cret"));
        Assert.That(stub.Requests[0].RequestUri!.ToString(), Is.EqualTo("https://portal.example.org/central/verify"));
    }

    [Test]
    public async Task Sync_PostsContractBody_AndReturnsOk()
    {
        var stub = new Stub(_ => Json("{\"ok\":true}"));
        var c = Make(stub);
        var payload = new CentralSyncPayload
        {
            TenantUserId = 3, AccountId = "a", PasswordHash = "hash-1", SecurityStamp = "stamp-1", Email = "jane.doe@example.org",
        };
        Assert.That(await c.SyncAsync(payload, CancellationToken.None), Is.EqualTo(CentralSyncOutcome.Accepted));
        Assert.That(stub.Requests[0].Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(stub.Requests[0].RequestUri!.AbsolutePath, Does.EndWith("/sync"));
        Assert.That(stub.Bodies[0], Does.Contain("\"tenantUserId\":3").And.Contain("\"twoFactorEnabled\":false")
            .And.Contain("\"passwordHash\":\"hash-1\"").And.Contain("\"securityStamp\":\"stamp-1\"")
            .And.Contain("\"email\":\"jane.doe@example.org\""));
    }

    [TestCase(HttpStatusCode.OK, "{\"ok\":false}", CentralSyncOutcome.NotAccepted)]
    [TestCase(HttpStatusCode.OK, "not json", CentralSyncOutcome.NotAccepted)]
    [TestCase(HttpStatusCode.NotFound, "{}", CentralSyncOutcome.NotAccepted)]
    [TestCase(HttpStatusCode.UnprocessableEntity, "{}", CentralSyncOutcome.NotAccepted)]
    [TestCase(HttpStatusCode.InternalServerError, "{}", CentralSyncOutcome.Unreachable)]
    [TestCase(HttpStatusCode.BadGateway, "{}", CentralSyncOutcome.Unreachable)]
    [TestCase(HttpStatusCode.RequestTimeout, "{}", CentralSyncOutcome.Unreachable)]
    [TestCase(HttpStatusCode.TooManyRequests, "{}", CentralSyncOutcome.Unreachable)]
    public async Task Sync_MapsAnswers(HttpStatusCode code, string body, CentralSyncOutcome expected)
    {
        var c = Make(new Stub(_ => Json(body, code)));
        Assert.That(await c.SyncAsync(new CentralSyncPayload(), CancellationToken.None), Is.EqualTo(expected));
    }

    [TestCaseSource(nameof(TransportFailures))]
    public async Task Sync_TransportFailure_IsUnreachable(Exception failure)
    {
        var c = Make(new ThrowingHandler(failure));
        Assert.That(await c.SyncAsync(new CentralSyncPayload(), CancellationToken.None),
            Is.EqualTo(CentralSyncOutcome.Unreachable));
    }

    private static CentralCreateAccountPayload NewAccount() => new()
    {
        TenantUserId = 12, Email = "jane.doe@example.org", UserName = "jane.doe@example.org", SecurityStamp = "stamp-2",
        EmailConfirmed = true,
    };

    [Test]
    public async Task CreateAccount_PostsContractBody_AndReturnsAccountId()
    {
        var stub = new Stub(_ => Json("{\"accountId\":\"acc-42\"}"));
        Assert.That(await Make(stub).CreateAccountAsync(NewAccount(), CancellationToken.None), Is.EqualTo(new CentralCreateAccountResult("acc-42", true)));
        Assert.That(stub.Requests[0].Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(stub.Requests[0].RequestUri!.ToString(), Is.EqualTo("https://portal.example.org/central/accounts"));
        Assert.That(stub.Bodies[0], Does.Contain("\"tenantUserId\":12").And.Contain("\"userName\":\"jane.doe@example.org\"")
            .And.Contain("\"securityStamp\":\"stamp-2\"").And.Contain("\"emailConfirmed\":true")
            .And.Contain("\"twoFactorEnabled\":false"));
    }

    [TestCase(HttpStatusCode.Conflict, "{\"reason\":\"duplicate_email\"}", true)]
    [TestCase(HttpStatusCode.UnprocessableEntity, "{}", true)]
    [TestCase(HttpStatusCode.InternalServerError, "{}", false)]
    [TestCase(HttpStatusCode.RequestTimeout, "{}", false)]
    [TestCase(HttpStatusCode.TooManyRequests, "{}", false)]
    [TestCase(HttpStatusCode.OK, "{\"accountId\":\"\"}", true)]
    [TestCase(HttpStatusCode.OK, "{}", true)]
    [TestCase(HttpStatusCode.OK, "not json", true)]
    public async Task CreateAccount_AnyFailure_IsNoAccount_AndSaysWhetherAnswered(HttpStatusCode code, string body,
        bool answered)
    {
        var c = Make(new Stub(_ => Json(body, code)));
        Assert.That(await c.CreateAccountAsync(NewAccount(), CancellationToken.None),
            Is.EqualTo(new CentralCreateAccountResult(null, answered)));
    }

    [TestCaseSource(nameof(TransportFailures))]
    public async Task CreateAccount_TransportFailure_IsNoAccount_Unanswered(Exception failure)
    {
        var c = Make(new ThrowingHandler(failure));
        Assert.That(await c.CreateAccountAsync(NewAccount(), CancellationToken.None),
            Is.EqualTo(new CentralCreateAccountResult(null, false)));
    }

    [Test]
    public async Task CreateAccount_NoConfig_IsNoAccount_Unanswered_WithoutCallingNetwork()
    {
        var stub = new Stub(_ => Json("{\"accountId\":\"acc-42\"}"));
        Assert.That(await Make(stub, secret: "").CreateAccountAsync(NewAccount(), CancellationToken.None),
            Is.EqualTo(new CentralCreateAccountResult(null, false)));
        Assert.That(stub.Requests, Is.Empty);
    }

    [Test]
    public async Task Status_GetsList_WithIdsInQuery()
    {
        var stub = new Stub(_ => Json("[{\"tenantUserId\":3,\"accountId\":\"a\",\"twoFactorEnabled\":true,\"locked\":false,\"methods\":[\"password\"]}]"));
        var status = await Make(stub).StatusAsync(new[] { 3, 4 }, CancellationToken.None);
        Assert.That(status, Has.Count.EqualTo(1));
        Assert.That(status![0].Methods, Is.EqualTo(new[] { "password" }));
        Assert.That(stub.Requests[0].Method, Is.EqualTo(HttpMethod.Get));
        Assert.That(stub.Requests[0].RequestUri!.Query, Is.EqualTo("?tenantUserIds=3,4"));
    }

    [Test]
    public async Task Status_ChunksIdsAndMergesTheAnswers()
    {
        var stub = new Stub(request =>
        {
            var ids = request.RequestUri!.Query["?tenantUserIds=".Length..].Split(',');
            return Json("[" + string.Join(",", ids.Select(id => $"{{\"tenantUserId\":{id},\"methods\":[]}}")) + "]");
        });
        var ids = Enumerable.Range(1, 2 * CentralIdentityClient.StatusChunkSize + 1).ToArray();

        var status = await Make(stub).StatusAsync(ids, CancellationToken.None);

        Assert.That(stub.Requests, Has.Count.EqualTo(3));
        Assert.That(stub.Requests.Select(r => r.RequestUri!.Query.Split(',').Length),
            Is.EqualTo(new[] { CentralIdentityClient.StatusChunkSize, CentralIdentityClient.StatusChunkSize, 1 }));
        Assert.That(status!.Select(s => s.TenantUserId), Is.EqualTo(ids), "every chunk's answer, merged in order");
    }

    [Test]
    public async Task Status_AnyChunkFails_IsNull()
    {
        var calls = 0;
        var stub = new Stub(_ => ++calls == 2 ? Json("{}", HttpStatusCode.BadGateway) : Json("[]"));
        var ids = Enumerable.Range(1, CentralIdentityClient.StatusChunkSize + 1).ToArray();

        Assert.That(await Make(stub).StatusAsync(ids, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Status_NoIds_IsEmpty_WithoutCallingNetwork()
    {
        var stub = new Stub(_ => Json("[]"));
        Assert.That(await Make(stub).StatusAsync(Array.Empty<int>(), CancellationToken.None), Is.Empty);
        Assert.That(stub.Requests, Is.Empty);
    }

    [Test]
    public async Task Forgot_PostsIdentifier_ToForgotPath()
    {
        var stub = new Stub(_ => Json("{}"));
        await Make(stub).ForgotAsync("jane.doe@example.org", CancellationToken.None);
        Assert.That(stub.Requests[0].RequestUri!.AbsolutePath, Does.EndWith("/forgot"));
        Assert.That(stub.Bodies[0], Does.Contain("\"identifier\":\"jane.doe@example.org\""));
    }

    [Test]
    public async Task Status_ReadsContactFields()
    {
        var stub = new Stub(_ => Json("[{\"tenantUserId\":3,\"methods\":[],\"email\":\"jane.doe@example.org\"," +
                                      "\"emailConfirmed\":true,\"phone\":\"+4512345678\",\"phoneConfirmed\":true}]"));
        var row = (await Make(stub).StatusAsync(new[] { 3 }, CancellationToken.None))!.Single();
        Assert.That(row.Email, Is.EqualTo("jane.doe@example.org"));
        Assert.That(row.EmailConfirmed, Is.True);
        Assert.That(row.Phone, Is.EqualTo("+4512345678"));
        Assert.That(row.PhoneConfirmed, Is.True);
    }

    [Test]
    public async Task SendContactCode_PostsContractBody_AndReadsSent()
    {
        var stub = new Stub(_ => Json("{\"sent\":true,\"resendInSeconds\":60}"));
        var reply = await Make(stub).SendContactCodeAsync(7, "sms", "+4512345678", CancellationToken.None);
        Assert.That(reply, Is.EqualTo(new CentralContactReply(true, true, null, 60, null)));
        Assert.That(stub.Requests[0].Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(stub.Requests[0].RequestUri!.AbsolutePath, Is.EqualTo("/central/contact/send-code"));
        var body = System.Text.Json.JsonDocument.Parse(stub.Bodies[0]).RootElement;
        Assert.That(body.EnumerateObject().Select(p => p.Name), Is.EqualTo(new[] { "tenantUserId", "channel", "target" }));
        Assert.That(body.GetProperty("tenantUserId").GetInt32(), Is.EqualTo(7));
        Assert.That(body.GetProperty("channel").GetString(), Is.EqualTo("sms"));
        Assert.That(body.GetProperty("target").GetString(), Is.EqualTo("+4512345678"));
    }

    [Test]
    public async Task SendContactCode_422_CarriesReasonAndResend()
    {
        var stub = new Stub(_ => Json("{\"reason\":\"ContactTooSoon\",\"resendInSeconds\":42}",
            HttpStatusCode.UnprocessableEntity));
        var reply = await Make(stub).SendContactCodeAsync(7, "email", "jane.doe@example.org", CancellationToken.None);
        Assert.That(reply, Is.EqualTo(new CentralContactReply(true, false, "ContactTooSoon", 42, null)));
    }

    [Test]
    public async Task ConfirmContact_PostsCode_200And422()
    {
        var stub = new Stub(_ => Json("{\"confirmed\":true}"));
        Assert.That(await Make(stub).ConfirmContactAsync(7, "sms", "+4512345678", "123456", CancellationToken.None),
            Is.EqualTo(new CentralContactReply(true, true, null, null, null)));
        Assert.That(stub.Requests[0].RequestUri!.AbsolutePath, Is.EqualTo("/central/contact/confirm"));
        Assert.That(stub.Bodies[0], Does.Contain("\"code\":\"123456\""));

        var wrong = new Stub(_ => Json("{\"reason\":\"ContactCodeWrong\",\"triesLeft\":3}",
            HttpStatusCode.UnprocessableEntity));
        Assert.That(await Make(wrong).ConfirmContactAsync(7, "sms", "+4512345678", "000000", CancellationToken.None),
            Is.EqualTo(new CentralContactReply(true, false, "ContactCodeWrong", null, 3)));
    }

    [TestCase(HttpStatusCode.InternalServerError, false)]
    [TestCase(HttpStatusCode.TooManyRequests, false)]
    [TestCase(HttpStatusCode.BadRequest, true)]
    public async Task SendContactCode_OtherFailures_HaveNoReason(HttpStatusCode code, bool answered)
    {
        var stub = new Stub(_ => Json("{\"reason\":\"ContactLimit\"}", code));
        var reply = await Make(stub).SendContactCodeAsync(7, "sms", "+4512345678", CancellationToken.None);
        Assert.That(reply, Is.EqualTo(new CentralContactReply(answered, false, null, null, null)));
    }

    [Test]
    public async Task SendContactCode_TransportFailure_IsUnanswered()
    {
        var reply = await Make(new ThrowingHandler(new HttpRequestException("down")))
            .SendContactCodeAsync(7, "sms", "+4512345678", CancellationToken.None);
        Assert.That(reply.Answered, Is.False);
        Assert.That(reply.Ok, Is.False);
    }

    [TestCase("Central", IdentityMode.Central)]
    [TestCase("central", IdentityMode.Central)]
    [TestCase("SHADOW", IdentityMode.Shadow)]
    [TestCase("", IdentityMode.Local)]
    [TestCase("bogus", IdentityMode.Local)]
    [TestCase("7", IdentityMode.Local)]
    public void ParsedMode_IsCaseInsensitive_UnknownIsLocal(string raw, IdentityMode expected)
        => Assert.That(new IdentityModeOptions { Mode = raw }.ParsedMode, Is.EqualTo(expected));

    private sealed class ThrowingHandler(Exception e) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw e;
    }
}
