// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Cms;

public class CmsSettingsModel
{
    public bool IsCmsEnabled { get; set; }
    public bool IsMenuSticky { get; set; }
    public int? ActiveMenuId { get; set; }
}
