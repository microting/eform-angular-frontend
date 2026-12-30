// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Sentry;

namespace eFormAPI.Web.Services;

using Microting.eForm.Infrastructure.Constants;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abstractions;
using Abstractions.Eforms;
using Infrastructure.Models.Tags;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public class TagsService(
    ILogger<TagsService> logger,
    IEFormCoreService coreHelper,
    ILocalizationService localizationService,
    IUserService userService,
    BaseDbContext dbContext)
    : ITagsService
{
    public async Task<OperationDataResult<List<CommonDictionaryModel>>> Index()
    {
        try
        {
            var core = await coreHelper.GetCore();
            var tags = await core.GetAllTags(false);
            var model = new List<CommonDictionaryModel>(tags.Count);
            tags.ForEach(tag =>
            {
                model.Add(new CommonDictionaryModel()
                {
                    Id = tag.Id,
                    Name = tag.Name
                });
            });
            return new OperationDataResult<List<CommonDictionaryModel>>(true, model);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<List<CommonDictionaryModel>>(false,
                localizationService.GetString("ErrorWhileObtainTags"));
        }
    }

    public async Task<OperationResult> Create(string tagName)
    {
        try
        {
            var result = await coreHelper.GetCore().Result.TagCreate(tagName);
            return result > 0
                ? new OperationResult(true, localizationService.GetStringWithFormat("TagParamCreatedSuccessfully", tagName))
                : new OperationResult(false, localizationService.GetStringWithFormat("ErrorWhileCreatingParamTag", tagName));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetStringWithFormat("ErrorWhileCreatingParamTag", tagName));
        }
    }

    public async Task<OperationResult> Update(UpdateTemplateTagsModel requestModel)
    {
        try
        {
            var result = await coreHelper.GetCore().Result.TemplateSetTags(requestModel.TemplateId, requestModel.TagsIds);
            return result
                ? new OperationResult(true, localizationService.GetString("TemplateTagUpdatedSuccessfully"))
                : new OperationResult(false, localizationService.GetString("ErrorWhileUpdatingTemplateTags"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileUpdatingTemplateTags"));
        }
    }

    public async Task<OperationResult> Delete(int tagId)
    {
        try
        {
            var core = await coreHelper.GetCore();
            var sdkDbContext = core.DbContextHelper.GetDbContext();
            var tagFromDb = await sdkDbContext.Tags
                .Where(x => x.WorkflowState != Constants.WorkflowStates.Removed)
                .Where(x => x.Id == tagId)
                .FirstOrDefaultAsync();

            if (tagFromDb == null)
            {
                return new OperationResult(
                    false,
                    localizationService.GetString("TagNotFound"));
            }

            var taggingFromDb = await sdkDbContext.Taggings
                .Where(x => x.WorkflowState != Constants.WorkflowStates.Removed)
                .Where(x => x.Id == tagId)
                .ToListAsync();

            foreach (var tagging in taggingFromDb)
            {
                await tagging.Delete(sdkDbContext);
            }

            var sitesTags = await sdkDbContext.SiteTags
                .Where(x => x.WorkflowState != Constants.WorkflowStates.Removed)
                .Where(x => x.TagId == tagId)
                .ToListAsync();

            foreach (var siteTag in sitesTags)
            {
                await siteTag.Delete(sdkDbContext);
            }

            await tagFromDb.Delete(sdkDbContext);

            var savedTags = await dbContext.SavedTags.Where(x => x.TagId == tagId).FirstOrDefaultAsync();
            if (savedTags != null)
            {
                dbContext.SavedTags.Remove(savedTags);
                await dbContext.SaveChangesAsync();
            }

            return new OperationResult(true, localizationService.GetString("TagDeletedSuccessfully"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileDeletingTag"));
        }
    }

    public async Task<OperationDataResult<SavedTagsModel>> GetSavedTags()
    {
        try
        {
            var savedTags = await dbContext.SavedTags
                .Where(x => x.EformUserId == userService.UserId)
                .Select(x => new SavedTagModel()
                {
                    TagId = x.TagId,
                    TagName = x.TagName
                }).ToListAsync();
            var result = new SavedTagsModel()
            {
                TagList = savedTags
            };
            return new OperationDataResult<SavedTagsModel>(true, result);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<SavedTagsModel>(false,
                localizationService.GetString("ErrorWhileObtainingSavedTags"));
        }
    }


    public async Task<OperationResult> RemoveTagFromSaved(int tagId)
    {
        try
        {
            var savedTag = await dbContext.SavedTags.FirstOrDefaultAsync(x =>
                x.TagId == tagId && x.EformUserId == userService.UserId);
            if (savedTag == null)
            {
                return new OperationResult(false,
                    localizationService.GetString("SavedTagNotFound"));
            }

            dbContext.Remove(savedTag);
            await dbContext.SaveChangesAsync();
            return new OperationResult(true);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetString("ErrorWhileRemovingSavedTags"));
        }
    }

    public async Task<OperationResult> AddTagToSaved(SavedTagModel requestModel)
    {
        try
        {
            if (requestModel.TagId <= 0)
            {
                return new OperationResult(false,
                    localizationService.GetString("InvalidTagId"));
            }

            if (string.IsNullOrEmpty(requestModel.TagName))
            {
                return new OperationResult(false,
                    localizationService.GetString("InvalidTagName"));
            }

            if (dbContext.SavedTags.Any(x =>
                    x.EformUserId == userService.UserId && x.TagId == requestModel.TagId))
            {
                return new OperationResult(false,
                    localizationService.GetString("TagAlreadySaved"));
            }

            var savedTag = new SavedTag()
            {
                EformUserId = userService.UserId,
                TagId = requestModel.TagId,
                TagName = requestModel.TagName
            };
            dbContext.SavedTags.Add(savedTag);
            await dbContext.SaveChangesAsync();
            return new OperationResult(true);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetString("ErrorWhileSavingTag"));
        }
    }

    public async Task<OperationResult> UpdateTag(CommonTagModel commonTagModel)
    {

        try
        {
            var core = await coreHelper.GetCore();
            var sdkDbContext = core.DbContextHelper.GetDbContext();
            var tagFromDb = await sdkDbContext.Tags
                .Where(x => x.WorkflowState != Constants.WorkflowStates.Removed)
                .Where(x => x.Id == commonTagModel.Id)
                .FirstOrDefaultAsync();

            if (tagFromDb == null)
            {
                return new OperationResult(
                    false,
                    localizationService.GetString("TagNotFound"));
            }

            tagFromDb.Name = commonTagModel.Name;
            await tagFromDb.Update(sdkDbContext);

            var savedTagFromDb = await dbContext.SavedTags
                //.Where(x => x.WorkflowState != Constants.WorkflowStates.Removed)
                .Where(x => x.TagId == commonTagModel.Id)
                .FirstOrDefaultAsync();

            if (savedTagFromDb != null)
            {
                savedTagFromDb.TagName = commonTagModel.Name;
                savedTagFromDb.UpdatedByUserId = userService.UserId;
                await dbContext.SaveChangesAsync();
            }

            return new OperationResult(true, localizationService.GetString("TagUpdatedSuccessfully"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileUpdateTag"));
        }
    }
}