// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Cms;

using System.Collections.Generic;

public class CmsMenuModel
{
    public int? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<CmsMenuItemModel> Items { get; set; } = new();
}
