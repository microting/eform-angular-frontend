using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace eFormAPI.Web.Services.CentralLogin;

public sealed class CentralIdentityClient(
    HttpClient http,
    IOptionsMonitor<IdentityModeOptions> identity,
    IOptionsMonitor<DelegatedAccessOptions> delegated,
    ISiteAddressProvider siteAddress,
    ILogger<CentralIdentityClient> logger) : ICentralIdentityClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Most ids one GET /status carries; longer lists are sent in chunks and merged.</summary>
    public static readonly int StatusChunkSize = 200;

    public async Task<CentralVerifyOutcome> VerifyAsync(
        int tenantUserId, string accountId, string password, string securityStamp, CancellationToken ct)
    {
        var body = new CentralVerifyRequest
        {
            TenantUserId = tenantUserId, AccountId = accountId, Password = password, SecurityStamp = securityStamp,
        };
        var response = (await SendAsync<CentralVerifyResponse>(HttpMethod.Post, "verify", body, ct)).Body;
        return response?.Result switch
        {
            "ok" => CentralVerifyOutcome.Ok,
            "invalid" => CentralVerifyOutcome.Invalid,
            "locked" => CentralVerifyOutcome.Locked,
            "disabled" => CentralVerifyOutcome.Disabled,
            "stale" => CentralVerifyOutcome.Stale,
            "not_linked" => CentralVerifyOutcome.NotLinked,
            _ => CentralVerifyOutcome.Unreachable,
        };
    }

    public async Task<CentralSyncOutcome> SyncAsync(CentralSyncPayload payload, CancellationToken ct)
    {
        var reply = await SendAsync<CentralSyncResponse>(HttpMethod.Post, "sync", payload, ct);
        if (reply.Body?.Ok == true)
        {
            return CentralSyncOutcome.Accepted;
        }

        return reply.Answered ? CentralSyncOutcome.NotAccepted : CentralSyncOutcome.Unreachable;
    }

    public async Task<CentralCreateAccountResult> CreateAccountAsync(CentralCreateAccountPayload payload,
        CancellationToken ct)
    {
        var reply = await SendAsync<CentralCreateAccountResponse>(HttpMethod.Post, "accounts", payload, ct);
        var accountId = reply.Body?.AccountId;
        return new CentralCreateAccountResult(string.IsNullOrWhiteSpace(accountId) ? null : accountId, reply.Answered);
    }

    public async Task ForgotAsync(string identifier, CancellationToken ct)
        => await SendAsync<object>(HttpMethod.Post, "forgot", new CentralForgotRequest { Identifier = identifier }, ct);

    public async Task<IReadOnlyList<CentralStatusItem>?> StatusAsync(int[] tenantUserIds, CancellationToken ct)
    {
        var merged = new List<CentralStatusItem>();
        foreach (var chunk in tenantUserIds.Chunk(StatusChunkSize))
        {
            var part = (await SendAsync<List<CentralStatusItem>>(
                HttpMethod.Get, "status?tenantUserIds=" + string.Join(",", chunk), null, ct)).Body;
            if (part == null)
            {
                return null;
            }

            merged.AddRange(part);
        }

        return merged;
    }

    public async Task<List<string>?> ProvidersAsync(CancellationToken ct)
        => (await SendAsync<CentralProvidersReply>(HttpMethod.Get, "providers", null, ct)).Body?.Providers;

    public Task<CentralContactReply> SendContactCodeAsync(int tenantUserId, string channel, string target,
        CancellationToken ct)
        => ContactAsync("contact/send-code",
            new CentralContactSendRequest { TenantUserId = tenantUserId, Channel = channel, Target = target }, ct);

    public Task<CentralContactReply> ConfirmContactAsync(int tenantUserId, string channel, string target,
        string code, CancellationToken ct)
        => ContactAsync("contact/confirm",
            new CentralContactConfirmRequest
            {
                TenantUserId = tenantUserId, Channel = channel, Target = target, Code = code,
            }, ct);

    private async Task<CentralContactReply> ContactAsync(string path, object body, CancellationToken ct)
    {
        var reply = await SendAsync<CentralContactResponse>(HttpMethod.Post, path, body, ct, readRefusal: true);
        var answer = reply.Body;
        return new CentralContactReply(reply.Answered, answer is { Sent: true } or { Confirmed: true },
            answer?.Reason, answer?.ResendInSeconds, answer?.TriesLeft);
    }

    /// <summary>
    /// <paramref name="Body"/>: the parsed 2xx body, default on any failure.
    /// <paramref name="Answered"/>: my.microting.com sent a response below 500, other than 408 and 429 (a refusal included).
    /// </summary>
    private readonly record struct Reply<T>(T? Body, bool Answered);

    /// <summary>
    /// A status that is the portal's answer. 408 and 429 are its (or a proxy's) "not now", not a verdict:
    /// unanswered, like a 5xx.
    /// </summary>
    private static bool IsVerdict(HttpStatusCode status)
        => (int)status < 500 && status is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);

    /// <summary>
    /// Never throws: any failure (caller cancellation included) is a default body. No config, no customer number,
    /// connect error, timeout, 408, 429 and 5xx are also unanswered. Nothing sensitive is logged (path and status only).
    /// <paramref name="readRefusal"/>: a 422's body is parsed too (the contact calls put their reason there).
    /// </summary>
    private async Task<Reply<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct,
        bool readRefusal = false)
    {
        var options = identity.CurrentValue;
        if (string.IsNullOrWhiteSpace(options.ServerUrl) || string.IsNullOrWhiteSpace(options.ClientSecret))
        {
            return default;
        }

        var logPath = path.Split('?')[0];
        var answered = false;
        try
        {
            var customerNo = await TenantCustomerNumber.ResolveAsync(options, delegated.CurrentValue, siteAddress);
            if (customerNo == null)
            {
                return default;
            }

            using var request = new HttpRequestMessage(method, options.ServerUrl.TrimEnd('/') + "/" + path);
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{customerNo}:{options.ClientSecret}")));
            if (body != null)
            {
                request.Content = JsonContent.Create(body, body.GetType(), options: Json);
            }

            using var response = await http.SendAsync(request, ct);
            answered = IsVerdict(response.StatusCode);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Central identity call {Path} returned {Status}", logPath, (int)response.StatusCode);
                return readRefusal && response.StatusCode == HttpStatusCode.UnprocessableEntity
                    ? new Reply<T>(await response.Content.ReadFromJsonAsync<T>(Json, ct), true)
                    : new Reply<T>(default, answered);
            }

            return new Reply<T>(await response.Content.ReadFromJsonAsync<T>(Json, ct), true);
        }
        catch (Exception e)
        {
            // A cancelled caller (host shutdown, aborted request) is not an unreachable portal.
            logger.Log(ct.IsCancellationRequested ? LogLevel.Debug : LogLevel.Warning,
                "Central identity call {Path} failed: {Error}", logPath, e.GetType().Name);
            return new Reply<T>(default, answered);
        }
    }
}
