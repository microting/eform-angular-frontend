// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class SMTPSettingsModel
{
    public string Host { get; set; }
    public string Port { get; set; }
    public string Login { get; set; }
    public string Password { get; set; }
}