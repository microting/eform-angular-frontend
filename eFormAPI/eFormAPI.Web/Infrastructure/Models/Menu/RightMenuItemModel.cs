// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Menu;

using System.Collections.Generic;

public class RightMenuItemModel
{
    public string Name { get; set; }

    public string LocaleName { get; set; }

    public string Link { get; set; }

    public string E2EId { get; set; }

    public int Position { get; set; }
    public int ParentId { get; set; }

    public List<RightMenuItemModel> MenuItems { get; set; } = new List<RightMenuItemModel>();

    public List<string> Guards { get; set; } = new List<string>();
}