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
}
