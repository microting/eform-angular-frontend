// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Services.Mailing.EmailRecipients;

using System.Threading.Tasks;
using Infrastructure.Models.Mailing;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public interface IEmailRecipientsService
{
    Task<OperationDataResult<Paged<EmailRecipientModel>>> GetEmailRecipients(
        EmailRecipientsRequestModel requestModel);
    Task<OperationResult> UpdateEmailRecipient(
        EmailRecipientUpdateModel requestModel);
    Task<OperationResult> DeleteEmailRecipient(int id);
    Task<OperationResult> CreateEmailRecipient(EmailRecipientsCreateModel createModel);
    Task<OperationDataResult<EmailRecipientTagCommonModel[]>> GetEmailRecipientsAndTags();
    Task<OperationDataResult<CommonDictionaryModel[]>> GetSimpleEmailRecipients();
}