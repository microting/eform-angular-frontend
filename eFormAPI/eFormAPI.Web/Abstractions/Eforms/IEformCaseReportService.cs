// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions.Eforms;

using System.IO;
using System.Threading.Tasks;
using Infrastructure.Models;
using Infrastructure.Models.ReportEformCase;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

public interface IEformCaseReportService
{
    public Task<OperationDataResult<EFormCasesReportModel>> GetReportEformCases(EFormCaseReportRequest eFormCaseReportRequest);

    public Task<OperationDataResult<Stream>> GenerateReportFile(EFormCaseReportRequest model);

    public Task<OperationResult> UpdateReportHeaders(EformDocxReportHeadersModel eformDocxReportHeadersModel);
        
    public Task<OperationDataResult<EformDocxReportHeadersModel>> GetReportHeadersByTemplateId(int templateId);
}