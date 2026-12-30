// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class HeaderSettingsModel
{
    public string MainText { get; set; }
    public bool MainTextVisible { get; set; }
    public string SecondaryText { get; set; }
    public bool SecondaryTextVisible { get; set; }
    public string ImageLink { get; set; }
    public bool ImageLinkVisible { get; set; }
}