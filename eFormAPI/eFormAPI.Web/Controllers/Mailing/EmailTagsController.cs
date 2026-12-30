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
using Services.Mailing.EmailTags;

[Authorize]
public class EmailTagsController : Controller
{
    private readonly IEmailTagsService _emailTagsService;

    public EmailTagsController(IEmailTagsService emailTagsService)
    {
        _emailTagsService = emailTagsService;
    }

    [HttpGet]
    [Route("api/email-recipients/tags")]
    public async Task<OperationDataResult<CommonDictionaryModel[]>> GetEmailTags()
    {
        return await _emailTagsService.GetEmailTags();
    }

    [HttpPost]
    [Route("api/email-recipients/tags")]
    public async Task<OperationResult> CreateEmailTag([FromBody] EmailRecipientTagModel model)
    {
        return await _emailTagsService.CreateEmailTag(model);
    }

    [HttpPut]
    [Route("api/email-recipients/tags")]
    public async Task<OperationResult> UpdateEmailTag([FromBody] EmailRecipientTagModel model)
    {
        return await _emailTagsService.UpdateEmailTag(model);
    }

    [HttpDelete]
    [Route("api/email-recipients/tags/{id}")]
    public async Task<OperationResult> DeleteEmailTag(int id)
    {
        return await _emailTagsService.DeleteEmailTag(id);
    }
}