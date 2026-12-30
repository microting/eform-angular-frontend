// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Menu;

using System.Collections.Generic;

public class MenuItemModel
{
    public string Name { get; set; }
    public string LocaleName { get; set; }
    public string E2EId { get; set; }
    public string Link { get; set; }
    public string Icon { get; set; }
    public int Position { get; set; }
    public bool IsInternalLink { get; set; }
    /// <summary>Relative API path returning <c>{ model: { count } }</c>; set from the plugin's menu, null when none.</summary>
    public string BadgeUrl { get; set; }
    public List<string> Guards { get; set; } = new List<string>();
    public List<MenuItemModel> MenuItems { get; set; } = new List<MenuItemModel>();
}
