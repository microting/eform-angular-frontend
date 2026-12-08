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
    public string? Email { get; set; }
    public bool EmailConfirmed { get; set; }
    /// <summary>The central copy's number, E.164.</summary>
    public string? Phone { get; set; }
    public bool PhoneConfirmed { get; set; }
    /// <summary>An open code exists for the account's current number (absent from an older portal: false).</summary>
    public bool SmsPending { get; set; }
    /// <summary>An open code exists for the account's current e-mail (absent from an older portal: false).</summary>
    public bool EmailPending { get; set; }
}

/// <summary>POST /contact/send-code.</summary>
public sealed class CentralContactSendRequest
{
    public int TenantUserId { get; set; }
    public string Channel { get; set; } = "";
    public string Target { get; set; } = "";
}

/// <summary>POST /contact/confirm.</summary>
public sealed class CentralContactConfirmRequest
{
    public int TenantUserId { get; set; }
    public string Channel { get; set; } = "";
    public string Target { get; set; } = "";
    public string Code { get; set; } = "";
}

/// <summary>
/// The body of a /contact/send-code or /contact/confirm answer: 200 <c>{ sent }</c> or <c>{ confirmed }</c>,
/// 422 <c>{ reason, resendInSeconds?, triesLeft? }</c>.
/// </summary>
public sealed class CentralContactResponse
{
    public bool Sent { get; set; }
    public bool Confirmed { get; set; }
    public string? Reason { get; set; }
    public int? ResendInSeconds { get; set; }
    public int? TriesLeft { get; set; }
}

/// <summary>
/// A contact call's outcome. <paramref name="Answered"/> false: my.microting.com did not answer (as for sync).
/// <paramref name="Ok"/>: sent or confirmed. <paramref name="Reason"/>: the portal's refusal reason, when it gave one.
/// </summary>
public readonly record struct CentralContactReply(
    bool Answered, bool Ok, string? Reason, int? ResendInSeconds, int? TriesLeft);

/// <summary>The contact channels: <c>sms</c> (the phone) and <c>email</c>.</summary>
public static class ContactChannels
{
    public static readonly string Sms = "sms";
    public static readonly string Email = "email";
}

/// <summary>
/// Refusal messages of the contact endpoints. The portal's own reasons are passed through as given;
/// these are the ones the tenant decides before (or instead of) asking it.
/// </summary>
public static class ContactReasons
{
    /// <summary>Local mode, no central account, or no such user.</summary>
    public static readonly string NotLinked = "ContactNotLinked";

    /// <summary>Unknown channel, a number that is not one, or an e-mail other than the user's own.</summary>
    public static readonly string InvalidTarget = "ContactInvalidTarget";

    /// <summary>my.microting.com did not answer, or gave no reason.</summary>
    public static readonly string SendFailed = "ContactSendFailed";

    /// <summary>GET status: my.microting.com did not answer.</summary>
    public static readonly string StatusUnavailable = "CentralStatusUnavailable";
}

/// <summary>POST api/account/contact/send-code: always the signed-in user.</summary>
public class ContactSendModel
{
    public string Channel { get; set; } = "";
    public string Target { get; set; } = "";
}

/// <summary>POST api/account/contact/confirm: always the signed-in user.</summary>
public class ContactConfirmModel : ContactSendModel
{
    public string Code { get; set; } = "";
}

/// <summary>POST api/identity/contact/send-code: <see cref="Email"/> names the worker's login user.</summary>
public sealed class ContactAdminSendModel : ContactSendModel
{
    public string Email { get; set; } = "";
}

/// <summary>POST api/identity/contact/confirm: <see cref="Email"/> names the worker's login user.</summary>
public sealed class ContactAdminConfirmModel : ContactConfirmModel
{
    public string Email { get; set; } = "";
}

public sealed class ContactSendResultModel
{
    public bool Sent { get; set; }
    public int? ResendInSeconds { get; set; }
}

public sealed class ContactConfirmResultModel
{
    public bool Confirmed { get; set; }
    public int? TriesLeft { get; set; }
}

/// <summary>GET api/account/contact/status.</summary>
public sealed class ContactSelfStatusModel
{
    public bool Available { get; set; }
    public string? Phone { get; set; }
    public bool PhoneConfirmed { get; set; }
    public string? Email { get; set; }
    public bool EmailConfirmed { get; set; }
    public bool SmsPending { get; set; }
    public bool EmailPending { get; set; }
    public List<string> Methods { get; set; } = new();
    /// <summary>The login providers switched on at my.microting.com; empty when unknown or the tenant is not in Central mode.</summary>
    public List<string> EnabledProviders { get; set; } = new();
}

/// <summary>GET {ServerUrl}/providers: the portal's public list of active login providers.</summary>
public sealed class CentralProvidersReply
{
    public List<string> Providers { get; set; } = new();
}

/// <summary>One row of GET api/identity/contact/status, per asked key (an e-mail, or a phone for phone-only users; Email is empty for them).</summary>
public sealed class ContactUserStatusModel
{
    /// <summary>The key as it was asked (e-mail or phone), so a consumer can match rows to its keys.</summary>
    public string Key { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>The login user's id; null when no single user has the e-mail.</summary>
    public int? UserId { get; set; }
    public bool Available { get; set; }
    public string? Phone { get; set; }
    public bool PhoneConfirmed { get; set; }
    public bool EmailConfirmed { get; set; }
    public bool SmsPending { get; set; }
    public bool EmailPending { get; set; }
    /// <summary>The tenant is in a central mode, the portal answered, and this user has no usable central account.</summary>
    public bool NotLinked { get; set; }
}
