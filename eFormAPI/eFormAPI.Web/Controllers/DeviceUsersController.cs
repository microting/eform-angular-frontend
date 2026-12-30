// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers;

using System.Collections.Generic;
using System.Threading.Tasks;
using Abstractions;
using eFormAPI.Web.Abstractions.Advanced;
using Infrastructure.Models;
using Infrastructure.Models.DeviceUsers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

[Authorize]
[Route("api/device-users")]
public class DeviceUsersController(
    IDeviceUsersService deviceUsersService,
    ILocalizationService localizationService)
    : Controller
{
    [HttpPost]
    [Route("index")]
    [Authorize(Policy = AuthConsts.EformPolicies.DeviceUsers.Read)]
    public async Task<OperationDataResult<List<DeviceUser>>> Index([FromBody] DeviceUserSearchRequestModel requestModel)
    {
        return await deviceUsersService.Index(requestModel);
    }

    [HttpPut]
    [Route("create")]
    [Authorize(Policy = AuthConsts.EformPolicies.DeviceUsers.Create)]
    public async Task<OperationDataResult<int>> Create([FromBody] DeviceUserModel deviceUserModel)
    {
        if (!ModelState.IsValid)
            return new OperationDataResult<int>(false,
                localizationService.GetString("DeviceUserCouldNotBeCreated"));

        return await deviceUsersService.Create(deviceUserModel);
    }

    [HttpGet]
    [Route("read/{id}")]
    [Authorize(Policy = AuthConsts.EformPolicies.DeviceUsers.Update)]
    public async Task<OperationDataResult<DeviceUser>> Read(int id)
    {
        return await deviceUsersService.Read(id);
    }

    [HttpPost]
    [Route("update")]
    [Authorize(Policy = AuthConsts.EformPolicies.DeviceUsers.Update)]
    public async Task<OperationResult> Update([FromBody] DeviceUserModel deviceUserModel)
    {
        return await deviceUsersService.Update(deviceUserModel);
    }

    [HttpDelete]
    [Route("delete/{id}")]
    [Authorize(Policy = AuthConsts.EformPolicies.DeviceUsers.Delete)]
    public async Task<OperationResult> Delete(int id)
    {
        return await deviceUsersService.Delete(id);
    }

    [HttpGet]
    [Route("common-dictionary")]
    [Authorize(Policy = AuthConsts.EformPolicies.DeviceUsers.Update)]
    public async Task<OperationDataResult<List<CommonDictionaryModel>>> ReadCommonDictionary()
    {
        return await deviceUsersService.ReadCommonDictionary();
    }

    [HttpGet]
    [Route("skip-cloud-deploy")]
    public async Task<OperationDataResult<bool>> SkipCloudDeploy()
    {
        return await deviceUsersService.SkipCloudDeploy();
    }
}