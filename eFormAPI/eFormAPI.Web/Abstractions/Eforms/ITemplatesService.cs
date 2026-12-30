// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions.Eforms;

using Infrastructure.Models;
using Infrastructure.Models.Import;
using Infrastructure.Models.Templates;
using Microting.eForm.Dto;
using Microting.eForm.Infrastructure.Models;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

public interface ITemplatesService
{
    Task<OperationResult> Create(EFormXmlModel eFormXmlModel);

    Task<OperationDataResult<ExcelParseResult>> Import(Stream excelStream);

    Task<OperationResult> Delete(int id);

    Task<OperationResult> Deploy(DeployModel deployModel);

    Task<OperationDataResult<int>> Duplicate(TemplateDuplicateRequestModel requestModel);

    Task<OperationDataResult<DeployToModel>> DeployTo(int id);

    Task<OperationDataResult<Template_Dto>> Get(int id);

    Task<OperationDataResult<List<Field>>> GetFields(int id);

    Task<OperationDataResult<TemplateListModel>> Index(TemplateRequestModel templateRequestModel);

    Task<OperationDataResult<List<CommonDictionaryModel>>> GetDictionaryTemplates(string nameFilter, int idFilter);
}