using System;

namespace eFormAPI.Web.Infrastructure.Models.CentralLogin;

public enum IdentityMode
{
    Local,
    Shadow,
    Central,
}

/// <summary>
/// Per-tenant central-login configuration, bound from the "Identity" section.
/// A tenant with no Identity:* rows is Local with WebRedirect off: behaviour as before.
/// </summary>
public sealed class IdentityModeOptions
{
    public string Mode { get; set; } = "Local";

    public bool WebRedirect { get; set; }

    /// <summary>Portal base, e.g. https://my.microting.com/api/my-microting-pn/central. Empty disables every call.</summary>
    public string ServerUrl { get; set; } = "";

    /// <summary>Basic-auth secret for the portal. Never logged.</summary>
    public string ClientSecret { get; set; } = "";

    /// <summary>Explicit customer number; falls back to DelegatedAccess:Audience, then the site address.</summary>
    public string CustomerNo { get; set; } = "";

    /// <summary>
    /// UserName of the shared service account my.microting.com signs in with
    /// (Identity:ServiceAccountUserName). It never gets a central account. Empty skips nothing.
    /// </summary>
    public string ServiceAccountUserName { get; set; } = "";

    /// <summary>
    /// Staff email domains (Identity:StaffEmailDomains); a user whose address is in one, or a
    /// subdomain, never gets a central account. Same default as the portal. Configuration
    /// binding appends to this array, so configured domains add to the defaults.
    /// </summary>
    public string[] StaffEmailDomains { get; set; } = ["microting.com", "microting.dk"];

    /// <summary>Case-insensitive; unknown or empty is Local.</summary>
    public IdentityMode ParsedMode
        => Enum.TryParse<IdentityMode>(Mode?.Trim(), true, out var m) && Enum.IsDefined(m)
            ? m
            : IdentityMode.Local;
}
