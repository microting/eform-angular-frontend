// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.Reports;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions.Eforms;

public interface IEformReportsService
{
    Task<OperationDataResult<EformReportFullModel>> GetEformReport(int templateId);
    Task<OperationResult> UpdateEformReport(EformReportFullModel requestModel);
}