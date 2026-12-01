using System.Collections.Generic;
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

    // GET api/identity/central-status
    [HttpGet("central-status")]
    public Task<OperationDataResult<List<CentralStatusItem>>> GetStatus(CancellationToken ct)
        => centralMirrorService.GetStatusAsync(ct);
}
