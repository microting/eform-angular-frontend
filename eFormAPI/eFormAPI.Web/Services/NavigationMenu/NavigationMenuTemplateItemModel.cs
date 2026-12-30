// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.NavigationMenu;

using System.Collections.Generic;

public class NavigationMenuTemplateItemModel
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string E2EId { get; set; }
    public string Link { get; set; }
    public int? RelatedTemplateItemId { get; set; }
    public List<NavigationMenuTranslationModel> Translations { get; set; }
        = new List<NavigationMenuTranslationModel>();
    public string Icon { get; set; }
}