// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.Tags;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

namespace eFormAPI.Web.Abstractions.Eforms;

public interface ITagsService
{
    Task<OperationDataResult<List<CommonDictionaryModel>>> Index();

    Task<OperationResult> Delete(int tagId);

    Task<OperationResult> Create(string tagName);

    Task<OperationResult> Update(UpdateTemplateTagsModel requestModel);

    Task<OperationDataResult<SavedTagsModel>> GetSavedTags();

    Task<OperationResult> RemoveTagFromSaved(int tagId);

    Task<OperationResult> AddTagToSaved(SavedTagModel requestModel);

    Task<OperationResult> UpdateTag(CommonTagModel commonTagModel);
}