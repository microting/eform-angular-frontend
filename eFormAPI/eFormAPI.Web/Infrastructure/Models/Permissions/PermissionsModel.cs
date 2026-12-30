// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models.Permissions;

public class PermissionsModel
{
    public int GroupId { get; set; }
    public string GroupName { get; set; }

    public List<PermissionTypeModel> PermissionTypes { get; set; }
        = new List<PermissionTypeModel>();
}