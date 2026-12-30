// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers.Eforms;

using Microting.EformAngularFrontendBase.Infrastructure.Const;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Eforms;
using eFormAPI.Web.Abstractions.Security;
using Infrastructure.Models.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[Authorize]
public class EformReportsController(
    IEformReportsService eformReportsService,
    IEformPermissionsService permissionsService)
    : Controller
{
    [HttpGet]
    [Route("api/templates/{templateId}/report")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.ReadJasperReport)]
    public async Task<IActionResult> GetEformReport(int templateId)
    {
        if (!await permissionsService.CheckEform(templateId,
                AuthConsts.EformClaims.EformsClaims.ReadJasperReport))
        {
            return Forbid();
        }

        return Ok(await eformReportsService.GetEformReport(templateId));
    }

    [HttpPut]
    [Route("api/templates/report")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.UpdateJasperReport)]
    public async Task<IActionResult> UpdateEformReport([FromBody] EformReportFullModel eformReportModel)
    {
        if (!await permissionsService.CheckEform(eformReportModel.EformReport.TemplateId,
                AuthConsts.EformClaims.EformsClaims.UpdateJasperReport))
        {
            return Forbid();
        }

        return Ok(await eformReportsService.UpdateEformReport(eformReportModel));
    }
}