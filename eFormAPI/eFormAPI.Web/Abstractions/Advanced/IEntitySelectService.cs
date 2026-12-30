// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions.Advanced;

using Infrastructure.Models;
using Infrastructure.Models.SelectableList;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;
using System.Collections.Generic;
using System.Threading.Tasks;

public interface IEntitySelectService
{
    Task<OperationDataResult<Paged<EntityGroup>>> Index(
        AdvEntitySelectableGroupListRequestModel requestModel);

    Task<OperationResult> Create(AdvEntitySelectableGroupEditModel editModel);

    Task<OperationResult> Update(AdvEntitySelectableGroupEditModel editModel);

    Task<OperationDataResult<EntityGroup>> Read(string entityGroupUid);

    Task<OperationDataResult<List<CommonDictionaryTextModel>>> GetEntityGroupDictionary(string entityGroupUid);

    Task<OperationResult> Delete(string entityGroupUid);

    Task<OperationDataResult<List<CommonDictionaryModel>>> GetEntityGroupsInDictionary(string searchString);
}