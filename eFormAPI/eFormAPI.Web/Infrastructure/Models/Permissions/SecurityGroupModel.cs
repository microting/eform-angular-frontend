// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models.Permissions;

public class SecurityGroupModel
{
    public int Id { get; set; }

    public string GroupName { get; set; }

    public int UserAmount { get; set; }

    public string RedirectLink { get; set; }

    public List<SecurityGroupUserModel> UsersList { get; set; }
        = new List<SecurityGroupUserModel>();
}