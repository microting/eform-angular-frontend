using System;
using System.Collections.Generic;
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

    public async Task<CentralVerifyOutcome> VerifyAsync(
        int tenantUserId, string accountId, string password, string securityStamp, CancellationToken ct)
    {
        var body = new CentralVerifyRequest
        {
            TenantUserId = tenantUserId, AccountId = accountId, Password = password, SecurityStamp = securityStamp,
        };
        var response = await SendAsync<CentralVerifyResponse>(HttpMethod.Post, "verify", body, ct);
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

    public async Task<bool> SyncAsync(CentralSyncPayload payload, CancellationToken ct)
        => (await SendAsync<CentralSyncResponse>(HttpMethod.Post, "sync", payload, ct))?.Ok == true;

    public async Task<string?> CreateAccountAsync(CentralCreateAccountPayload payload, CancellationToken ct)
    {
        var accountId = (await SendAsync<CentralCreateAccountResponse>(HttpMethod.Post, "accounts", payload, ct))?.AccountId;
        return string.IsNullOrWhiteSpace(accountId) ? null : accountId;
    }

    public async Task ForgotAsync(string identifier, CancellationToken ct)
        => await SendAsync<object>(HttpMethod.Post, "forgot", new CentralForgotRequest { Identifier = identifier }, ct);

    public async Task<IReadOnlyList<CentralStatusItem>?> StatusAsync(int[] tenantUserIds, CancellationToken ct)
        => await SendAsync<List<CentralStatusItem>>(
            HttpMethod.Get, "status?tenantUserIds=" + string.Join(",", tenantUserIds), null, ct);

    /// <summary>
    /// Returns null on any failure (caller cancellation included): no config, no customer number, connect error, timeout,
    /// non-2xx or unparsable body. Nothing sensitive is logged (path and status only).
    /// </summary>
    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var options = identity.CurrentValue;
        if (string.IsNullOrWhiteSpace(options.ServerUrl) || string.IsNullOrWhiteSpace(options.ClientSecret))
        {
            return default;
        }

        var logPath = path.Split('?')[0];
        try
        {
            var customerNo = await ResolveCustomerNoAsync(options);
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
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Central identity call {Path} returned {Status}", logPath, (int)response.StatusCode);
                return default;
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (Exception e)
        {
            logger.LogWarning("Central identity call {Path} failed: {Error}", logPath, e.GetType().Name);
            return default;
        }
    }

    private async Task<int?> ResolveCustomerNoAsync(IdentityModeOptions options)
    {
        if (TryPositive(options.CustomerNo, out var n) || TryPositive(delegated.CurrentValue.Audience, out n))
        {
            return n;
        }

        var address = await siteAddress.GetSiteAddressAsync();
        if (Uri.TryCreate(address, UriKind.Absolute, out var uri) || Uri.TryCreate("https://" + address, UriKind.Absolute, out uri))
        {
            return TryPositive(uri.Host.Split('.')[0], out n) ? n : null;
        }

        return null;
    }

    private static bool TryPositive(string? s, out int n)
        => int.TryParse(s?.Trim(), out n) && n > 0;
}
