using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;

namespace eFormAPI.Web.Abstractions;

/// <summary>
/// Client for the portal's central-identity endpoints. Never throws for network or
/// configuration problems, and caller cancellation also maps to the same values: every failure maps to Unreachable / null / an unanswered result.
/// </summary>
public interface ICentralIdentityClient
{
    Task<CentralVerifyOutcome> VerifyAsync(int tenantUserId, string accountId, string password, string securityStamp, CancellationToken ct);

    /// <summary>POST /sync. Unreachable only when my.microting.com did not answer; a refusal is NotAccepted.</summary>
    Task<CentralSyncOutcome> SyncAsync(CentralSyncPayload payload, CancellationToken ct);

    /// <summary>
    /// POST /accounts. The account id is null on any failure (409 duplicate_email and 422 included);
    /// <c>Answered</c> tells a refusal from silence.
    /// </summary>
    Task<CentralCreateAccountResult> CreateAccountAsync(CentralCreateAccountPayload payload, CancellationToken ct);

    Task ForgotAsync(string identifier, CancellationToken ct);

    /// <summary>GET /status, at most <c>CentralIdentityClient.StatusChunkSize</c> ids per request, merged; null when any request fails.</summary>
    Task<IReadOnlyList<CentralStatusItem>?> StatusAsync(int[] tenantUserIds, CancellationToken ct);

    /// <summary>GET /providers: the login providers switched on at my.microting.com; null when any request fails.</summary>
    Task<List<string>?> ProvidersAsync(CancellationToken ct);

    /// <summary>POST /contact/send-code. A 422 carries the portal's reason (and resendInSeconds when given).</summary>
    Task<CentralContactReply> SendContactCodeAsync(int tenantUserId, string channel, string target,
        CancellationToken ct);

    /// <summary>POST /contact/confirm. A 422 carries the portal's reason (and triesLeft when given).</summary>
    Task<CentralContactReply> ConfirmContactAsync(int tenantUserId, string channel, string target, string code,
        CancellationToken ct);
}
