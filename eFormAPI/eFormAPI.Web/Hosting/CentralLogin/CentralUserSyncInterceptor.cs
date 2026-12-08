using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.Security;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;

namespace eFormAPI.Web.Hosting.CentralLogin;

/// <summary>
/// Tenant → my.microting.com sync (central-login spec §13.5, §13.12), on every BaseDbContext
/// save, so every write path is covered (ChangePassword, ResetPassword, ReplacePasswordAsync,
/// AdminService, BackendConfiguration) without touching any of them.
///
/// In Shadow or Central mode, after the save:
/// - a user WITH a my.microting.com/central link whose watched columns changed is pushed
///   (<c>POST /sync</c>, the hash, never a plaintext password);
/// - a user WITHOUT one that was added, or whose watched columns (or IsActive) changed, that is
///   active, has an email or phone, and is not user Id 1, a placeholder or staff address, a
///   delegated principal or the service account, gets a central account (<c>POST /accounts</c>)
///   and the link (<c>AddLoginAsync</c>, no stamp change).
///
/// The work runs after the save, awaited (the client's 3 s timeout bounds it), in a fresh DI
/// scope with its own context: the saving context is never re-entered. A failure is logged by
/// user id only and never fails the save. A push that did not land is healed by the next
/// change to a watched column of that user, by <see cref="CentralReconcileService"/> (every
/// linked user, at startup and every 6 h), and, for a password the central copy holds an older
/// stamp for, by the stale answer at the next login (§13.6: the local hash decides and is pushed
/// again). An account that was not created is retried on the user's next change or by the
/// nightly import; the import never overwrites a central copy, so it heals no stale one. After
/// the first unanswered call (a refused account, 409 or 422, is an answer), the remaining users of that
/// save are skipped (logged by id) rather than each waiting out the timeout. Nothing happens while
/// <see cref="CentralMirrorScope"/> is active, so a mirror from central is not echoed back.
///
/// A save inside an explicit transaction is skipped (its "after the save" is not after the
/// commit, and the fresh scope would wait on its row locks); no host path saves users that way.
///
/// This file is on NoRuntimeBindingSourceTests' link-API allowlist: it reads links to tell
/// linked from unlinked users, and creates the central link. It is never on the login path.
/// </summary>
public sealed class CentralUserSyncInterceptor(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<IdentityModeOptions> identityMode,
    ILogger<CentralUserSyncInterceptor> logger) : SaveChangesInterceptor
{
    /// <summary>A change here is pushed for a linked user, and can give an unlinked user an account.</summary>
    private static readonly string[] SyncedColumns =
    [
        nameof(EformUser.PasswordHash), nameof(EformUser.SecurityStamp), nameof(EformUser.Email),
        nameof(EformUser.UserName), nameof(EformUser.PhoneNumber), nameof(EformUser.FirstName),
        nameof(EformUser.LastName), nameof(EformUser.GoogleAuthenticatorSecretKey), nameof(EformUser.TwoFactorEnabled),
        nameof(EformUser.IsGoogleAuthenticatorEnabled),
    ];

    /// <summary>Synthetic addresses that are not a person's: never given a central account.</summary>
    private static readonly string[] PlaceholderSuffixes = ["@microting.invalid", "@invalid.invalid", "delegated.invalid"];

    /// <summary>A user captured before a save; <paramref name="Synced"/>: a synced column changed (or it was added).</summary>
    private sealed record Captured(EformUser User, bool Synced);

    /// <summary>Users captured before a save, per context (contexts are pooled; entries are removed after every save).</summary>
    private readonly ConditionalWeakTable<DbContext, List<Captured>> _pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        // A synchronous save blocks its caller anyway; ASP.NET Core has no synchronization context to deadlock on.
        PushAsync(eventData.Context).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken)
    {
        await PushAsync(eventData.Context);
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Forget(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData,
        CancellationToken cancellationToken) => ForgetAsync(eventData.Context);

    public override void SaveChangesCanceled(DbContextEventData eventData) => Forget(eventData.Context);

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData,
        CancellationToken cancellationToken) => ForgetAsync(eventData.Context);

    private Task ForgetAsync(DbContext context)
    {
        Forget(context);
        return Task.CompletedTask;
    }

    private void Forget(DbContext context)
    {
        if (context != null)
        {
            _pending.Remove(context);
        }
    }

    /// <summary>Before the save: original values are still known, and Added users not yet Unchanged.</summary>
    private void Capture(DbContext context)
    {
        if (context == null)
        {
            return;
        }

        _pending.Remove(context);
        if (identityMode.CurrentValue.ParsedMode == IdentityMode.Local || CentralMirrorScope.IsActive)
        {
            return;
        }

        var users = new List<Captured>();
        foreach (var entry in context.ChangeTracker.Entries<EformUser>())
        {
            if (entry.State == EntityState.Added)
            {
                users.Add(new Captured(entry.Entity, true));
            }
            else if (entry.State == EntityState.Modified)
            {
                // IsActive matters only to account creation: a reactivated unlinked user gets one.
                var synced = SyncedColumns.Any(column => ValueChanged(entry, column));
                if (synced || ValueChanged(entry, nameof(EformUser.IsActive)))
                {
                    users.Add(new Captured(entry.Entity, synced));
                }
            }
        }

        if (users.Count > 0)
        {
            _pending.AddOrUpdate(context, users);
        }
    }

    /// <summary>
    /// A real value change, not IsModified: UserStore.UpdateAsync marks every column modified
    /// on every write (a login-counter reset included), which must not cause a push.
    /// </summary>
    private static bool ValueChanged(EntityEntry<EformUser> entry, string column)
    {
        var property = entry.Property(column);
        return property.IsModified && !Equals(property.OriginalValue, property.CurrentValue);
    }

    private async Task PushAsync(DbContext context)
    {
        if (context == null || !_pending.TryGetValue(context, out var users))
        {
            return;
        }

        _pending.Remove(context);
        if (context.Database.CurrentTransaction != null)
        {
            logger.LogInformation("Central sync skipped for users {UserIds}: saved inside a transaction",
                string.Join(",", users.Select(u => u.User.Id)));
            return;
        }

        for (var i = 0; i < users.Count; i++)
        {
            bool answered;
            try
            {
                answered = await PushUserAsync(context, users[i]);
            }
            catch (Exception e)
            {
                logger.LogWarning("Central sync for user {UserId} failed: {Error}", users[i].User.Id, e.GetType().Name);
                answered = false;
            }

            if (!answered && i + 1 < users.Count)
            {
                logger.LogWarning("Central sync skipped for users {UserIds}: my.microting.com did not answer",
                    string.Join(",", users.Skip(i + 1).Select(u => u.User.Id)));
                return;
            }
        }
    }

    /// <returns>False when my.microting.com did not answer; a refused account (409, 422) still counts as an answer.</returns>
    private async Task<bool> PushUserAsync(DbContext savingContext, Captured captured)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<EformUser>>();
        var client = scope.ServiceProvider.GetRequiredService<ICentralIdentityClient>();

        // The committed row, read through the fresh scope's own context.
        var user = await userManager.FindByIdAsync(captured.User.Id.ToString(CultureInfo.InvariantCulture));
        if (user == null)
        {
            return true;
        }

        var committedConcurrencyStamp = user.ConcurrencyStamp;
        var accountId = (await userManager.GetLoginsAsync(user))
            .FirstOrDefault(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral)
            ?.ProviderKey;
        if (accountId != null)
        {
            if (!captured.Synced)
            {
                return true;
            }

            var outcome = await client.SyncAsync(CentralAwareSignInManager.SyncPayload(user, accountId),
                CancellationToken.None);
            if (outcome == CentralSyncOutcome.Accepted)
            {
                return true;
            }

            logger.LogWarning("Central sync for user {UserId} was not accepted: {Outcome}", user.Id, outcome);
            return outcome != CentralSyncOutcome.Unreachable;
        }

        if (!IsEligible(user, identityMode.CurrentValue) || await userManager.IsDelegatedPrincipalAsync(user))
        {
            return true;
        }

        var created = await client.CreateAccountAsync(CreateAccountPayload(user), CancellationToken.None);
        var createdAccountId = created.AccountId;
        if (string.IsNullOrWhiteSpace(createdAccountId))
        {
            logger.LogWarning("Central account for user {UserId} was not created; retried on the next change", user.Id);
            // A refusal (409, 422) concerns this user only: the rest of the save still goes through.
            return created.Answered;
        }

        var linked = await userManager.AddLoginAsync(user, new UserLoginInfo(
            ExternalLoginProviders.MyMicrotingCentral, createdAccountId, ExternalLoginProviders.MyMicrotingCentral));
        if (!linked.Succeeded)
        {
            logger.LogWarning("Central link for user {UserId} was not added: {Codes}", user.Id,
                string.Join(",", linked.Errors.Select(e => e.Code)));
            return true;
        }

        AdoptConcurrencyStamp(savingContext, captured.User, committedConcurrencyStamp, user.ConcurrencyStamp);
        return true;
    }

    /// <summary>
    /// AddLoginAsync's own update rotated the row's ConcurrencyStamp. The caller still holds the
    /// user tracked in the saving context (BackendConfiguration calls AddToRoleAsync next), so
    /// that copy takes the new value as both original and current, or its next UpdateAsync would
    /// fail with ConcurrencyFailure. Only when the tracked copy was current (its original stamp is
    /// the committed one this push read): a write by someone else in between still surfaces as a
    /// genuine concurrency failure. Tracking state only; the saving context is not saved.
    /// </summary>
    private static void AdoptConcurrencyStamp(DbContext savingContext, EformUser saved, string committedStamp,
        string rotatedStamp)
    {
        var entry = savingContext.Entry(saved);
        if (entry.State != EntityState.Unchanged)
        {
            return;
        }

        var property = entry.Property(u => u.ConcurrencyStamp);
        if (property.OriginalValue != committedStamp)
        {
            return;
        }

        property.OriginalValue = rotatedStamp;
        property.CurrentValue = rotatedStamp;
        property.IsModified = false;
    }

    /// <summary>Active and <see cref="HasCentralIdentity"/>: the users that get a central account on save.</summary>
    private static bool IsEligible(EformUser user, IdentityModeOptions options)
        => user.IsActive && HasCentralIdentity(user, options);

    /// <summary>
    /// The user could have a central account whether or not it is active: not user Id 1 (the installation's
    /// own first admin; mirrors to it are refused), has an e-mail or phone, and is not a placeholder, staff
    /// address or the service account. Delegated principals are a separate check (they need the user manager).
    /// </summary>
    public static bool HasCentralIdentity(EformUser user, IdentityModeOptions options)
    {
        if (user.Id <= 1)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(user.Email) && string.IsNullOrWhiteSpace(user.PhoneNumber))
        {
            return false;
        }

        if (IsPlaceholder(user.Email) || IsPlaceholder(user.UserName) || IsStaff(user.Email, options.StaffEmailDomains))
        {
            return false;
        }

        var serviceAccount = options.ServiceAccountUserName;
        return string.IsNullOrWhiteSpace(serviceAccount)
               || !string.Equals(user.UserName, serviceAccount.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPlaceholder(string value)
        => !string.IsNullOrEmpty(value)
           && PlaceholderSuffixes.Any(suffix => value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

    /// <summary>The address's domain is a staff domain or a subdomain of one.</summary>
    private static bool IsStaff(string email, string[] staffDomains)
    {
        var at = email?.LastIndexOf('@') ?? -1;
        if (at < 0 || staffDomains == null)
        {
            return false;
        }

        var domain = email![(at + 1)..].Trim();
        return staffDomains
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => d.Trim().TrimStart('@'))
            .Any(d => domain.Equals(d, StringComparison.OrdinalIgnoreCase)
                      || domain.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));
    }

    private static CentralCreateAccountPayload CreateAccountPayload(EformUser user) => new()
    {
        TenantUserId = user.Id,
        // A phone-only user has no e-mail: the synthetic address never leaves the tenant.
        Email = PhoneOnlyLogin.IsSynthetic(user.Email) ? null : user.Email,
        UserName = user.UserName ?? "",
        PhoneNumber = user.PhoneNumber,
        PasswordHash = user.PasswordHash,
        SecurityStamp = user.SecurityStamp ?? "",
        EmailConfirmed = user.EmailConfirmed,
        TwoFactorEnabled = CentralAwareSignInManager.TwoFactorOn(user),
        AuthenticatorSecret = user.GoogleAuthenticatorSecretKey,
        FirstName = user.FirstName,
        LastName = user.LastName,
    };
}

/// <summary>Attaches <see cref="CentralUserSyncInterceptor"/> to a BaseDbContext's options.</summary>
public static class CentralSyncDbContextOptionsExtensions
{
    public static DbContextOptionsBuilder WithCentralSync(this DbContextOptionsBuilder options, IServiceProvider services)
        => options.AddInterceptors(services.GetRequiredService<CentralUserSyncInterceptor>());
}
