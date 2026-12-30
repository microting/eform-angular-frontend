// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace eFormAPI.Web.Abstractions.Security;

using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;

public interface IClaimsService
{
    Task UpdateAuthenticatedUsers(List<int> securityGroups);
    Task<List<Claim>> GetUserPermissions(int userId, bool isAdmin);
    Task<List<Claim>> GetAllAuthClaims();
    Task<List<Claim>> GetUserClaims(int userId);
    Task<List<string>> GetUserClaimsNames(int userId);
    Task<OperationResult> SetPluginGroupPermissions(int id, ICollection<PluginGroupPermissionsListModel> permissions);
    Task<OperationDataResult<ICollection<PluginPermissionModel>>> GetPluginPermissions(int id);
    Task<OperationDataResult<ICollection<PluginGroupPermissionsListModel>>> GetPluginGroupPermissions(int id);

}