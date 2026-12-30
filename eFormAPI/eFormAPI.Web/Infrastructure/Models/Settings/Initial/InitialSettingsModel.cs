// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Initial;

public class InitialSettingsModel
{
    public ConnectionStringMainModel ConnectionStringMain { get; set; }
    public ConnectionStringSDKModel ConnectionStringSdk { get; set; }
    public AdminSetupModel AdminSetupModel { get; set; }
    public GeneralAppSetupSettingsModel GeneralAppSetupSettingsModel { get; set; }
}