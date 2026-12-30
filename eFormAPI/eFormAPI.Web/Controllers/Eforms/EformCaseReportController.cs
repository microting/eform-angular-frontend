// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers.Eforms;

using System.Text;
using Infrastructure.Models.ReportEformCase;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using eFormAPI.Web.Abstractions.Eforms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Infrastructure.Models;

[Authorize]
public class EformCaseReportController(IEformCaseReportService eformCaseReportService) : Controller
{
    /// <summary>
    /// Get report case by eForm model
    /// </summary>
    /// <param name="eFormCaseReportRequesteFormId">request model</param>
    /// <returns>Report case by eForm model</returns>
    [HttpPost]
    [Route("api/templates/docx-report")]
    public async Task<OperationDataResult<EFormCasesReportModel>> GetReport([Required][FromBody] EFormCaseReportRequest eFormCaseReportRequesteFormId)
    {
        return await eformCaseReportService.GetReportEformCases(eFormCaseReportRequesteFormId);
    }

    /// <summary>
    /// Get report case file by eForm
    /// </summary>
    /// <param name="eFormCaseReportRequestEFormId">request model</param>
    /// <returns>Report file which cases by eForm</returns>
    [HttpGet]
    [Route("api/templates/docx-report/word")]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    public async Task GetReportWord([Required] EFormCaseReportRequest eFormCaseReportRequestEFormId)
    {
        var result = await eformCaseReportService.GenerateReportFile(eFormCaseReportRequestEFormId);
        const int bufferSize = 4086;
        var buffer = new byte[bufferSize];
        Response.OnStarting(async () =>
        {
            if (!result.Success)
            {
                Response.ContentLength = result.Message.Length;
                Response.ContentType = "text/plain";
                Response.StatusCode = 400;
                var bytes = Encoding.UTF8.GetBytes(result.Message);
                await Response.Body.WriteAsync(bytes, 0, result.Message.Length);
                await Response.Body.FlushAsync();
            }
            else
            {
                await using var wordStream = result.Model;
                int bytesRead;
                Response.ContentLength = wordStream.Length;
                Response.ContentType =
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
                while ((bytesRead = wordStream.Read(buffer, 0, buffer.Length)) > 0 &&
                       !HttpContext.RequestAborted.IsCancellationRequested)
                {
                    await Response.Body.WriteAsync(buffer, 0, bytesRead);
                    await Response.Body.FlushAsync();
                }
            }
        });
    }

    /// <summary>
    /// Update headers for report by Eform
    /// </summary>
    /// <param name="eformDocxReportHeadersModel">model with headers and templateId</param>
    /// <returns>Operation result</returns>
    [HttpPost]
    [Route("/api/templates/docx-report/headers")]
    public async Task<OperationResult> UpdateHeadersReport(
        [FromBody] EformDocxReportHeadersModel eformDocxReportHeadersModel)
    {
        return await eformCaseReportService.UpdateReportHeaders(eformDocxReportHeadersModel);
    }

    /// <summary>
    /// Get report headers by eForm Id
    /// </summary>
    /// <param name="templateId">template id</param>
    /// <returns>model with headers and templateId</returns>
    [HttpGet]
    [Route("/api/templates/docx-report/headers/{templateId}")]
    public async Task<OperationDataResult<EformDocxReportHeadersModel>> GetHeaderByEformId(int templateId)
    {
        return await eformCaseReportService.GetReportHeadersByTemplateId(templateId);
    }
}