using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;

namespace eFormAPI.Web.Abstractions;

/// <summary>
/// Client for the portal's central-identity endpoints. Never throws for network or
/// configuration problems, and caller cancellation also maps to the same values: every failure maps to Unreachable / false / null.
/// </summary>
public interface ICentralIdentityClient
{
    Task<CentralVerifyOutcome> VerifyAsync(int tenantUserId, string accountId, string password, string securityStamp, CancellationToken ct);

    Task<bool> SyncAsync(CentralSyncPayload payload, CancellationToken ct);

    /// <summary>POST /accounts. The account id, or null on any failure (409 duplicate_email and 422 included).</summary>
    Task<string?> CreateAccountAsync(CentralCreateAccountPayload payload, CancellationToken ct);

    Task ForgotAsync(string identifier, CancellationToken ct);

    Task<IReadOnlyList<CentralStatusItem>?> StatusAsync(int[] tenantUserIds, CancellationToken ct);
}
