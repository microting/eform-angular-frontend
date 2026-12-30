// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models.Permissions;

public class SecurityGroupUpdateModel
{
    public int Id { get; set; }
    public string Name { get; set; }

    public List<int> UserIds { get; set; }
        = new List<int>();
}