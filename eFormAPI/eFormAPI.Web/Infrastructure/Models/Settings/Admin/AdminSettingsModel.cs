// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class AdminSettingsModel
{
    public HeaderSettingsModel HeaderSettingsModel { get; set; }
    public LoginPageSettingsModel LoginPageSettingsModel { get; set; }
    public SMTPSettingsModel SMTPSettingsModel { get; set; }
    public SwiftSettingsModel SwiftSettingsModel { get; set; }
    public S3SettingsModel S3SettingsModel { get; set; }
    public SDKSettingsModel SdkSettingsModel { get; set; }
    public SendGridSettingsModel SendGridSettingsModel { get; set; }
    public string SiteLink { get; set; }
    public string AssemblyVersion { get; set; }
    public string ThemeVariant { get; set; } = ThemeVariants.Workspace;
}