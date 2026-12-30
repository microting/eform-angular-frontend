// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions.Advanced;

public interface IWorkersService
{
    Task<OperationDataResult<List<WorkerDto>>> Index();
    Task<OperationDataResult<WorkerDto>> Read(int id);
    Task<OperationResult> Update(WorkerModel workerModel);
    Task<OperationResult> Create(WorkerCreateModel model);
    Task<OperationResult> Delete(int id);
}