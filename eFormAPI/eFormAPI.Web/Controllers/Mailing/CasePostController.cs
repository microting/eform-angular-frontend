// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Controllers.Mailing;

using System.Threading.Tasks;
using Infrastructure.Models.Mailing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Services.Mailing.CasePost;

[Authorize]
public class CasePostController : Controller
{
    private readonly ICasePostService _casePostService;

    public CasePostController(ICasePostService casePostService)
    {
        _casePostService = casePostService;
    }

    [HttpGet]
    [Route("api/cases/posts")]
    public async Task<OperationDataResult<CasePostsListModel>> GetAllPosts(CasePostsRequest requestModel)
    {
        return await _casePostService.GetAllPosts(requestModel);
    }

    [HttpGet]
    [Route("api/cases/posts/view/{id}")]
    public async Task<OperationDataResult<CasePostViewModel>> GetPostForView(int id)
    {
        return await _casePostService.GetPostForView(id);
    }

    [HttpPost]
    [Route("api/cases/posts")]
    public async Task<OperationResult> CreatePost([FromBody] CasePostCreateModel model)
    {
        return await _casePostService.CreatePost(model);
    }
}