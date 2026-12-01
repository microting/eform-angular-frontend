using System;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.Auth;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using eFormAPI.Web.Services.CentralLogin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Controllers;

/// <summary>
/// Public endpoint that turns a central assertion from my.microting.com into this tenant's
/// session (central-login spec §8.7). Mirrors <see cref="DelegatedSignInController"/>: all
/// logic lives in the validator and the sign-in service, and every refusal is identical.
/// Open only while Identity:Mode is Shadow (pilots try the button) or Central.
/// </summary>
[Authorize]
[Route("api/auth/central")]
public class CentralSignInController(
    IOptionsMonitor<IdentityModeOptions> identityOptions,
    IDelegatedAssertionValidator validator,
    ICentralSignInService signInService,
    ILogger<CentralSignInController> logger)
    : Controller
{
    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> SignInCentral([FromBody] DelegatedSignInModel model, CancellationToken ct)
    {
        if (identityOptions.CurrentValue.ParsedMode is not (IdentityMode.Shadow or IdentityMode.Central)
            || !ModelState.IsValid
            || string.IsNullOrWhiteSpace(model?.Assertion))
        {
            return Refused();
        }

        var validated = await validator.ValidateAsync(model.Assertion, AssertionKind.Central, ct);
        if (!validated.Success || validated.Model == null)
        {
            return Refused();
        }

        OperationDataResult<EformAuthorizeResult> result;
        try
        {
            result = await signInService.SignInAsync(validated.Model, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // A store or token failure on an anonymous route is a refusal, never a 500.
            // Type name only: the message could carry user data.
            logger.LogError("Central sign-in refused: the sign-in service threw {Error}.", e.GetType().Name);
            return Refused();
        }

        if (!result.Success || result.Model == null)
        {
            return Refused();
        }

        return Ok(result);
    }

    private IActionResult Refused() => Unauthorized(new OperationResult(false, CentralSignInService.RefusedMessage));
}
