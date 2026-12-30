// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions.Eforms;

using System.Threading.Tasks;
using Infrastructure.Models.VisualEformEditor;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

public interface ITemplateVisualEditorService
{
    Task<OperationDataResult<EformVisualEditorModel>> ReadVisualTemplate(int id);

    Task<OperationResult> CreateVisualTemplate(EformVisualEditorCreateModel model);

    Task<OperationResult> UpdateVisualTemplate(EformVisualEditorUpdateModel model);
}