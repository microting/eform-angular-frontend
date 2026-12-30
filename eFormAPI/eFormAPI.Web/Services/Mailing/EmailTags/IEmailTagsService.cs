// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Services.Mailing.EmailTags;

using System.Threading.Tasks;
using Infrastructure.Models.Mailing;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public interface IEmailTagsService
{
    Task<OperationDataResult<CommonDictionaryModel[]>> GetEmailTags();
    Task<OperationResult> UpdateEmailTag(EmailRecipientTagModel requestModel);
    Task<OperationResult> DeleteEmailTag(int id);
    Task<OperationResult> CreateEmailTag(EmailRecipientTagModel requestModel);
}