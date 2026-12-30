// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Sentry;

namespace eFormAPI.Web.Services.Mailing.EmailTags;

using System;
using System.Linq;
using System.Threading.Tasks;
using Abstractions;
using Infrastructure.Models.Mailing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Mailing;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public class EmailTagsService(
    ILogger<EmailTagsService> logger,
    BaseDbContext dbContext,
    ILocalizationService localizationService,
    IUserService userService)
    : IEmailTagsService
{
    public async Task<OperationDataResult<CommonDictionaryModel[]>> GetEmailTags()
    {
        try
        {
            var emailTags = await dbContext.EmailTags
                .AsNoTracking()
                .Select(x => new CommonDictionaryModel
                {
                    Id = x.Id,
                    Name = x.Name
                }).ToListAsync();

            return new OperationDataResult<CommonDictionaryModel[]>(
                true,
                emailTags.ToArray());
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<CommonDictionaryModel[]>(
                false,
                localizationService.GetString("ErrorWhileObtainingEmailTag"));
        }
    }
    public async Task<OperationResult> UpdateEmailTag(EmailRecipientTagModel requestModel)
    {
        try
        {
            var emailTag = await dbContext.EmailTags
                .FirstOrDefaultAsync(x => x.Id == requestModel.Id);

            if (emailTag == null)
            {
                return new OperationResult(false,
                    localizationService.GetString("EmailTagNotFound"));
            }

            emailTag.Name = requestModel.Name;
            emailTag.UpdatedAt = DateTime.UtcNow;
            emailTag.UpdatedByUserId = userService.UserId;

            dbContext.EmailTags.Update(emailTag);
            await dbContext.SaveChangesAsync();

            return new OperationResult(true,
                localizationService.GetString("EmailTagUpdatedSuccessfully"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetString("ErrorWhileUpdatingEmailTag"));
        }
    }
    public async Task<OperationResult> DeleteEmailTag(int id)
    {
        try
        {
            var emailTag = await dbContext.EmailTags
                .FirstOrDefaultAsync(x => x.Id == id);

            if (emailTag == null)
            {
                return new OperationResult(false,
                    localizationService.GetString("EmailTagNotFound"));
            }

            dbContext.EmailTags.Remove(emailTag);
            await dbContext.SaveChangesAsync();

            return new OperationResult(true,
                localizationService.GetString("EmailTagRemovedSuccessfully"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetString("ErrorWhileRemovingEmailTag"));
        }
    }
    public async Task<OperationResult> CreateEmailTag(EmailRecipientTagModel requestModel)
    {
        try
        {
            var emailTag = new EmailTag
            {
                Name = requestModel.Name,
                CreatedAt = DateTime.UtcNow,
                CreatedByUserId = userService.UserId,
                UpdatedByUserId = userService.UserId,
                UpdatedAt = DateTime.UtcNow,
                Version = 1
            };

            await dbContext.EmailTags.AddAsync(emailTag);
            await dbContext.SaveChangesAsync();

            return new OperationResult(true,
                localizationService.GetString("EmailTagCreatedSuccessfully"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetString("ErrorWhileCreatingEmailTag"));
        }
    }
}