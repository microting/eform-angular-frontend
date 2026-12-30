// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Cms;

public class CmsMenuItemSaveModel
{
    public int? Id { get; set; }
    public int? ParentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int? PageId { get; set; }
    public string? ExternalUrl { get; set; }
    public string Target { get; set; } = "_self";
    public int Order { get; set; }
}
