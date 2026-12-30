// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Microsoft.Extensions.Logging;
using Sentry;
using ILogger = Amazon.Runtime.Internal.Util.ILogger;

namespace eFormAPI.Web.Services;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abstractions;
using Abstractions.Eforms;
using Infrastructure.Models.Templates;
using Microting.eForm.Infrastructure;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eForm.Infrastructure.Constants;

public class EFormColumnsService(
    ILocalizationService localizationService,
    IUserService userService,
    IEFormCoreService coreHelper,
    ILogger<EFormColumnsService> logger)
    : ITemplateColumnsService
{
    public async Task<OperationDataResult<List<TemplateColumnModel>>> GetAvailableColumns(int templateId)
    {
        try
        {
            var core = await coreHelper.GetCore();
            await using MicrotingDbContext dbContext = core.DbContextHelper.GetDbContext();
            var language = await userService.GetCurrentUserLanguage();
            var fields = await core.Advanced_TemplateFieldReadAll(templateId, language);
            var templateColumns = new List<TemplateColumnModel>();
            foreach (var field in fields)
            {
                if (field.FieldType != Constants.FieldTypes.Picture
                    && field.FieldType != Constants.FieldTypes.Audio
                    && field.FieldType != Constants.FieldTypes.Movie
                    && field.FieldType != Constants.FieldTypes.Signature
                    && field.FieldType != Constants.FieldTypes.None
                    && field.FieldType != Constants.FieldTypes.SaveButton)
                    templateColumns.Add(new TemplateColumnModel()
                    {
                        Id = field.Id,
                        Label = field.ParentName + " - " + field.Label
                    });
            }

            return new OperationDataResult<List<TemplateColumnModel>>(true, templateColumns);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<List<TemplateColumnModel>>(false,
                localizationService.GetString("ErrorWhileObtainColumns"));
        }
    }


    public async Task<OperationDataResult<DisplayTemplateColumnsModel>> GetCurrentColumns(int templateId)
    {
        try
        {
            var core = await coreHelper.GetCore();

            await using MicrotingDbContext dbContext = core.DbContextHelper.GetDbContext();
            var language = await userService.GetCurrentUserLanguage();
            var template = await core.TemplateItemRead(templateId, language);
            var model = new DisplayTemplateColumnsModel()
            {
                TemplateId = template.Id,
                FieldId1 = template.Field1?.Id,
                FieldId2 = template.Field2?.Id,
                FieldId3 = template.Field3?.Id,
                FieldId4 = template.Field4?.Id,
                FieldId5 = template.Field5?.Id,
                FieldId6 = template.Field6?.Id,
                FieldId7 = template.Field7?.Id,
                FieldId8 = template.Field8?.Id,
                FieldId9 = template.Field9?.Id,
                FieldId10 = template.Field10?.Id
            };

            return new OperationDataResult<DisplayTemplateColumnsModel>(true, model);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<DisplayTemplateColumnsModel>(false,
                localizationService.GetString("ErrorWhileObtainColumns"));
        }
    }

    public async Task<OperationResult> UpdateColumns(UpdateTemplateColumnsModel model)
    {
        try
        {
            var core = await coreHelper.GetCore();
            var language = await userService.GetCurrentUserLanguage();
            var columnsList = new List<int?>
            {
                model.FieldId1,
                model.FieldId2,
                model.FieldId3,
                model.FieldId4,
                model.FieldId5,
                model.FieldId6,
                model.FieldId7,
                model.FieldId8,
                model.FieldId9,
                model.FieldId10
            };
            columnsList = columnsList.OrderBy(x => x == null).ToList();
            var columnsUpdateResult = await core.Advanced_TemplateUpdateFieldIdsForColumns(
                (int) model.TemplateId,
                columnsList[0], columnsList[1], columnsList[2], columnsList[3],
                columnsList[4], columnsList[5], columnsList[6], columnsList[7],
                columnsList[8], columnsList[9]);
            TimeZoneInfo timeZoneInfo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen");

            var allCases = await core.CaseReadAll(model.TemplateId, null, null, timeZoneInfo);
            foreach (var caseObject in allCases)
            {
                await core.CaseUpdateFieldValues(caseObject.Id, language);
            }

            return columnsUpdateResult
                ? new OperationResult(true, localizationService.GetString("ColumnsWereUpdated"))
                : new OperationResult(false, localizationService.GetString("ErrorWhileUpdatingColumns"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileUpdatingColumns"));
        }
    }
}