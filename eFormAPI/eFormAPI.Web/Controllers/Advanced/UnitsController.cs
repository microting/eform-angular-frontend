// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers.Advanced;

using Microting.EformAngularFrontendBase.Infrastructure.Const;
using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Advanced;
using Infrastructure.Models.Units;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

[Authorize]
public class UnitsController(IUnitsService unitsService) : Controller
{
    [HttpGet]
    [Authorize(Policy = AuthConsts.EformPolicies.Units.Read)]
    public Task<OperationDataResult<List<UnitModel>>> Index()
    {
        return unitsService.Index();
    }

    [HttpPost]
    [Route("api/units/create")]
    [Authorize(Policy = AuthConsts.EformPolicies.Units.Update)]
    public Task<OperationResult> Create([FromBody] UnitModel model)
    {
        return unitsService.Create(model);
    }

    [HttpPut]
    [Route("api/units/update")]
    [Authorize(Policy = AuthConsts.EformPolicies.Units.Update)]
    public Task<OperationResult> Update([FromBody] UnitModel model)
    {
        return unitsService.Update(model);
    }

    [HttpGet]
    [Authorize(Policy = AuthConsts.EformPolicies.Units.Update)]
    public Task<OperationDataResult<UnitDto>> RequestOtp(int id)
    {
        return unitsService.RequestOtp(id);
    }
}