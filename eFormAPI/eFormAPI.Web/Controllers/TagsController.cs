// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers;

using System.Collections.Generic;
using System.Threading.Tasks;
using Abstractions.Eforms;
using Abstractions.Security;
using Infrastructure.Models.Tags;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

[Authorize]
[Route("api/tags")]
public class TagsController(
    ITagsService tagsService,
    IEformPermissionsService permissionsService)
    : Controller
{
    [HttpGet]
    [Route("index")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.ReadTags)]
    public async Task<OperationDataResult<List<CommonDictionaryModel>>> Index()
    {
        return await tagsService.Index();
    }
        
    [HttpPost]
    [Route("")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.UpdateTags)]
    public async Task<OperationResult> Create([FromBody] CommonTagModel tag)
    {
        return await tagsService.Create(tag.Name);
    }


    [HttpPost]
    [Route("template")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.UpdateTags)]
    public async Task<IActionResult> Update([FromBody] UpdateTemplateTagsModel requestModel)
    {
        if (!await permissionsService.CheckEform(requestModel.TemplateId,
                AuthConsts.EformClaims.EformsClaims.UpdateTags))
        {
            return Forbid();
        }

        return Ok(await tagsService.Update(requestModel));
    }

    [HttpDelete]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.UpdateTags)]
    public async Task<OperationResult> DeleteTag(int tagId)
    {
        return await tagsService.Delete(tagId);
    }

        

    [HttpGet]
    [Route("saved")]
    public async Task<OperationDataResult<SavedTagsModel>> GetSavedTags()
    {
        return await tagsService.GetSavedTags();
    }

    [HttpPut]
    [Route("saved")]
    public async Task<OperationResult> AddTagToSaved([FromBody] SavedTagModel model)
    {
        return await tagsService.AddTagToSaved(model);
    }

    [HttpDelete]
    [Route("saved")]
    public async Task<OperationResult> RemoveTagFromSaved(int tagId)
    {
        return await tagsService.RemoveTagFromSaved(tagId);
    }

    [HttpPut]
    public async Task<OperationResult> UpdateTag([FromBody] CommonTagModel commonTagModel)
    {
        return await tagsService.UpdateTag(commonTagModel);
    }
}