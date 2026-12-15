using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Controllers;

/// <summary>
/// Phone and e-mail confirmation through my.microting.com.
/// api/account/contact/*: the signed-in user's own phone and e-mail; nothing in the request names a user.
/// api/identity/contact/*: an admin confirms a worker's, named by the e-mail of the worker's login user.
/// </summary>
[Authorize]
public class ContactVerificationController(
    IContactVerificationService contactService,
    IUserService userService) : Controller
{
    [HttpGet("api/account/contact/status")]
    public Task<OperationDataResult<ContactSelfStatusModel>> GetOwnStatus(CancellationToken ct)
        => contactService.GetStatusAsync(userService.UserId, ct);

    [HttpPost("api/account/contact/send-code")]
    public Task<OperationDataResult<ContactSendResultModel>> SendOwnCode([FromBody] ContactSendModel model,
        CancellationToken ct)
        => contactService.SendCodeAsync(userService.UserId, model, ct);

    [HttpPost("api/account/contact/confirm")]
    public Task<OperationDataResult<ContactConfirmResultModel>> ConfirmOwn([FromBody] ContactConfirmModel model,
        CancellationToken ct)
        => contactService.ConfirmAsync(userService.UserId, model, ct);

    // Query: emails, comma separated.
    [Authorize(Roles = EformRole.Admin)]
    [HttpGet("api/identity/contact/status")]
    public Task<OperationDataResult<List<ContactUserStatusModel>>> GetStatus([FromQuery] string? emails,
        CancellationToken ct)
        => contactService.GetStatusByEmailsAsync(
            (emails ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), ct);

    [Authorize(Roles = EformRole.Admin)]
    [HttpPost("api/identity/contact/send-code")]
    public Task<OperationDataResult<ContactSendResultModel>> SendCode([FromBody] ContactAdminSendModel model,
        CancellationToken ct)
        => contactService.SendCodeByEmailAsync(model, ct);

    [Authorize(Roles = EformRole.Admin)]
    [HttpPost("api/identity/contact/confirm")]
    public Task<OperationDataResult<ContactConfirmResultModel>> Confirm([FromBody] ContactAdminConfirmModel model,
        CancellationToken ct)
        => contactService.ConfirmByEmailAsync(model, ct);
}
