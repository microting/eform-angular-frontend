// Copyright (c) 2007 - 2026 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.PluginsManagement.MenuItemsLoader;

using System.Collections.Generic;
using System.Linq;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Permissions;

/// <summary>
/// Links a plugin menu template to the permissions it declares. Several links of one plugin may
/// share a claim, and Permissions.ClaimName is unique, so an existing permission is reused
/// instead of inserted a second time.
/// </summary>
public static class MenuTemplatePermissionWriter
{
    public static void Link(BaseDbContext dbContext, int menuTemplateId,
        IEnumerable<PluginMenuTemplatePermissionModel> permissions)
    {
        foreach (var itemPermission in permissions)
        {
            var permission = dbContext.Permissions
                .FirstOrDefault(x => x.ClaimName == itemPermission.ClaimName);

            if (permission == null)
            {
                permission = new Permission
                {
                    PermissionName = itemPermission.PermissionName,
                    ClaimName = itemPermission.ClaimName,
                    PermissionType = dbContext.PermissionTypes
                                         .FirstOrDefault(x => x.Name == itemPermission.PermissionTypeName)
                                     ?? new PermissionType { Name = itemPermission.PermissionTypeName }
                };

                dbContext.Permissions.Add(permission);
                dbContext.SaveChanges();
            }

            dbContext.MenuTemplatePermissions.Add(new MenuTemplatePermission
            {
                MenuTemplateId = menuTemplateId,
                PermissionId = permission.Id
            });
            dbContext.SaveChanges();
        }
    }
}
