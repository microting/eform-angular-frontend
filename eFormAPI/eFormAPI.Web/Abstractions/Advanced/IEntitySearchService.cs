// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions.Advanced;

using System.Collections.Generic;
using System.Threading.Tasks;
using Infrastructure.Models;
using Infrastructure.Models.SearchableList;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public interface IEntitySearchService
{
    Task<OperationDataResult<Paged<EntityGroup>>> Index(
        AdvEntitySearchableGroupListRequestModel requestModel);

    Task<OperationDataResult<List<CommonDictionaryTextModel>>> GetEntityGroupDictionary(string entityGroupUid,
        string searchString);

    Task<OperationResult> Create(AdvEntitySearchableGroupEditModel editModel);

    Task<OperationResult> Update(AdvEntitySearchableGroupEditModel editModel);

    Task<OperationDataResult<EntityGroup>> Read(string entityGroupUid);

    Task<OperationResult> Delete(string entityGroupUid);

    Task<OperationResult> SendSearchableGroup(string entityGroupUid);

    Task<OperationDataResult<List<CommonDictionaryModel>>> GetEntityGroupsInDictionary(string searchString);
}