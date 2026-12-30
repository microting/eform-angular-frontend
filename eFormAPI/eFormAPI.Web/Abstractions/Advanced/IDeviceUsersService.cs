// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions.Advanced;

using Microting.eFormApi.BasePn.Infrastructure.Models.Common;
using System.Collections.Generic;
using System.Threading.Tasks;
using Infrastructure.Models;
using Infrastructure.Models.DeviceUsers;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
public interface IDeviceUsersService
{
    Task<OperationDataResult<List<DeviceUser>>> Index(DeviceUserSearchRequestModel requestModel);

    Task<OperationDataResult<int>> Create(DeviceUserModel deviceUserModel);

    Task<OperationDataResult<DeviceUser>> Read(int id);

    Task<OperationResult> Update(DeviceUserModel deviceUserModel);

    Task<OperationResult> Delete(int id);

    Task<OperationDataResult<List<CommonDictionaryModel>>> ReadCommonDictionary();

    Task<OperationDataResult<bool>> SkipCloudDeploy();
}