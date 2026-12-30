// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers.Advanced;

using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Advanced;
using Infrastructure.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.EformAngularFrontendBase.Infrastructure.Const;

[Authorize]
public class WorkersController(IWorkersService workersService) : Controller
{
    [HttpGet]
    [Authorize(Policy = AuthConsts.EformPolicies.Workers.Read)]
    public async Task<OperationDataResult<List<WorkerDto>>> Index()
    {
        return await workersService.Index();
    }

    [HttpPost]
    [Route("api/workers/create")]
    [Authorize(Policy = AuthConsts.EformPolicies.Workers.Create)]
    public async Task<OperationResult> Сreate([FromBody] WorkerCreateModel model)
    {
        return await workersService.Create(model);
    }
        
    [HttpGet]
    [Authorize(Policy = AuthConsts.EformPolicies.Workers.Update)]
    public async Task<OperationDataResult<WorkerDto>> Read(int id)
    {
        return await workersService.Read(id);
    }

    [HttpPost]
    [Authorize(Policy = AuthConsts.EformPolicies.Workers.Update)]
    public async Task<OperationResult> Update([FromBody] WorkerModel workerModel)
    {
        return await workersService.Update(workerModel);
    }

    [HttpGet]
    [Authorize(Policy = AuthConsts.EformPolicies.Workers.Delete)]
    public async Task<OperationResult> Delete(int id)
    {
        return await workersService.Delete(id);
    }
}