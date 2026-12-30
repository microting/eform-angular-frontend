// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers;

using System.Threading.Tasks;
using Abstractions;
using Infrastructure.Models.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;
using Microting.EformAngularFrontendBase.Infrastructure.Const;

[Authorize]
[Route("api/admin")]
public class AdminController(IAdminService adminService) : Controller
{
    [HttpPost]
    [Route("get-users")]
    [Authorize(Policy = AuthConsts.EformPolicies.UserManagement.Read)]
    public async Task<OperationDataResult<Paged<UserInfoViewModel>>> Index([FromBody] UserInfoRequest paginationModel)
    {
        return await adminService.Index(paginationModel);
    }

    [HttpPost]
    [Route("create-user")]
    [Authorize(Policy = AuthConsts.EformPolicies.UserManagement.Create)]
    public async Task<OperationResult> Create([FromBody] UserRegisterModel userRegisterModel)
    {
        return await adminService.Create(userRegisterModel);
    }

    [HttpGet]
    [Route("user/{userId}")]
    [Authorize(Policy = AuthConsts.EformPolicies.UserManagement.Read)]
    public Task<OperationDataResult<UserRegisterModel>> Read(int userId)
    {
        return adminService.Read(userId);
    }
        
    [HttpPost]
    [Route("update-user")]
    [Authorize(Policy = AuthConsts.EformPolicies.UserManagement.Update)]
    public async Task<OperationResult> Update([FromBody] UserRegisterModel userRegisterModel)
    {
        return await adminService.Update(userRegisterModel);
    }
        
    [HttpGet]
    [Route("delete-user/{userId}")]
    [Authorize(Policy = AuthConsts.EformPolicies.UserManagement.Delete)]
    public Task<OperationResult> Delete(int userId)
    {
        return adminService.Delete(userId);
    }

    [HttpGet]
    [Route("confirm-email/{userId}")]
    [Authorize(Policy = AuthConsts.EformPolicies.UserManagement.Update)]
    public Task<OperationResult> ConfirmEmail(int userId)
    {
        return adminService.ConfirmEmail(userId);
    }

    [HttpGet]
    [Route("enable-two-factor")]
    [Authorize(Roles = EformRole.Admin)]
    public Task<OperationResult> EnableTwoFactorAuthForce()
    {
        return adminService.EnableTwoFactorAuthForce();
    }

    [HttpGet]
    [Route("disable-two-factor")]
    [Authorize(Roles = EformRole.Admin)]
    public Task<OperationResult> DisableTwoFactorAuthForce()
    {
        return adminService.DisableTwoFactorAuthForce();
    }
}