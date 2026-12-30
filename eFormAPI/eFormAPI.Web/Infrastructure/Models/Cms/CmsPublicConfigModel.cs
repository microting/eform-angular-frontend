// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Cms;

using Settings.Admin;

public class CmsPublicConfigModel
{
    public bool IsCmsEnabled { get; set; }
    public bool IsMenuSticky { get; set; }
    public string ThemeVariant { get; set; } = ThemeVariants.Workspace;
}
