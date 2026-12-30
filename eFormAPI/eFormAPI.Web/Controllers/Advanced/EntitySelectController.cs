// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers.Advanced;

using Microting.EformAngularFrontendBase.Infrastructure.Const;
using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Advanced;
using Infrastructure.Models;
using Infrastructure.Models.SelectableList;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

[Authorize]
[Route("api/selectable-groups")]
public class EntitySelectController(IEntitySelectService entitySelectService) : Controller
{
    [HttpPost]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySelect.Read)]
    public Task<OperationDataResult<Paged<EntityGroup>>> Index(
        [FromBody] AdvEntitySelectableGroupListRequestModel requestModel)
    {
        return entitySelectService.Index(requestModel);
    }

    [HttpPost]
    [Route("create")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySelect.Create)]
    public Task<OperationResult> Create([FromBody] AdvEntitySelectableGroupEditModel editModel)
    {
        return entitySelectService.Create(editModel);
    }
        
    [HttpGet]
    [Route("get/{entityGroupUid}")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySelect.Read)]
    public Task<OperationDataResult<EntityGroup>> Read(string entityGroupUid)
    {
        return entitySelectService.Read(entityGroupUid);
    }

    [HttpPost]
    [Route("update")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySelect.Update)]
    public Task<OperationResult> Update([FromBody] AdvEntitySelectableGroupEditModel editModel)
    {
        return entitySelectService.Update(editModel);
    }
        
    [HttpGet]
    [Route("delete/{entityGroupUid}")]
    [Authorize(Policy = AuthConsts.EformPolicies.EntitySelect.Delete)]
    public Task<OperationResult> Delete(string entityGroupUid)
    {
        return entitySelectService.Delete(entityGroupUid);
    }

    [HttpGet]
    [Route("dict/{entityGroupUid}")]
    [Authorize(Policy = AuthConsts.EformPolicies.Cases.CaseRead)]
    public Task<OperationDataResult<List<CommonDictionaryTextModel>>> GetEntityGroupDictionary(string entityGroupUid)
    {
        return entitySelectService.GetEntityGroupDictionary(entityGroupUid);
    }


    [HttpGet]
    [Route("dict")]
    public Task<OperationDataResult<List<CommonDictionaryModel>>> GetEntityGroupsInDictionary([FromQuery] string searchString)
    {
        return entitySelectService.GetEntityGroupsInDictionary(searchString);
    }
}