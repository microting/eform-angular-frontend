// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers.Eforms;

using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Eforms;
using eFormAPI.Web.Abstractions.Security;
using Infrastructure.Models.Templates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.EformAngularFrontendBase.Infrastructure.Const;

[Route("api/template-columns")]
[Route("api/eform-columns")]
[Authorize]
public class EFormColumnsController(
    ITemplateColumnsService templateColumnsService,
    IEformPermissionsService permissionsService)
    : Controller
{
    [HttpGet]
    [Route("{templateId}")]
    public async Task<OperationDataResult<List<TemplateColumnModel>>> GetAvailableColumns(int templateId)
    {
        return await templateColumnsService.GetAvailableColumns(templateId);
    }

    [HttpGet]
    [Route("current/{templateId}")]
    public async Task<OperationDataResult<DisplayTemplateColumnsModel>> GetCurrentColumns(int templateId)
    {
        return await templateColumnsService.GetCurrentColumns(templateId);
    }

    [HttpPost]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.UpdateColumns)]
    public async Task<IActionResult> UpdateColumns([FromBody] UpdateTemplateColumnsModel model)
    {
        if (model.TemplateId != null
            && !await permissionsService.CheckEform((int) model.TemplateId,
                AuthConsts.EformClaims.EformsClaims.UpdateColumns))
        {
            return Forbid();
        }

        return Ok(await templateColumnsService.UpdateColumns(model));
    }
}