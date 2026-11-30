using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Hosting.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Security;

/// <summary>
/// SignalR clients negotiate with the Authorization header, but WebSocket and server-sent events
/// connections can only carry the token as <c>?access_token=</c>. The real AddEFormAuth registration
/// must accept that query token on hub paths (both plugin hubs), and only there.
/// </summary>
[TestFixture]
public class HubQueryAccessTokenTests
{
    private const string Issuer = "hub-query-token-test";
    private const string ProtectedApiPath = "/api/hub-query-token-probe";
    // The query key SignalR clients use for the bearer value on WebSocket/SSE requests.
    private const string QueryKey = "access_token";

    private IHost _host;
    private HttpClient _client;
    private string _bearerJwt;

    [SetUp]
    public async Task SetUp()
    {
        // Random per run: a literal signing key would read as a committed secret.
        var signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

        _host = await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddLogging();
                    services.AddHttpContextAccessor();
                    services.AddEFormAuth(
                        new ConfigurationBuilder()
                            .AddInMemoryCollection(new Dictionary<string, string>
                            {
                                ["EformTokenOptions:Issuer"] = Issuer,
                                ["EformTokenOptions:SigningKey"] = signingKey,
                            })
                            .Build(),
                        new List<PluginPermissionModel>());
                    services.AddSignalR();
                })
                .Configure(app =>
                {
                    // Authentication runs before routing, as in Startup. UseAuthorization is only for the
                    // non-hub endpoint below.
                    app.UseAuthentication();
                    app.UseRouting();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapHub<TestHub>("/hub/backend-configuration");
                        endpoints.MapHub<TestHub>("/hub/kanban");
                        endpoints.MapGet(ProtectedApiPath, () => "ok").RequireAuthorization();
                    });
                }))
            .StartAsync();

        _client = _host.GetTestClient();
        _bearerJwt = CreateToken(signingKey);
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _host.StopAsync();
        _host.Dispose();
    }

    [TestCase("/hub/backend-configuration")]
    [TestCase("/hub/kanban")]
    public async Task ServerSentEvents_WithQueryTokenOnly_IsAccepted(string hubPath)
    {
        var connectionToken = await Negotiate(hubPath);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{hubPath}?id={connectionToken}&{QueryKey}={_bearerJwt}");
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase("/hub/backend-configuration")]
    [TestCase("/hub/kanban")]
    public async Task WebSocket_WithQueryTokenOnly_IsAccepted(string hubPath)
    {
        var connectionToken = await Negotiate(hubPath);

        var status = 0;
        // The host owns and disposes the test server.
        var server = _host.GetTestServer();
        var webSocketClient = server.CreateWebSocketClient();
        webSocketClient.ConfigureRequest = request =>
            request.HttpContext.Response.OnStarting(() =>
            {
                status = request.HttpContext.Response.StatusCode;
                return Task.CompletedTask;
            });
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            using var socket = await webSocketClient.ConnectAsync(
                new Uri(server.BaseAddress, $"{hubPath}?id={connectionToken}&{QueryKey}={_bearerJwt}"), cts.Token);
            status = StatusCodes.Status101SwitchingProtocols;
        }
        catch (InvalidOperationException)
        {
            // The test server throws when the server answers without upgrading; status holds the code.
        }

        Assert.That(status, Is.EqualTo(StatusCodes.Status101SwitchingProtocols));
    }

    [Test]
    public async Task LongPolling_WithHeader_StillWorks()
    {
        const string hubPath = "/hub/backend-configuration";
        var connectionToken = await Negotiate(hubPath);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{hubPath}?id={connectionToken}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _bearerJwt);
        using var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task NonHubPath_WithQueryTokenOnly_StaysUnauthenticated()
    {
        using var response = await _client.GetAsync($"{ProtectedApiPath}?{QueryKey}={_bearerJwt}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task NonHubPath_WithHeader_IsAuthenticated()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProtectedApiPath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _bearerJwt);
        using var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    private async Task<string> Negotiate(string hubPath)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{hubPath}/negotiate?negotiateVersion=1");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _bearerJwt);
        using var response = await _client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "negotiate with the header");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("connectionToken").GetString();
    }

    // Same claim shape as AuthService.GenerateToken: sub, jti and the last-update timestamp.
    private static string CreateToken(string signingKey) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            Issuer,
            Issuer,
            [
                new Claim(JwtRegisteredClaimNames.Sub, "7"),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(AuthConsts.ClaimLastUpdateKey, "1"),
            ],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256)));

    // No [Authorize], like the production hubs: SignalR itself rejects a WebSocket/SSE request
    // whose user differs from the negotiate user, which is the 403 seen in production.
    private sealed class TestHub : Hub;
}
