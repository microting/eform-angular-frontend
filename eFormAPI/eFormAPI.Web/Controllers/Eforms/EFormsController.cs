// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Microsoft.Extensions.Logging;
using Sentry;

namespace eFormAPI.Web.Controllers.Eforms;

using System;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Eforms;
using Infrastructure.Models;
using Infrastructure.Models.Templates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using System.Collections.Generic;
using Infrastructure.Models.Import;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

[Route("api/templates")]
[Route("api/eforms")]
[Authorize]
public class EFormsController(ITemplatesService templatesService, ILogger<EFormsController> logger)
    : Controller
{
    [HttpPost]
    [Route("index")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.Read)]
    public async Task<IActionResult> Index([FromBody] TemplateRequestModel templateRequestModel)
    {
        try
        {
            return Ok(await templatesService.Index(templateRequestModel));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return Unauthorized();
        }
    }

    [HttpPost]
    [Route("create")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.Create)]
    public async Task<OperationResult> Create([FromBody] EFormXmlModel eFormXmlModel)
    {
        return await templatesService.Create(eFormXmlModel);
    }

    [HttpPost]
    [Route("import")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.Create)]
    public async Task<OperationResult> Import(EformExcelUploadModel uploadModel)
    {
        return await templatesService.Import(uploadModel.File.OpenReadStream());
    }

    [HttpPost]
    [Route("duplicate")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.Create)]
    public async Task<OperationDataResult<int>> Duplicate([FromBody]TemplateDuplicateRequestModel requestModel)
    {
        return await templatesService.Duplicate(requestModel);
    }

    [HttpGet]
    [Route("get/{id}")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.Read)]
    public async Task<IActionResult> Read(int id)
    {
        try
        {
            return Ok(await templatesService.Get(id));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return Unauthorized();
        }
    }

    [HttpDelete]
    [Route("delete/{id}")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.Delete)]
    public async Task<OperationResult> Delete(int id)
    {
        return await templatesService.Delete(id);
    }

    [HttpGet]
    [Route("get-fields/{id}")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.Read)]
    public async Task<IActionResult> GetDataItems(int id)
    {
        try
        {
            return Ok(await templatesService.GetFields(id));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return Unauthorized();
        }
    }

    [HttpPost]
    [Route("deploy")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.PairingUpdate)]
    public async Task<OperationResult> Deploy([FromBody] DeployModel deployModel)
    {
        return await templatesService.Deploy(deployModel);
    }

    [HttpGet]
    [Route("common-dictionary-templates")]
    public async Task<OperationDataResult<List<CommonDictionaryModel>>> GetCommonDictionaryTemplates(string nameFilter, int idFilter)
    {
        return await templatesService.GetDictionaryTemplates(nameFilter, idFilter);
    }
}