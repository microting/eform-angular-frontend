using System;
using System.Collections.Generic;
using System.Globalization;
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
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Services.CentralLogin;

/// <summary>
/// Accepts changes mirrored back from my.microting.com (central-login spec §13.6): a password
/// changed or reset there is written here before the portal reports success, so the tenant's
/// copy is current when my.microting.com cannot be reached.
///
/// The hash and stamp are stored exactly as given (no rehash, no stamp rotation), inside
/// <see cref="CentralMirrorScope"/> so the sync interceptor does not push them back.
///
/// This file is on NoRuntimeBindingSourceTests' link-API allowlist: a mirror is matched only
/// on (my.microting.com/central, accountId), never on email, and it never signs anyone in.
/// </summary>
public sealed class CentralMirrorService(
    UserManager<EformUser> userManager,
    BaseDbContext dbContext,
    ICentralIdentityClient centralClient,
    IPhoneOnlyWorkerSync workerSync,
    ILogger<CentralMirrorService> logger) : ICentralMirrorService
{
    /// <summary>The one refusal, whatever the cause.</summary>
    public static readonly string RefusedMessage = "CentralMirrorRefused";

    /// <summary>
    /// The success message when everything was applied except a user name another tenant user holds.
    /// The portal reads only <c>success</c>, so the message is informational.
    /// </summary>
    public static readonly string UserNameKeptMessage = "CentralMirrorUserNameKept";

    public async Task<OperationResult> ApplyMirrorAsync(CentralMirrorPayload payload)
    {
        // Id 1 is the installation's own first admin: it has no central account, and
        // my.microting.com never writes to it. A blank account id would match no link anyway.
        if (payload == null || payload.TenantUserId <= 1 || string.IsNullOrWhiteSpace(payload.AccountId))
        {
            return Refused(payload?.TenantUserId ?? 0);
        }

        var user = await userManager.FindByIdAsync(payload.TenantUserId.ToString(CultureInfo.InvariantCulture));
        if (user == null || await userManager.IsDelegatedPrincipalAsync(user))
        {
            return Refused(payload.TenantUserId);
        }

        var accountId = (await userManager.GetLoginsAsync(user))
            .FirstOrDefault(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral)
            ?.ProviderKey;
        if (accountId != payload.AccountId)
        {
            return Refused(payload.TenantUserId);
        }

        // A phone-only login (UserName = E.164, synthetic e-mail) follows the portal's phone / e-mail.
        var phoneOnlyUserName = PhoneOnlyLogin.IsSynthetic(user.Email) ? user.UserName : null;
        var (userNameToApply, emailToApply) = LoginShape(user, payload);

        // A user name another tenant user already holds is not applied (the old one is kept); the rest is.
        // Refusing it all would only be undone by the next sync, which pushes the tenant's values back.
        var requestedUserName = userNameToApply;
        if (userNameToApply != null)
        {
            var holder = await userManager.FindByNameAsync(userNameToApply);
            if (holder != null && holder.Id != user.Id)
            {
                userNameToApply = null;
                // The e-mail that goes with a login that is not applied stays too.
                emailToApply = PhoneOnlyLogin.IsSynthetic(user.Email) ? null : emailToApply;
                logger.LogWarning(
                    "Central mirror for user {UserId}: user name kept, another user {HolderId} already holds the new one",
                    user.Id, holder.Id);
            }
        }

        var userNameKept = requestedUserName != null && userNameToApply == null;
        Apply(user, payload, userNameToApply, emailToApply);
        IdentityResult result;
        using (CentralMirrorScope.Enter())
        {
            result = await userManager.UpdateAsync(user);
        }

        if (!result.Succeeded)
        {
            logger.LogWarning("Central mirror for user {UserId} was not stored: {Codes}", user.Id,
                string.Join(",", result.Errors.Select(e => e.Code)));
            return Refused(user.Id);
        }

        logger.LogInformation("Central mirror applied to user {UserId}", user.Id);
        if (phoneOnlyUserName != null && userNameToApply != null && userNameToApply != phoneOnlyUserName)
        {
            await FollowWorkerAsync(user, phoneOnlyUserName);
        }

        return userNameKept ? new OperationResult(true, UserNameKeptMessage) : new OperationResult(true);
    }

    public async Task<OperationDataResult<List<CentralStatusItem>>> GetStatusAsync(int[]? tenantUserIds,
        CancellationToken ct)
    {
        var linked = dbContext.UserLogins
            .Where(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral);
        if (tenantUserIds != null)
        {
            linked = linked.Where(l => tenantUserIds.Contains(l.UserId));
        }

        var userIds = await linked
            .Select(l => l.UserId)
            .Distinct()
            .OrderBy(id => id)
            .ToArrayAsync(ct);
        if (userIds.Length == 0)
        {
            return new OperationDataResult<List<CentralStatusItem>>(true, new List<CentralStatusItem>());
        }

        var status = await centralClient.StatusAsync(userIds, ct);
        return status == null
            ? new OperationDataResult<List<CentralStatusItem>>(false, "CentralStatusUnavailable")
            : new OperationDataResult<List<CentralStatusItem>>(true, status.ToList());
    }

    /// <summary>
    /// The login user name and e-mail to apply (null: keep). Normal users take the payload's as given.
    /// A phone-only user keeps the phone-only shape while the portal changes its phone (UserName and
    /// synthetic e-mail follow the new number), and moves to the e-mail shape (Email = UserName =
    /// address, phone kept) when the portal now holds a real address. A blank portal e-mail is no change.
    /// </summary>
    private static (string? UserName, string? Email) LoginShape(EformUser user, CentralMirrorPayload payload)
    {
        if (!PhoneOnlyLogin.IsSynthetic(user.Email))
        {
            return (payload.UserName, payload.Email);
        }

        if (!string.IsNullOrWhiteSpace(payload.Email) && !PhoneOnlyLogin.IsSynthetic(payload.Email))
        {
            return (payload.Email, payload.Email);
        }

        // A cleared (or unusable) portal phone keeps the login on the old number: the user has no other login.
        var e164 = PhoneOnlyLogin.ToE164(payload.PhoneNumber);
        return e164 == null ? (null, null) : (e164, PhoneOnlyLogin.SyntheticEmail(e164));
    }

    /// <summary>
    /// The SDK worker of a phone-only login follows the login's new number or e-mail, so BackendConfiguration
    /// still finds that login from the worker. The login is already stored: a failure here is logged, not returned.
    /// </summary>
    private async Task FollowWorkerAsync(EformUser user, string oldE164)
    {
        try
        {
            if (PhoneOnlyLogin.IsSynthetic(user.Email))
            {
                await workerSync.PhoneChangedAsync(user.Id, oldE164, user.UserName!);
            }
            else
            {
                await workerSync.EmailAddedAsync(user.Id, oldE164, user.Email!);
            }
        }
        catch (Exception e)
        {
            logger.LogWarning("Central mirror for user {UserId}: the worker was not updated ({ErrorType})",
                user.Id, e.GetType().Name);
        }
    }

    /// <summary>Provided fields only; null leaves the tenant's value as it is. <paramref name="userName"/> replaces the payload's (null: keep).</summary>
    private static void Apply(EformUser user, CentralMirrorPayload payload, string? userName, string? email)
    {
        if (payload.PasswordHash != null)
        {
            user.PasswordHash = payload.PasswordHash;
        }
        if (payload.SecurityStamp != null)
        {
            user.SecurityStamp = payload.SecurityStamp;
        }
        if (email != null)
        {
            user.Email = email;
        }
        if (userName != null)
        {
            // UserManager.UpdateAsync refreshes NormalizedUserName (and re-validates uniqueness).
            user.UserName = userName;
        }
        if (payload.PhoneNumber != null)
        {
            user.PhoneNumber = payload.PhoneNumber;
        }
        if (payload.FirstName != null)
        {
            user.FirstName = payload.FirstName;
        }
        if (payload.LastName != null)
        {
            user.LastName = payload.LastName;
        }
        if (payload.TwoFactorEnabled != null)
        {
            // Both flags: the tenant counts either as "on" (CentralAwareSignInManager.TwoFactorOn),
            // so clearing only one would push "on" back at the next sync.
            user.TwoFactorEnabled = payload.TwoFactorEnabled.Value;
            user.IsGoogleAuthenticatorEnabled = payload.TwoFactorEnabled.Value;
        }
        if (payload.AuthenticatorSecret != null)
        {
            user.GoogleAuthenticatorSecretKey = payload.AuthenticatorSecret;
        }
    }

    private OperationResult Refused(int userId)
    {
        logger.LogWarning("Central mirror refused for user {UserId}", userId);
        return new OperationResult(false, RefusedMessage);
    }
}
