// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.User;

public class UserSettingsModel
{
    public string Locale { get; set; }
    public int LanguageId { get; set; }
    public bool DarkTheme { get; set; }
    public string ThemeMode { get; set; }
    public string ThemeVariant { get; set; }
    public string Formats { get; set; }
    public string TimeZone { get; set; }
    public string LoginRedirectUrl { get; set; }
    public string ProfilePicture { get; set; }
    public string ProfilePictureSnapshot { get; set; }
    public string EmailSha256 { get; set; }
}