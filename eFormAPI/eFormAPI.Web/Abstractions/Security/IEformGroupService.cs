// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.EformPermissions;
using eFormAPI.Web.Infrastructure.Models.Templates;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions.Security;

public interface IEformGroupService
{
    Task<OperationResult> AddEformToGroup(EformBindGroupModel requestModel);

    Task<OperationDataResult<TemplateListModel>> GetAvailableEforms(TemplateRequestModel templateRequestModel,
        int groupId);

    Task<OperationDataResult<List<EformPermissionsSimpleModel>>> GetEformSimpleInfo();
    Task<OperationResult> UpdateGroupEformPermissions(EformPermissionsModel requestModel);
    Task<OperationDataResult<EformsPermissionsModel>> GetGroupEforms(int groupId);
    Task<OperationResult> DeleteEformFromGroup(int templateId, int groupId);
}