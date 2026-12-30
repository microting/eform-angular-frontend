// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Menu;

using System.Collections.Generic;

public class MenuModel
{
    public List<MenuItemModel> LeftMenu { get; set; } = new List<MenuItemModel>();
    public List<MenuItemModel> RightMenu { get; set; } = new List<MenuItemModel>();
}
