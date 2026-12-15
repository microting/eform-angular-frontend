using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.CentralLogin;
using eFormAPI.Web.Hosting.Security;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Services.CentralLogin;

/// <summary>
/// Phone and e-mail confirmation, done by my.microting.com (POST /contact/send-code, /contact/confirm).
///
/// SMS: the target is normalised to E.164 (8 digits alone are Danish) and sent as it is. The tenant
/// stores nothing: my.microting.com binds the code to that number, and on a confirm sets it on the
/// account as confirmed and mirrors it back to the tenant.
///
/// E-mail: my.microting.com sends only to the account's own address, so the target must be the user's
/// own e-mail, and the user is pushed (POST /sync) before the send so the central copy is current.
///
/// User Id 1 (the installation's first admin) and delegated principals are never available, link or no
/// link, as for <see cref="CentralMirrorService"/>. The central account is found by the
/// my.microting.com/central link row, as the central-status passthrough does. This never signs anyone
/// in and never sets a credential.
/// </summary>
public sealed class ContactVerificationService(
    UserManager<EformUser> userManager,
    BaseDbContext dbContext,
    ICentralIdentityClient centralClient,
    IOptionsMonitor<IdentityModeOptions> identityMode) : IContactVerificationService
{
    private bool CentralActive => identityMode.CurrentValue.ParsedMode != IdentityMode.Local;

    public async Task<OperationDataResult<ContactSelfStatusModel>> GetStatusAsync(int userId, CancellationToken ct)
    {
        var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        var model = new ContactSelfStatusModel { Phone = user?.PhoneNumber, Email = DisplayEmail(user?.Email) };
        if (await EligibleAccountIdAsync(user, ct) == null)
        {
            return new OperationDataResult<ContactSelfStatusModel>(true, model);
        }

        var row = (await centralClient.StatusAsync([user.Id], ct))?.FirstOrDefault(r => r.TenantUserId == user.Id);
        if (row == null)
        {
            return new OperationDataResult<ContactSelfStatusModel>(false, ContactReasons.StatusUnavailable, model);
        }

        model.Available = true;
        model.PhoneConfirmed = PhoneConfirmed(row, user.PhoneNumber);
        model.EmailConfirmed = EmailConfirmed(row, user.Email);
        model.SmsPending = row.SmsPending;
        model.EmailPending = row.EmailPending;
        model.Methods = row.Methods ?? new List<string>();
        // Providers can be connected only once the tenant logs in through my.microting.com in Central mode.
        // When the portal does not answer, offer no connect buttons rather than ones that may not work.
        if (identityMode.CurrentValue.ParsedMode == IdentityMode.Central)
        {
            model.EnabledProviders = await centralClient.ProvidersAsync(ct) ?? new List<string>();
        }
        return new OperationDataResult<ContactSelfStatusModel>(true, model);
    }

    public async Task<OperationDataResult<ContactSendResultModel>> SendCodeAsync(int userId, ContactSendModel model,
        CancellationToken ct)
        => await SendCodeAsync(await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, ct), model, ct);

    public async Task<OperationDataResult<ContactConfirmResultModel>> ConfirmAsync(int userId,
        ContactConfirmModel model, CancellationToken ct)
        => await ConfirmAsync(await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, ct), model, ct);

    public async Task<OperationDataResult<ContactSendResultModel>> SendCodeByEmailAsync(ContactAdminSendModel model,
        CancellationToken ct)
        => await SendCodeAsync(await FindByKeyAsync(model?.Email, ct), model, ct);

    public async Task<OperationDataResult<ContactConfirmResultModel>> ConfirmByEmailAsync(
        ContactAdminConfirmModel model, CancellationToken ct)
        => await ConfirmAsync(await FindByKeyAsync(model?.Email, ct), model, ct);

    public async Task<OperationDataResult<List<ContactUserStatusModel>>> GetStatusByEmailsAsync(string[] keys,
        CancellationToken ct)
    {
        var asked = (keys ?? [])
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => (Key: k.Trim(), Resolved: ResolveKey(k)))
            .DistinctBy(k => (k.Resolved.IsEmail, k.Resolved.Value ?? k.Key))
            .ToList();
        var emails = asked.Where(k => k.Resolved.IsEmail).Select(k => k.Resolved.Value!).ToList();
        var phones = asked.Where(k => !k.Resolved.IsEmail && k.Resolved.Value != null)
            .Select(k => k.Resolved.Value!).ToList();
        var found = await dbContext.Users.AsNoTracking()
            .Where(u => emails.Contains(u.NormalizedEmail) || phones.Contains(u.UserName))
            .ToListAsync(ct);
        // An address (or number) two users share names nobody. A user matched by one key may lack the other.
        var byEmail = found.Where(u => u.NormalizedEmail != null).GroupBy(u => u.NormalizedEmail)
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
        var byUserName = found.Where(u => u.UserName != null).GroupBy(u => u.UserName)
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());

        var entries = asked.Select(k =>
        {
            var user = k.Resolved.Value == null ? null
                : (k.Resolved.IsEmail ? byEmail : byUserName).GetValueOrDefault(k.Resolved.Value);
            var row = new ContactUserStatusModel
            {
                Key = k.Key,
                Email = RowEmail(user, k.Key, k.Resolved.IsEmail),
                UserId = user?.Id,
            };
            return (Row: row, User: user);
        }).ToList();
        var rows = entries.Select(e => e.Row).ToList();
        if (!CentralActive)
        {
            return new OperationDataResult<List<ContactUserStatusModel>>(true, rows);
        }

        // Users with a usable central account: not user Id 1, a delegated principal, staff or a placeholder
        // (see EligibleAccountIdAsync), and linked.
        var candidates = entries.Where(e => e.User != null).Select(e => e.User!)
            .Where(u => CentralUserSyncInterceptor.HasCentralIdentity(u, identityMode.CurrentValue))
            .Select(u => u.Id).ToArray();
        var linkedIds = await dbContext.UserLogins
            .Where(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral && candidates.Contains(l.UserId))
            .Where(l => !dbContext.UserLogins.Any(d =>
                d.UserId == l.UserId && d.LoginProvider == ExternalLoginProviders.MyMicrotingDelegated))
            .Select(l => l.UserId)
            .Distinct()
            .OrderBy(id => id)
            .ToArrayAsync(ct);

        // With no linked user there is no portal call: linkage is local data, so notLinked can be true
        // without the portal having answered.
        var byUser = new Dictionary<int, CentralStatusItem>();
        if (linkedIds.Length > 0)
        {
            var status = await centralClient.StatusAsync(linkedIds, ct);
            if (status == null)
            {
                // Not linked is only said when the portal answered: no answer says nothing.
                return new OperationDataResult<List<ContactUserStatusModel>>(false, ContactReasons.StatusUnavailable,
                    rows);
            }

            byUser = status.GroupBy(s => s.TenantUserId).ToDictionary(g => g.Key, g => g.First());
        }

        foreach (var (row, user) in entries.Where(e => e.User != null))
        {
            if (!byUser.TryGetValue(user!.Id, out var central))
            {
                // A linked user the portal returned no row for is unknown, not unlinked.
                row.NotLinked = !linkedIds.Contains(user.Id);
                continue;
            }

            row.Available = true;
            row.Phone = user.PhoneNumber;
            row.PhoneConfirmed = PhoneConfirmed(central, user.PhoneNumber);
            row.EmailConfirmed = EmailConfirmed(central, user.Email);
            row.SmsPending = central.SmsPending;
            row.EmailPending = central.EmailPending;
        }

        return new OperationDataResult<List<ContactUserStatusModel>>(true, rows);
    }

    private async Task<OperationDataResult<ContactSendResultModel>> SendCodeAsync(EformUser? user,
        ContactSendModel? model, CancellationToken ct)
    {
        var accountId = await EligibleAccountIdAsync(user, ct);
        if (accountId == null)
        {
            return SendRefused(ContactReasons.NotLinked);
        }

        var target = Target(user!, model?.Channel, model?.Target);
        if (target == null)
        {
            return SendRefused(ContactReasons.InvalidTarget);
        }

        // my.microting.com sends an e-mail code only to the account's own address: make its copy current
        // first. A sync it refused (e.g. deferred behind a pending mirror) still goes on: the send compares
        // the target with its copy and refuses ContactInvalidTarget when they differ.
        if (model!.Channel == ContactChannels.Email
            && await centralClient.SyncAsync(CentralAwareSignInManager.SyncPayload(user!, accountId), ct)
            == CentralSyncOutcome.Unreachable)
        {
            return SendRefused(ContactReasons.SendFailed);
        }

        var reply = await centralClient.SendContactCodeAsync(user!.Id, model.Channel, target, ct);
        var result = new ContactSendResultModel { Sent = reply.Ok, ResendInSeconds = reply.ResendInSeconds };
        return reply.Ok
            ? new OperationDataResult<ContactSendResultModel>(true, result)
            : new OperationDataResult<ContactSendResultModel>(false, RefusalReason(reply), result);
    }

    private async Task<OperationDataResult<ContactConfirmResultModel>> ConfirmAsync(EformUser? user,
        ContactConfirmModel? model, CancellationToken ct)
    {
        if (await EligibleAccountIdAsync(user, ct) == null)
        {
            return ConfirmRefused(ContactReasons.NotLinked);
        }

        var target = Target(user!, model?.Channel, model?.Target);
        if (target == null)
        {
            return ConfirmRefused(ContactReasons.InvalidTarget);
        }

        var reply = await centralClient.ConfirmContactAsync(user!.Id, model!.Channel, target,
            model.Code?.Trim() ?? "", ct);
        var result = new ContactConfirmResultModel { Confirmed = reply.Ok, TriesLeft = reply.TriesLeft };
        return reply.Ok
            ? new OperationDataResult<ContactConfirmResultModel>(true, result)
            : new OperationDataResult<ContactConfirmResultModel>(false, RefusalReason(reply), result);
    }

    /// <summary>
    /// The target as my.microting.com gets it, or null when it is not acceptable: sms, a number in E.164;
    /// email, the user's own address and no other.
    /// </summary>
    private string? Target(EformUser user, string? channel, string? value)
    {
        if (channel == ContactChannels.Sms)
        {
            return ToE164(value);
        }

        // A phone-only user's e-mail is a placeholder: never a target.
        return channel == ContactChannels.Email && !string.IsNullOrWhiteSpace(value) && !string.IsNullOrWhiteSpace(user.Email)
               && !PhoneOnlyLogin.IsSynthetic(user.Email) && Normalize(value) == Normalize(user.Email)
            ? user.Email
            : null;
    }

    /// <summary>E.164 as my.microting.com stores it: <see cref="PhoneOnlyLogin.ToE164"/>.</summary>
    public static string? ToE164(string? phone) => PhoneOnlyLogin.ToE164(phone);

    /// <summary>Confirmed only for the number the tenant holds now: a ✓ for an old number would mislead.</summary>
    private static bool PhoneConfirmed(CentralStatusItem row, string? localPhone)
        => row.PhoneConfirmed && row.Phone != null && row.Phone == ToE164(localPhone);

    private bool EmailConfirmed(CentralStatusItem row, string? localEmail)
        => row.EmailConfirmed && !string.IsNullOrWhiteSpace(row.Email) && !string.IsNullOrWhiteSpace(localEmail)
           && Normalize(row.Email) == Normalize(localEmail);

    private string Normalize(string email) => userManager.NormalizeEmail(email.Trim());

    /// <summary>
    /// A key with '@' is an e-mail (value: its normalised form); one without is a phone (value: E.164, a phone-only
    /// user's login name, or null when it is not a number).
    /// </summary>
    private (bool IsEmail, string? Value) ResolveKey(string key)
    {
        key = key.Trim();
        return key.Contains('@') ? (true, Normalize(key)) : (false, PhoneOnlyLogin.ToE164(key));
    }

    /// <summary>The row's e-mail: the user's own (blank for a phone-only user), else the asked e-mail, else empty.</summary>
    private static string RowEmail(EformUser? user, string key, bool isEmailKey)
        => user != null ? DisplayEmail(user.Email) ?? "" : isEmailKey ? key : "";

    /// <summary>A phone-only user has no e-mail to show: its address is a placeholder.</summary>
    private static string? DisplayEmail(string? email) => PhoneOnlyLogin.IsSynthetic(email) ? "" : email;

    /// <summary>
    /// The one user with this key; null when none or more than one has it. A key without '@' is a phone,
    /// matched on the login name (a phone-only user's UserName is its E.164 number).
    /// </summary>
    private async Task<EformUser?> FindByKeyAsync(string? key, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var (isEmail, value) = ResolveKey(key);
        if (value == null)
        {
            return null;
        }

        var matches = await (isEmail
                ? dbContext.Users.Where(u => u.NormalizedEmail == value)
                : dbContext.Users.Where(u => u.UserName == value))
            .Take(2).ToListAsync(ct);
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>
    /// The user's my.microting.com/central account id, or null when nothing is available: Local mode, no
    /// user, no link, user Id 1 or a delegated principal (the latter two whatever links they have, as
    /// CentralMirrorService refuses them).
    /// </summary>
    private async Task<string?> EligibleAccountIdAsync(EformUser? user, CancellationToken ct)
    {
        if (user == null || !CentralActive || !CentralUserSyncInterceptor.HasCentralIdentity(user, identityMode.CurrentValue)
            || await userManager.IsDelegatedPrincipalAsync(user))
        {
            return null;
        }

        return await dbContext.UserLogins
            .Where(l => l.UserId == user.Id && l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral)
            .Select(l => l.ProviderKey)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>The portal's reason; an unanswered call, or a refusal without a reason, is a failed send.</summary>
    private static string RefusalReason(CentralContactReply reply)
        => reply.Answered && !string.IsNullOrWhiteSpace(reply.Reason) ? reply.Reason : ContactReasons.SendFailed;

    private static OperationDataResult<ContactSendResultModel> SendRefused(string reason)
        => new(false, reason, new ContactSendResultModel());

    private static OperationDataResult<ContactConfirmResultModel> ConfirmRefused(string reason)
        => new(false, reason, new ContactConfirmResultModel());
}
