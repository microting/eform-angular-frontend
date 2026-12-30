// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Services.Mailing.CasePost;

using System.Threading.Tasks;
using Infrastructure.Models.Mailing;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

public interface ICasePostService
{
    Task<OperationDataResult<CasePostsListModel>> GetAllPosts(
        CasePostsRequest requestModel);

    Task<OperationDataResult<CasePostViewModel>> GetPostForView(
        int id);

    Task<OperationResult> CreatePost(
        CasePostCreateModel requestModel);
}