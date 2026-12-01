using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions;

/// <summary>The tenant side of my.microting.com → tenant traffic (api/identity/*).</summary>
public interface ICentralMirrorService
{
    /// <summary>
    /// Applies a change made on my.microting.com to the linked tenant user. Refused, uniformly,
    /// for user Id 1, a delegated principal, and any user whose central link key is not the
    /// payload's account id.
    /// </summary>
    Task<OperationResult> ApplyMirrorAsync(CentralMirrorPayload payload);

    /// <summary>
    /// my.microting.com's /status for the users with a central link among
    /// <paramref name="tenantUserIds"/>, or for every linked user when it is null.
    /// </summary>
    Task<OperationDataResult<List<CentralStatusItem>>> GetStatusAsync(int[]? tenantUserIds, CancellationToken ct);
}
