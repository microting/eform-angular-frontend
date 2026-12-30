// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.Permissions;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

namespace eFormAPI.Web.Abstractions.Security;

public interface ISecurityGroupService
{
    Task<OperationResult> CreateSecurityGroup(SecurityGroupCreateModel requestModel);
    Task<OperationDataResult<SecurityGroupModel>> GetSecurityGroup(int id);
    Task<OperationDataResult<Paged<SecurityGroupModel>>> GetSecurityGroups(SecurityGroupRequestModel requestModel);
    Task<OperationDataResult<List<CommonDictionaryModel>>> GetSecurityGroupsDictionary();
    Task<OperationResult> UpdateSecurityGroup(SecurityGroupUpdateModel requestModel);
    Task<OperationResult> UpdateSecurityGroupSettings(SecurityGroupSettingsUpdateModel requestModel);
    Task<OperationResult> DeleteSecurityGroup(int id);

}