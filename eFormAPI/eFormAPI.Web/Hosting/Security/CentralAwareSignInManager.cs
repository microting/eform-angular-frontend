using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;

namespace eFormAPI.Web.Hosting.Security;

/// <summary>
/// The single password-check hook of central login (spec §8.3, §13.2). Every password
/// login (REST, host gRPC, google-auth-key) ends in <see cref="CheckPasswordSignInAsync"/>;
/// this decides per tenant mode whether the local hash or my.microting.com decides.
///
/// - Local mode, or a user with no <c>my.microting.com/central</c> link: the stock check,
///   unchanged. Service accounts and unlinked users therefore never reach the portal.
/// - Shadow: the local hash decides; the central verify runs afterwards in the background
///   and only the agreement is counted.
/// - Central: my.microting.com decides. The local hash is used only when it cannot be
///   reached (§8.5) or when it reports its copy as stale (§13.6), never on a refusal.
///
/// Lockout stays local in every mode. Nothing secret is logged: user id only.
/// </summary>
public class CentralAwareSignInManager(
    UserManager<EformUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<EformUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<EformUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<EformUser> confirmation,
    IOptionsMonitor<IdentityModeOptions> identityMode,
    ICentralIdentityClient centralClient,
    IServiceScopeFactory scopeFactory)
    : SignInManager<EformUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes,
        confirmation)
{
    /// <summary>
    /// Sent by the login page's HTTP interceptor on the password endpoints while the page was opened with
    /// <c>?local=1</c> (spec §8.7). Only a signal for the audit log below: it grants nothing and changes no decision.
    /// </summary>
    public static readonly string LocalLoginHeader = "X-Local-Login";

    public override async Task<SignInResult> CheckPasswordSignInAsync(EformUser user, string password,
        bool lockoutOnFailure)
    {
        var result = await CheckPasswordCoreAsync(user, password, lockoutOnFailure);
        if (result.Succeeded && identityMode.CurrentValue.ParsedMode == IdentityMode.Central && UsedLocalEscapeHatch())
        {
            // §8.7 audit: the break-glass form bypasses the portal redirect, so its use must be visible. Id only.
            Logger.LogWarning("Central mode sign-in through the local escape hatch (?local=1) for user {UserId}",
                user.Id);
        }

        return result;
    }

    private bool UsedLocalEscapeHatch()
        => contextAccessor.HttpContext?.Request.Headers[LocalLoginHeader].ToString() == "1";

    private async Task<SignInResult> CheckPasswordCoreAsync(EformUser user, string password, bool lockoutOnFailure)
    {
        var mode = identityMode.CurrentValue.ParsedMode;
        if (mode == IdentityMode.Local)
        {
            return await base.CheckPasswordSignInAsync(user, password, lockoutOnFailure);
        }

        var accountId = await CentralAccountIdAsync(user);
        if (accountId == null)
        {
            return await base.CheckPasswordSignInAsync(user, password, lockoutOnFailure);
        }

        return mode == IdentityMode.Shadow
            ? await ShadowAsync(user, accountId, password, lockoutOnFailure)
            : await CentralAsync(user, accountId, password, lockoutOnFailure);
    }

    private async Task<string> CentralAccountIdAsync(EformUser user)
        => (await UserManager.GetLoginsAsync(user))
            .FirstOrDefault(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral)
            ?.ProviderKey;

    private async Task<SignInResult> ShadowAsync(EformUser user, string accountId, string password,
        bool lockoutOnFailure)
    {
        var result = await base.CheckPasswordSignInAsync(user, password, lockoutOnFailure);

        // Locked out or not allowed: either the password was not compared, or this attempt
        // tripped the lockout; neither is a clean comparison worth measuring.
        if (result.IsLockedOut || result.IsNotAllowed)
        {
            return result;
        }

        var userId = user.Id;
        var stamp = user.SecurityStamp ?? "";
        var payload = SyncPayload(user, accountId);
        var localOk = result.Succeeded;
        RunInBackground("shadow verify", userId, async client =>
        {
            var outcome = await VerifySafelyAsync(client, userId, accountId, password, stamp, Logger);
            var shadow = ShadowResult(outcome, localOk);
            CentralLoginMetrics.Shadow.Add(1, new KeyValuePair<string, object>("result", shadow));
            // Anything but agreement is what the Shadow period is there to find (spec §8.11).
            Logger.Log(shadow == "agree" ? LogLevel.Debug : LogLevel.Warning,
                "Central shadow {Result} for user {UserId}", shadow, userId);
            if (outcome == CentralVerifyOutcome.Stale)
            {
                await ResyncAsync(client, payload, Logger);
            }
        });
        return result;
    }

    private static string ShadowResult(CentralVerifyOutcome outcome, bool localOk) => outcome switch
    {
        CentralVerifyOutcome.Unreachable => "unreachable",
        CentralVerifyOutcome.Stale => "stale",
        _ when localOk == (outcome == CentralVerifyOutcome.Ok) => "agree",
        _ => "disagree",
    };

    private async Task<SignInResult> CentralAsync(EformUser user, string accountId, string password,
        bool lockoutOnFailure)
    {
        // Same order as the stock check: a local lockout holds before anything is asked.
        var refused = await PreSignInCheck(user);
        if (refused != null)
        {
            return refused;
        }

        // No request token: the client's own 3 s timeout bounds the call (§8.5).
        var outcome = await VerifySafelyAsync(centralClient, user.Id, accountId, password, user.SecurityStamp ?? "",
            Logger);
        switch (outcome)
        {
            case CentralVerifyOutcome.Ok:
                if (UserManager.SupportsUserLockout)
                {
                    await UserManager.ResetAccessFailedCountAsync(user);
                }

                return SignInResult.Success;

            case CentralVerifyOutcome.Invalid:
            case CentralVerifyOutcome.NotLinked:
                if (UserManager.SupportsUserLockout && lockoutOnFailure)
                {
                    await UserManager.AccessFailedAsync(user);
                    if (await UserManager.IsLockedOutAsync(user))
                    {
                        return await LockedOut(user);
                    }
                }

                return SignInResult.Failed;

            case CentralVerifyOutcome.Locked:
                return SignInResult.LockedOut;

            case CentralVerifyOutcome.Disabled:
                return SignInResult.NotAllowed;

            case CentralVerifyOutcome.Stale:
                return await StaleAsync(user, accountId, password, lockoutOnFailure);

            case CentralVerifyOutcome.Unreachable:
                CentralLoginMetrics.Fallback.Add(1);
                Logger.LogWarning(
                    "Central login fallback for user {UserId}: my.microting.com unreachable, the local password decides",
                    user.Id);
                return await base.CheckPasswordSignInAsync(user, password, lockoutOnFailure);

            default:
                // Only a future enum value lands here (the client maps unknown wire values to
                // Unreachable): fail closed rather than guess.
                Logger.LogError("Central login answered {Outcome} for user {UserId}; refusing", outcome, user.Id);
                return SignInResult.Failed;
        }
    }

    /// <summary>The tenant's copy is the newer one: it decides, and is pushed again.</summary>
    private async Task<SignInResult> StaleAsync(EformUser user, string accountId, string password,
        bool lockoutOnFailure)
    {
        var result = await base.CheckPasswordSignInAsync(user, password, lockoutOnFailure);
        // After the check: a successful check may rehash, rewriting hash and stamp.
        var payload = SyncPayload(user, accountId);
        RunInBackground("stale resync", user.Id, client => ResyncAsync(client, payload, Logger));
        return result;
    }

    /// <summary>Pushes the tenant's newer copy; a push that is not accepted is logged by user id.</summary>
    private static async Task ResyncAsync(ICentralIdentityClient client, CentralSyncPayload payload, ILogger logger)
    {
        var outcome = await client.SyncAsync(payload, CancellationToken.None);
        if (outcome != CentralSyncOutcome.Accepted)
        {
            logger.LogWarning("Central resync not accepted for user {UserId}: {Outcome}", payload.TenantUserId, outcome);
        }
    }

    /// <summary>The client promises not to throw; this makes the promise hold for the login path regardless.</summary>
    private static async Task<CentralVerifyOutcome> VerifySafelyAsync(ICentralIdentityClient client, int userId,
        string accountId, string password, string stamp, ILogger logger)
    {
        try
        {
            return await client.VerifyAsync(userId, accountId, password, stamp, CancellationToken.None);
        }
        catch (Exception e)
        {
            logger.LogWarning("Central verify for user {UserId} threw {Error}; treated as unreachable", userId,
                e.GetType().Name);
            return CentralVerifyOutcome.Unreachable;
        }
    }

    /// <summary>
    /// Fire-and-forget work that outlives the request: its own DI scope (the request's is
    /// disposed when the response ends) and no request token.
    /// </summary>
    private void RunInBackground(string what, int userId, Func<ICentralIdentityClient, Task> work)
        => _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await work(scope.ServiceProvider.GetRequiredService<ICentralIdentityClient>());
            }
            catch (Exception e)
            {
                Logger.LogWarning("Central {What} for user {UserId} failed: {Error}", what, userId, e.GetType().Name);
            }
        });

    /// <summary>
    /// The /sync body for <paramref name="user"/>'s current values (the hash, never a
    /// plaintext password); also used by CentralUserSyncInterceptor. Captured on the
    /// request thread: the tracked entity belongs to the request scope.
    /// </summary>
    internal static CentralSyncPayload SyncPayload(EformUser user, string accountId) => new()
    {
        TenantUserId = user.Id,
        AccountId = accountId,
        PasswordHash = user.PasswordHash,
        SecurityStamp = user.SecurityStamp ?? "",
        // "" clears a former address; the synthetic one never leaves the tenant.
        Email = PhoneOnlyLogin.IsSynthetic(user.Email) ? "" : user.Email,
        UserName = user.UserName,
        // The portal reads null as "no change" and only "" as clearing the number.
        PhoneNumber = string.IsNullOrWhiteSpace(user.PhoneNumber) ? "" : user.PhoneNumber,
        FirstName = user.FirstName,
        LastName = user.LastName,
        TwoFactorEnabled = TwoFactorOn(user),
        AuthenticatorSecret = user.GoogleAuthenticatorSecretKey,
    };

    /// <summary>Identity's flag or the app's own authenticator flag: either means a second factor is on.</summary>
    internal static bool TwoFactorOn(EformUser user) => user.TwoFactorEnabled || user.IsGoogleAuthenticatorEnabled;
}

/// <summary>Central-login counters (spec §8.3, §8.5). No host-wide metrics mechanism exists, so plain System.Diagnostics.Metrics.</summary>
public static class CentralLoginMetrics
{
    public static readonly string MeterName = "eFormAPI.CentralLogin";

    private static readonly Meter Meter = new(MeterName);

    /// <summary>Shadow-mode comparisons, tag <c>result</c> = agree | disagree | unreachable | stale.</summary>
    public static readonly Counter<long> Shadow = Meter.CreateCounter<long>("central_login_shadow");

    /// <summary>Central-mode logins decided by the local hash because my.microting.com could not be reached.</summary>
    public static readonly Counter<long> Fallback = Meter.CreateCounter<long>("central_login_fallback");
}
