// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.


namespace eFormAPI.Web.Abstractions.Eforms;

using Microting.eFormApi.BasePn.Infrastructure.Models.Application.Case.CaseEdit;
using System.Threading.Tasks;
using Infrastructure.Models.Cases.Request;
using Infrastructure.Models.Cases.Response;
using Microting.eForm.Infrastructure.Models;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

public interface ICasesService
{
    Task<OperationDataResult<CaseListModel>> Index(CaseRequestModel requestModel);

    Task<OperationDataResult<ReplyElement>> Read(int id);

    Task<OperationResult> Delete(int id);

    Task<OperationResult> Update(ReplyRequest model);

    Task<OperationResult> Archive(int caseId);

    Task<OperationResult> Unarchive(int caseId);
    Task<OperationDataResult<LatestCaseActivity>> GetLatestActivity();
}