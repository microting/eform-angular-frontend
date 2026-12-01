using System;
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models.CentralLogin;

public enum CentralVerifyOutcome
{
    Ok,
    Invalid,
    Locked,
    Disabled,
    Stale,
    NotLinked,
    Unreachable,
}

public sealed class CentralVerifyRequest
{
    public int TenantUserId { get; set; }
    public string AccountId { get; set; } = "";
    public string Password { get; set; } = "";
    public string SecurityStamp { get; set; } = "";
}

public sealed class CentralVerifyResponse
{
    public string? Result { get; set; }
}

public sealed class CentralSyncPayload
{
    public int TenantUserId { get; set; }
    public string AccountId { get; set; } = "";
    public string? PasswordHash { get; set; }
    public string SecurityStamp { get; set; } = "";
    public string? Email { get; set; }
    public string? UserName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public string? AuthenticatorSecret { get; set; }
}

public sealed class CentralSyncResponse
{
    public bool Ok { get; set; }
}

public sealed class CentralForgotRequest
{
    public string Identifier { get; set; } = "";
}

public sealed class CentralStatusItem
{
    public int TenantUserId { get; set; }
    public string? AccountId { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public bool Locked { get; set; }
    public List<string> Methods { get; set; } = new();
}
