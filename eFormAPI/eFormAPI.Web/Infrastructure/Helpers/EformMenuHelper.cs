// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Helpers;

using System.Collections.Generic;
using Models.Menu;

public static class EformMenuHelper
{
    public static List<RightMenuItemModel> GetRightMenu()
    {
        return new List<RightMenuItemModel>
        {
            new RightMenuItemModel
            {
                Name = "user",
                E2EId = "sign-out-dropdown",
                Link = "",
                Position = 0
            },
            new RightMenuItemModel
            {
                Name = "User Management",
                LocaleName = "UserManagement",
                E2EId = "user-management-menu",
                Link = "/account-management/users",
                Position = 0,
                ParentId = 10
            },
            new RightMenuItemModel
            {
                Name = "Settings",
                LocaleName = "Settings",
                E2EId = "settings",
                Link = "/account-management/settings",
                Position = 1,
                ParentId = 10
            },
            new RightMenuItemModel
            {
                Name = "Security",
                LocaleName = "Security",
                E2EId = "security",
                Link = "/security",
                Position = 2,
                ParentId = 10
            },
            new RightMenuItemModel
            {
                Name = "Change password",
                LocaleName = "ChangePassword",
                E2EId = "change-password",
                Link = "/account-management/change-password",
                Position = 3,
                ParentId = 10
            },
            new RightMenuItemModel
            {
                Name = "Logout",
                LocaleName = "Logout",
                E2EId = "sign-out",
                Link = "/auth/sign-out",
                Position = 4,
                ParentId = 10
            },
            new RightMenuItemModel
            {
                Name = "Open source licenses",
                LocaleName = "OpenSourceLicenses",
                E2EId = "open-source-licenses",
                Link = "/open-source-licenses",
                Position = 5,
                ParentId = 10
            }
        };
    }
}