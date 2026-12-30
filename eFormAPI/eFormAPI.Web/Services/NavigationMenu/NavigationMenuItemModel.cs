// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.NavigationMenu;

using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using System.Collections.Generic;

public class NavigationMenuItemModel
{
    public int Id { get; set; }
    public string E2EId { get; set;}
    public string Name { get; set; }
    public string Link { get; set; }
    public MenuItemTypeEnum Type { get; set; }
    public int? RelatedTemplateItemId { get; set; }
    public int? ParentId { get; set; }
    public int Position { get; set; }

    public List<int> SecurityGroupsIds { get; set; }
        = new List<int>();
    public List<NavigationMenuItemModel> Children { get; set; } 
        = new List<NavigationMenuItemModel>();

    public List<NavigationMenuTranslationModel> Translations { get; set; }
        = new List<NavigationMenuTranslationModel>();

    public bool IsInternalLink { get; set; }
    public string Icon { get; set; }
}