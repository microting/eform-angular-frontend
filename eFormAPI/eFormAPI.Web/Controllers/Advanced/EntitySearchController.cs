// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers.Advanced;

using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Advanced;
using Infrastructure.Models;
using Infrastructure.Models.SearchableList;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;
using Microting.EformAngularFrontendBase.Infrastructure.Const;

[Authorize]
[Route("api/searchable-groups")]
public class EntitySearchController(IEntitySearchService entitySearchService) : Controller
{
    [HttpPost]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySearch.Read)]
    public Task<OperationDataResult<Paged<EntityGroup>>> Index(
        [FromBody] AdvEntitySearchableGroupListRequestModel requestModel)
    {
        return entitySearchService.Index(requestModel);
    }
        
    [HttpPost]
    [Route("create")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySearch.Create)]
    public Task<OperationResult> Create([FromBody] AdvEntitySearchableGroupEditModel editModel)
    {
        return entitySearchService.Create(editModel);
    }


    [HttpGet]
    [Route("get/{entityGroupUid}")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySearch.Read)]
    public Task<OperationDataResult<EntityGroup>> Read(string entityGroupUid)
    {
        return entitySearchService.Read(entityGroupUid);
    }
        
    [HttpPost]
    [Route("update")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySearch.Update)]
    public Task<OperationResult> Update([FromBody] AdvEntitySearchableGroupEditModel editModel)
    {
        return entitySearchService.Update(editModel);
    }

    [HttpGet]
    [Route("delete/{entityGroupUid}")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySearch.Delete)]
    public Task<OperationResult> Delete(string entityGroupUid)
    {
        return entitySearchService.Delete(entityGroupUid);
    }

    [HttpGet]
    [Route("dict/{entityGroupUid}")]
    [Authorize(Policy = AuthConsts.EformPolicies.Cases.CaseRead)]
    public Task<OperationDataResult<List<CommonDictionaryTextModel>>> GetEntityGroupDictionary(string entityGroupUid,
        string searchString)
    {
        return entitySearchService.GetEntityGroupDictionary(entityGroupUid, searchString);
    }

    [HttpPost]
    [Route("send")]
    public Task<OperationResult> SendSearchableGroup(string entityGroupUid)
    {
        return entitySearchService.SendSearchableGroup(entityGroupUid);
    }

    [HttpGet]
    [Route("dict")]
    public Task<OperationDataResult<List<CommonDictionaryModel>>> GetEntityGroupsInDictionary([FromQuery] string searchString)
    {
        return entitySearchService.GetEntityGroupsInDictionary(searchString);
    }
}