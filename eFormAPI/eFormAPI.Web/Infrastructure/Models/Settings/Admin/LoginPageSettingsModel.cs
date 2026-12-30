// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class LoginPageSettingsModel
{
    public string MainText { get; set; }
    public bool MainTextVisible { get; set; }
    public string SecondaryText { get; set; }
    public bool SecondaryTextVisible { get; set; }
    public string ImageLink { get; set; }
    public bool ImageLinkVisible { get; set; }
    public bool IsSMTPExists { get; set; }
    public bool IsSendGridExists { get; set; }

    /// <summary>Show "Log ind med my.microting.com": Identity:Mode is Shadow or Central.</summary>
    public bool CentralLogin { get; set; }

    /// <summary>Identity:Mode is Central: my.microting.com sends a linked user's reset mail, so
    /// the forgot-password link shows even without the tenant's own SendGrid.</summary>
    public bool CentralMode { get; set; }

    /// <summary>Send the login page straight to my.microting.com: Mode Central and Identity:WebRedirect on.</summary>
    public bool WebRedirect { get; set; }
}