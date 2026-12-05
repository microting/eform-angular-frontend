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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Services.CentralLogin;

/// <summary>
/// Phone and e-mail confirmation, done by my.microting.com (POST /contact/send-code, /contact/confirm).
///
/// my.microting.com sends a code only to the account's own number or address, so before a send the
/// tenant makes its copy current: an SMS number is normalised to E.164 (8 digits alone are Danish) and
/// stored on the user, an e-mail must be the user's own, and then the user is pushed (POST /sync)
/// before the send. The phone is stored inside <see cref="CentralMirrorScope"/> so the sync interceptor
/// does not push it a second time; the explicit push also covers a value an earlier push missed.
///
/// The central account is found by the my.microting.com/central link row, as the central-status
/// passthrough does. This never signs anyone in and never sets a credential.
/// </summary>
public sealed class ContactVerificationService(
    UserManager<EformUser> userManager,
    BaseDbContext dbContext,
    ICentralIdentityClient centralClient,
    IOptionsMonitor<IdentityModeOptions> identityMode,
    ILogger<ContactVerificationService> logger) : IContactVerificationService
{
    private bool CentralActive => identityMode.CurrentValue.ParsedMode != IdentityMode.Local;

    public async Task<OperationDataResult<ContactSelfStatusModel>> GetStatusAsync(int userId, CancellationToken ct)
    {
        var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        var model = new ContactSelfStatusModel { Phone = user?.PhoneNumber, Email = user?.Email };
        if (user == null || !CentralActive || await AccountIdAsync(user.Id, ct) == null)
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
        model.Methods = row.Methods ?? new List<string>();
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
        => await SendCodeAsync(await FindByEmailAsync(model?.Email, ct), model, ct);

    public async Task<OperationDataResult<ContactConfirmResultModel>> ConfirmByEmailAsync(
        ContactAdminConfirmModel model, CancellationToken ct)
        => await ConfirmAsync(await FindByEmailAsync(model?.Email, ct), model, ct);

    public async Task<OperationDataResult<List<ContactUserStatusModel>>> GetStatusByEmailsAsync(string[] emails,
        CancellationToken ct)
    {
        var asked = (emails ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .DistinctBy(Normalize)
            .ToList();
        var normalized = asked.Select(Normalize).ToList();
        var users = (await dbContext.Users.AsNoTracking()
                .Where(u => normalized.Contains(u.NormalizedEmail))
                .Select(u => new { u.Id, u.NormalizedEmail, u.Email, u.PhoneNumber })
                .ToListAsync(ct))
            // An address two users share names nobody.
            .GroupBy(u => u.NormalizedEmail)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());

        var rows = asked.Select(email => new ContactUserStatusModel
        {
            Email = email,
            UserId = users.TryGetValue(Normalize(email), out var u) ? u.Id : null,
        }).ToList();
        if (!CentralActive)
        {
            return new OperationDataResult<List<ContactUserStatusModel>>(true, rows);
        }

        var userIds = users.Values.Select(x => x.Id).ToArray();
        var linkedIds = await dbContext.UserLogins
            .Where(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral && userIds.Contains(l.UserId))
            .Select(l => l.UserId)
            .Distinct()
            .OrderBy(id => id)
            .ToArrayAsync(ct);
        if (linkedIds.Length == 0)
        {
            return new OperationDataResult<List<ContactUserStatusModel>>(true, rows);
        }

        var status = await centralClient.StatusAsync(linkedIds, ct);
        if (status == null)
        {
            return new OperationDataResult<List<ContactUserStatusModel>>(false, ContactReasons.StatusUnavailable,
                rows);
        }

        var byUser = status.GroupBy(s => s.TenantUserId).ToDictionary(g => g.Key, g => g.First());
        foreach (var row in rows)
        {
            if (row.UserId is not { } id || !byUser.TryGetValue(id, out var central))
            {
                continue;
            }

            var user = users[Normalize(row.Email)];
            row.Available = true;
            row.Phone = user.PhoneNumber;
            row.PhoneConfirmed = PhoneConfirmed(central, user.PhoneNumber);
            row.EmailConfirmed = EmailConfirmed(central, user.Email);
        }

        return new OperationDataResult<List<ContactUserStatusModel>>(true, rows);
    }

    private async Task<OperationDataResult<ContactSendResultModel>> SendCodeAsync(EformUser? user,
        ContactSendModel? model, CancellationToken ct)
    {
        var accountId = user == null || !CentralActive ? null : await AccountIdAsync(user.Id, ct);
        if (accountId == null)
        {
            return SendRefused(ContactReasons.NotLinked);
        }

        var target = Target(user!, model?.Channel, model?.Target);
        if (target == null)
        {
            return SendRefused(ContactReasons.InvalidTarget);
        }

        if (model!.Channel == ContactChannels.Sms && user!.PhoneNumber != target)
        {
            user.PhoneNumber = target;
            IdentityResult saved;
            // Pushed explicitly below; the interceptor would push the same thing first.
            using (CentralMirrorScope.Enter())
            {
                saved = await userManager.UpdateAsync(user);
            }

            if (!saved.Succeeded)
            {
                logger.LogWarning("Contact send for user {UserId}: the number was not stored: {Codes}", user.Id,
                    string.Join(",", saved.Errors.Select(e => e.Code)));
                return SendRefused(ContactReasons.SendFailed);
            }
        }

        // my.microting.com sends only to the account's own number or address: make its copy current first.
        // A sync it refused (e.g. deferred behind a pending mirror) still goes on: the send decides.
        var synced = await centralClient.SyncAsync(CentralAwareSignInManager.SyncPayload(user!, accountId), ct);
        if (synced == CentralSyncOutcome.Unreachable)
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
        var accountId = user == null || !CentralActive ? null : await AccountIdAsync(user.Id, ct);
        if (accountId == null)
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
    private string? Target(EformUser user, string? channel, string? target) => channel switch
    {
        ContactChannels.Sms => ToE164(target),
        ContactChannels.Email when !string.IsNullOrWhiteSpace(target) && !string.IsNullOrWhiteSpace(user.Email)
                                   && Normalize(target) == Normalize(user.Email) => user.Email,
        _ => null,
    };

    /// <summary>
    /// E.164 as my.microting.com stores it (CentralAccountService.ToE164), and 8 digits alone are a Danish
    /// number (+45). Spaces and dashes are dropped, a leading 00 is +. Null when it is not a number.
    /// </summary>
    public static string? ToE164(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var compact = new string(phone.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
        if (compact.StartsWith("00", StringComparison.Ordinal))
        {
            compact = "+" + compact[2..];
        }
        else if (compact.Length == 8 && compact.All(char.IsAsciiDigit))
        {
            compact = "+45" + compact;
        }

        return compact.Length is >= 8 and <= 16 && compact[0] == '+' && compact[1] != '0' &&
               compact.Skip(1).All(char.IsAsciiDigit)
            ? compact
            : null;
    }

    /// <summary>Confirmed only for the number the tenant holds now: a ✓ for an old number would mislead.</summary>
    private static bool PhoneConfirmed(CentralStatusItem row, string? localPhone)
        => row.PhoneConfirmed && row.Phone != null && row.Phone == ToE164(localPhone);

    private bool EmailConfirmed(CentralStatusItem row, string? localEmail)
        => row.EmailConfirmed && !string.IsNullOrWhiteSpace(row.Email) && !string.IsNullOrWhiteSpace(localEmail)
           && Normalize(row.Email) == Normalize(localEmail);

    private string Normalize(string email) => userManager.NormalizeEmail(email.Trim());

    /// <summary>The one user with this address; null when none or more than one has it.</summary>
    private async Task<EformUser?> FindByEmailAsync(string? email, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var normalized = Normalize(email);
        var matches = await dbContext.Users.Where(u => u.NormalizedEmail == normalized).Take(2).ToListAsync(ct);
        return matches.Count == 1 ? matches[0] : null;
    }

    private async Task<string?> AccountIdAsync(int userId, CancellationToken ct)
        => await dbContext.UserLogins
            .Where(l => l.UserId == userId && l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral)
            .Select(l => l.ProviderKey)
            .FirstOrDefaultAsync(ct);

    /// <summary>The portal's reason; an unanswered call, or a refusal without a reason, is a failed send.</summary>
    private static string RefusalReason(CentralContactReply reply)
        => reply.Answered && !string.IsNullOrWhiteSpace(reply.Reason) ? reply.Reason : ContactReasons.SendFailed;

    private static OperationDataResult<ContactSendResultModel> SendRefused(string reason)
        => new(false, reason, new ContactSendResultModel());

    private static OperationDataResult<ContactConfirmResultModel> ConfirmRefused(string reason)
        => new(false, reason, new ContactConfirmResultModel());
}
