// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class SwiftSettingsModel
{
    public bool SwiftEnabled { get; set; }
    public string SwiftUserName { get; set; }
    public string SwiftPassword { get; set; }
    public string SwiftEndpoint { get; set; }
    public string KeystoneEndpoint { get; set; }
}