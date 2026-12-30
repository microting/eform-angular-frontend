// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions;

using System.IO;
using System.Threading.Tasks;
using Infrastructure.Models.ReportEformCase;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
public interface IWordService
{
    public Task<OperationDataResult<Stream>> GenerateWordDashboard(EFormCasesReportModel reportModel);
}