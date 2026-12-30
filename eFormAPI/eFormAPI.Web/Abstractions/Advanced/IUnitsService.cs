// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.Units;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions.Advanced;

public interface IUnitsService
{
    Task<OperationDataResult<List<UnitModel>>> Index();
    Task<OperationResult> Create(UnitModel model);
    Task<OperationResult> Update(UnitModel model);
    Task<OperationDataResult<UnitDto>> RequestOtp(int id);
}