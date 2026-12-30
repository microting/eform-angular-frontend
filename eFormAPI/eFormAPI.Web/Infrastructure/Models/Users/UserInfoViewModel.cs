// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System;

namespace eFormAPI.Web.Infrastructure.Models.Users;

public class UserInfoViewModel
{
    public int Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public string Role { get; set; }
    public string GroupName { get; set; }
    public string UserName { get; set; }
    public string Language { get; set; }
    public string Formats { get; set; }
    public string TimeZone { get; set; }
    public bool DarkTheme { get; set; }
    public string ThemeVariant { get; set; }
    public bool IsDeviceUser { get; set; }
    public bool EmailConfirmed { get; set; }
    public string ArchiveSoftwareVersion { get; set; }
    public string ArchiveModel { get; set; }
    public string ArchiveManufacturer { get; set; }
    public string ArchiveOsVersion { get; set; }
    public string TimeRegistrationSoftwareVersion { get; set; }
    public string TimeRegistrationModel { get; set; }
    public string TimeRegistrationManufacturer { get; set; }
    public string TimeRegistrationOsVersion { get; set; }
    public string ProfilePicture { get; set; }
    public string ProfilePictureSnapshot { get; set; }
    public string EmailSha256 { get; set; }
}