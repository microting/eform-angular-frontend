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
    ILogger<CentralMirrorService> logger) : ICentralMirrorService
{
    /// <summary>The one refusal, whatever the cause.</summary>
    public static readonly string RefusedMessage = "CentralMirrorRefused";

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

        // A user name another tenant user already holds is refused like every other mirror refusal.
        if (payload.UserName != null)
        {
            var holder = await userManager.FindByNameAsync(payload.UserName);
            if (holder != null && holder.Id != user.Id)
            {
                return Refused(payload.TenantUserId);
            }
        }

        Apply(user, payload);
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
        return new OperationResult(true);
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

    /// <summary>Provided fields only; null leaves the tenant's value as it is.</summary>
    private static void Apply(EformUser user, CentralMirrorPayload payload)
    {
        if (payload.PasswordHash != null)
        {
            user.PasswordHash = payload.PasswordHash;
        }
        if (payload.SecurityStamp != null)
        {
            user.SecurityStamp = payload.SecurityStamp;
        }
        if (payload.Email != null)
        {
            user.Email = payload.Email;
        }
        if (payload.UserName != null)
        {
            // UserManager.UpdateAsync refreshes NormalizedUserName (and re-validates uniqueness).
            user.UserName = payload.UserName;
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
