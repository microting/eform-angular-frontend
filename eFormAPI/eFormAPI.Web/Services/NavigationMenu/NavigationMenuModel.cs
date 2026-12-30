// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.NavigationMenu;

using System.Collections.Generic;

public class NavigationMenuModel
{
    public List<NavigationMenuTemplateModel> MenuTemplates { get; set; } 
        = new List<NavigationMenuTemplateModel>();
    public List<NavigationMenuItemModel> ActualMenu { get; set; } 
        = new List<NavigationMenuItemModel>();
}