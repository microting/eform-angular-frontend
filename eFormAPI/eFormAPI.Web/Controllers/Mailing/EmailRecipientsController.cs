// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Controllers.Mailing;

using System.Threading.Tasks;
using Infrastructure.Models.Mailing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;
using Services.Mailing.EmailRecipients;

[Authorize]
public class EmailRecipientsController : Controller
{
    private readonly IEmailRecipientsService _emailRecipientsService;

    public EmailRecipientsController(IEmailRecipientsService emailRecipientsService)
    {
        _emailRecipientsService = emailRecipientsService;
    }

    [HttpPost]
    [Route("api/email-recipients/index")]
    public async Task<OperationDataResult<Paged<EmailRecipientModel>>> GetEmailRecipients([FromBody]EmailRecipientsRequestModel requestModel)
    {
        return await _emailRecipientsService.GetEmailRecipients(requestModel);
    }

    [HttpPost]
    [Route("api/email-recipients")]
    public async Task<OperationResult> CreateEmailRecipients([FromBody] EmailRecipientsCreateModel model)
    {
        return await _emailRecipientsService.CreateEmailRecipient(model);
    }

    [HttpPut]
    [Route("api/email-recipients")]
    public async Task<OperationResult> UpdateEmailTag([FromBody] EmailRecipientUpdateModel model)
    {
        return await _emailRecipientsService.UpdateEmailRecipient(model);
    }

    [HttpDelete]
    [Route("api/email-recipients/{id}")]
    public async Task<OperationResult> DeleteEmailRecipient(int id)
    {
        return await _emailRecipientsService.DeleteEmailRecipient(id);
    }

    [HttpGet]
    [Route("api/email-recipients/common")]
    public async Task<OperationDataResult<EmailRecipientTagCommonModel[]>> GetEmailRecipientsAndTags()
    {
        return await _emailRecipientsService.GetEmailRecipientsAndTags();
    }

    [HttpGet]
    [Route("api/email-recipients/simple")]
    public async Task<OperationDataResult<CommonDictionaryModel[]>> GetSimpleEmailRecipients()
    {
        return await _emailRecipientsService.GetSimpleEmailRecipients();
    }
}