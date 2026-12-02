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

/// <summary>
/// POST /sync. Accepted: <c>{ ok:true }</c>. NotAccepted: my.microting.com answered, but not
/// with ok (a 4xx, or ok false). Unreachable: no answer (no configuration, connect error,
/// timeout, 408, 429, 5xx), as for verify.
/// </summary>
public enum CentralSyncOutcome
{
    Accepted,
    NotAccepted,
    Unreachable,
}

/// <summary>
/// POST /accounts answer. <paramref name="AccountId"/>: the created account's id, null when none was made.
/// <paramref name="Answered"/>: my.microting.com gave a verdict (a 409/422 refusal included); false for
/// no config, connect error, timeout, 408, 429 and 5xx.
/// </summary>
public readonly record struct CentralCreateAccountResult(string? AccountId, bool Answered);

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

public sealed class CentralCreateAccountPayload
{
    public int TenantUserId { get; set; }
    public string? Email { get; set; }
    public string UserName { get; set; } = "";
    public string? PhoneNumber { get; set; }
    public string? PasswordHash { get; set; }
    public string SecurityStamp { get; set; } = "";
    public bool EmailConfirmed { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public string? AuthenticatorSecret { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
}

public sealed class CentralCreateAccountResponse
{
    public string? AccountId { get; set; }
}

/// <summary>
/// A change made on my.microting.com, mirrored to the tenant (api/identity/central-mirror).
/// Null fields are left as they are. <see cref="AccountId"/> must equal the user's
/// my.microting.com/central link key, or the mirror is refused.
/// </summary>
public sealed class CentralMirrorPayload
{
    public int TenantUserId { get; set; }
    public string AccountId { get; set; } = "";
    public string? PasswordHash { get; set; }
    public string? SecurityStamp { get; set; }
    public string? Email { get; set; }
    /// <summary>Sent only when the user name should follow the email (app login looks users up by user name).</summary>
    public string? UserName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public bool? TwoFactorEnabled { get; set; }
    public string? AuthenticatorSecret { get; set; }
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
