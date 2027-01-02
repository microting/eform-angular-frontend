// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.


using Microsoft.Extensions.Logging;
using Sentry;

namespace eFormAPI.Web.Services;

using Microting.EformAngularFrontendBase.Infrastructure.Const;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abstractions;
using Abstractions.Advanced;
using Infrastructure.Helpers;
using Infrastructure.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

public class WorkersService(
    IEFormCoreService coreHelper,
    ILocalizationService localizationService,
    ILogger<WorkersService> logger)
    : IWorkersService
{
    [Authorize(Policy = AuthConsts.EformPolicies.Workers.Read)]
    public async Task<OperationDataResult<List<WorkerDto>>> Index()
    {
        var core = await coreHelper.GetCore();
        var workersDto = await core.Advanced_WorkerReadAll("not_removed", null, null);
        await using var sdkDbContext = core.DbContextHelper.GetDbContext();
        var hiddenWorkerUids = await sdkDbContext.Workers.AsNoTracking()
            .WhereNotListed(ResignedWorkerRetention.ListedFrom())
            .Select(w => w.MicrotingUid)
            .ToListAsync();

        return new OperationDataResult<List<WorkerDto>>(true, ListedOnly(workersDto, hiddenWorkerUids.ToHashSet()));
    }

    /// <summary><paramref name="workers"/> without those no longer listed (<see cref="ResignedWorkerRetention"/>).</summary>
    public static List<WorkerDto> ListedOnly(IEnumerable<WorkerDto> workers, IReadOnlySet<int> hiddenWorkerUids) =>
        workers.Where(w => !hiddenWorkerUids.Contains(w.WorkerUId)).ToList();

    public async Task<OperationDataResult<WorkerDto>> Read(int id)
    {
        var core = await coreHelper.GetCore();
        var workerDto = await core.Advanced_WorkerRead(id);

        return new OperationDataResult<WorkerDto>(true, workerDto);
    }

    public async Task<OperationResult> Update(WorkerModel workerModel)
    {
        try
        {
            var core = await coreHelper.GetCore();
            var workerDto = await core.Advanced_WorkerRead(workerModel.Id);
            var isUpdated = await core.Advanced_WorkerUpdate(workerModel.Id, workerModel.UserFirstName,
                workerModel.UserLastName, workerDto.Email);

            return isUpdated
                ? new OperationResult(true,
                    localizationService.GetStringWithFormat("WorkerParamWasUpdated", workerModel.Id))
                : new OperationResult(false,
                    localizationService.GetStringWithFormat("WorkerParamCantBeUpdated", workerModel.Id));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetStringWithFormat("WorkerParamCantBeUpdated", workerModel.Id));
        }
    }

    public async Task<OperationResult> Create(WorkerCreateModel model)
    {
        try
        {
            var core = await coreHelper.GetCore();
            var workerDto = await core.Advanced_WorkerCreate(model.FirstName, model.LastName,
                model.SiteId + "." + model.CustomerNo + "@invalid.invalid");
            var createdWorker =
                core.Advanced_SiteWorkerCreate(new SiteNameDto
                {
                    SiteUId = model.SiteId,
                    SiteName = ""
                }, workerDto);

            return new OperationResult(true, localizationService.GetString("WorkerWasSuccessfullyCreated"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileCreatingWorker"));
        }
    }

    [HttpGet]
    public async Task<OperationResult> Delete(int id)
    {
        try
        {
            var core = await coreHelper.GetCore();
            var workerDto = await core.Advanced_WorkerRead(id);

            if (workerDto.Equals(null))
            {
                return new OperationResult(false,
                    localizationService.GetStringWithFormat("SiteWithIdCouldNotBeDeleted", id));
            }

            return await core.Advanced_WorkerDelete(id)
                ? new OperationResult(true,
                    localizationService.GetStringWithFormat(
                        "WorkerParamDeletedSuccessfully",
                        workerDto.FirstName,
                        workerDto.LastName))
                : new OperationResult(false,
                    localizationService.GetStringWithFormat("WorkerParamCantBeDeleted", workerDto.FirstName,
                        workerDto.LastName));
        }

        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetStringWithFormat("SiteWithIdCouldNotBeDeleted", id));
        }
    }
}