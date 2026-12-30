// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Sentry;

namespace eFormAPI.Web.Services.Security;

using System;
using System.Linq;
using System.Threading.Tasks;
using Abstractions;
using eFormAPI.Web.Abstractions.Security;
using Infrastructure.Models.Permissions;
using Microsoft.Extensions.Logging;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Permissions;

public class PermissionsService(
    BaseDbContext dbContext,
    ILocalizationService localizationService,
    ILogger<PermissionsService> logger,
    IClaimsService claimsService)
    : IPermissionsService
{
    public async Task<OperationDataResult<PermissionsModel>> GetGroupPermissions(int groupId)
    {
        try
        {
            SecurityGroup group = await dbContext.SecurityGroups.FirstOrDefaultAsync(x => x.Id == groupId);
            if (group == null)
            {
                return new OperationDataResult<PermissionsModel>(false,
                    localizationService.GetString("SecurityGroupNotFound"));
            }

            var permissionModels = await dbContext.Permissions
                .Select(x => new PermissionModel()
                {
                    Id = x.Id,
                    ClaimName = x.ClaimName,
                    PermissionName = x.PermissionName,
                    PermissionType = x.PermissionType.Name,
                    PermissionTypeId = x.PermissionTypeId,
                    IsEnabled = dbContext.GroupPermissions.Any(g => g.SecurityGroupId == groupId
                                                                     && g.PermissionId == x.Id)
                })
                .ToListAsync();

            var permissionTypes = permissionModels
                .OrderBy(x => x.PermissionType)
                .GroupBy(x => x.PermissionType)
                .Select(g => new PermissionTypeModel()
                {
                    Name = g.Key,
                    Permissions = g.Select(permission => permission).ToList()
                }).ToList();

            var result = new PermissionsModel
            {
                GroupId = groupId,
                GroupName = group.Name,
                PermissionTypes = permissionTypes
            };
            return new OperationDataResult<PermissionsModel>(true, result);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<PermissionsModel>(false,
                localizationService.GetString("ErrorWhileObtainingPermissions"));
        }
    }

    public async Task<OperationResult> UpdatePermissions(PermissionsUpdateModel requestModel)
    {
        try
        {
            if (!await dbContext.SecurityGroups.AnyAsync(x => x.Id == requestModel.GroupId))
            {
                return new OperationDataResult<PermissionsModel>(false,
                    localizationService.GetString("SecurityGroupNotFound"));
            }

            //using (var transaction = await _dbContext.Database.BeginTransactionAsync())
//                {
            var enabledList = requestModel.Permissions
                .Where(x => x.IsEnabled)
                .Select(x => x.Id)
                .ToList();

            // for delete
            var forDelete = dbContext.GroupPermissions
                .Where(x => x.SecurityGroupId == requestModel.GroupId)
                .Where(x => !enabledList.Contains(x.Permission.Id));

            dbContext.GroupPermissions.RemoveRange(forDelete);
            await dbContext.SaveChangesAsync();

            var list = dbContext.GroupPermissions
                .Where(x => x.SecurityGroupId == requestModel.GroupId)
                .Where(x => enabledList.Contains(x.Permission.Id))
                .Select(x => x.Permission.Id)
                .ToList();

            foreach (var permissionId in enabledList)
            {
                if (!list.Contains(permissionId))
                {
                    await dbContext.GroupPermissions.AddAsync(new GroupPermission()
                    {
                        PermissionId = permissionId,
                        SecurityGroupId = requestModel.GroupId
                    });
                }
            }

            await dbContext.SaveChangesAsync();

            // Update claims in memory store
            await claimsService.UpdateAuthenticatedUsers(new List<int> { requestModel.GroupId });

            //transaction.Commit();
//                }

            return new OperationResult(true,
                localizationService.GetString("PermissionsUpdatedSuccessfully"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetString("ErrorWhileUpdatingPermissions"));
        }
    }
}