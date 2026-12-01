using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Controllers;

/// <summary>
/// my.microting.com → tenant central-login routes. Called with the portal's service-account
/// bearer, which holds Admin, like api/external-user-links.
/// </summary>
[Authorize(Roles = EformRole.Admin)]
[Route("api/identity")]
public class CentralIdentityController(ICentralMirrorService centralMirrorService) : Controller
{
    // POST api/identity/central-mirror
    [HttpPost("central-mirror")]
    public Task<OperationResult> ApplyMirror([FromBody] CentralMirrorPayload model)
        => centralMirrorService.ApplyMirrorAsync(model);

    // Query: tenantUserIds, comma separated. The users list asks for its visible page.
    // Without the parameter, every linked user is returned.
    [HttpGet("central-status")]
    public Task<OperationDataResult<List<CentralStatusItem>>> GetStatus([FromQuery] string? tenantUserIds,
        CancellationToken ct)
        => centralMirrorService.GetStatusAsync(ParseIds(tenantUserIds), ct);

    /// <summary>Comma-separated positive ids; anything else in the list is ignored. Null when absent.</summary>
    private static int[]? ParseIds(string? tenantUserIds)
        => tenantUserIds == null
            ? null
            : tenantUserIds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(id => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
                .Where(n => n > 0)
                .Distinct()
                .ToArray();
}
