using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.Security;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.EformAngularFrontendBase.Infrastructure.Data;

namespace eFormAPI.Web.Hosting.CentralLogin;

/// <summary>
/// Heals central copies that a missed push left stale (central-login spec §13.5, §13.6): in
/// Shadow or Central mode, shortly after the host starts (a mode switch always restarts it)
/// and then every <see cref="Interval"/>, every user with a <c>my.microting.com/central</c>
/// link is pushed again (<c>POST /sync</c>, the same body as <see cref="CentralUserSyncInterceptor"/>:
/// the hash, never a plaintext password). In batches of <see cref="BatchSize"/> with
/// <see cref="BatchDelay"/> between them, so a large tenant does not burst the portal.
///
/// A run stops at the first push my.microting.com does not answer (the rest would each wait
/// out the client's timeout) and logs how many users it skipped; the next run starts over. A
/// push that is answered but not accepted is logged by user id and the run goes on. Never runs
/// in Local mode, and never fails the host: any error is logged by type and the next run retries.
///
/// The link is read through the UserLogins table, as CentralMirrorService does for status, not
/// through the Identity link API; it decides only whose values are pushed. Never on the login path.
/// </summary>
public sealed class CentralReconcileService(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<IdentityModeOptions> identityMode,
    ILogger<CentralReconcileService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    /// <summary>The first run waits this long, so it does not compete with the host's own start-up work.</summary>
    public static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Up to this much is added to <see cref="StartupDelay"/>, so tenants started together (a rollout) do not
    /// call my.microting.com at once. The 6 h period is anchored on the first run, so it is spread the same way.
    /// </summary>
    public static readonly TimeSpan StartupJitter = TimeSpan.FromMinutes(5);

    public static readonly int BatchSize = 50;

    public static readonly TimeSpan BatchDelay = TimeSpan.FromSeconds(1);

    /// <summary>A fraction in [0, 1) (<see cref="Random.NextDouble"/>); replaced in tests.</summary>
    public Func<double> RandomFraction { get; init; } = Random.Shared.NextDouble;

    /// <summary>How long the first run waits: <see cref="StartupDelay"/> plus a random part of <see cref="StartupJitter"/>.</summary>
    public static TimeSpan StartDelay(Func<double> randomFraction)
        => StartupDelay + StartupJitter * randomFraction();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartDelay(RandomFraction), stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                await RunSafelyAsync(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private async Task RunSafelyAsync(CancellationToken ct)
    {
        try
        {
            await RunOnceAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogWarning("Central reconcile failed: {Error}; retried on the next run", e.GetType().Name);
        }
    }

    /// <summary>One run: every linked user, in user id order.</summary>
    public async Task RunOnceAsync(CancellationToken ct)
    {
        if (identityMode.CurrentValue.ParsedMode == IdentityMode.Local)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        var client = scope.ServiceProvider.GetRequiredService<ICentralIdentityClient>();

        var links = (await db.UserLogins.AsNoTracking()
                .Where(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral)
                .OrderBy(l => l.UserId)
                .Select(l => new { l.UserId, l.ProviderKey })
                .ToListAsync(ct))
            .DistinctBy(l => l.UserId)
            .ToList();

        int accepted = 0, notAccepted = 0;
        for (var start = 0; start < links.Count; start += BatchSize)
        {
            if (start > 0)
            {
                await Task.Delay(BatchDelay, ct);
            }

            var batch = links.Skip(start).Take(BatchSize).ToList();
            var ids = batch.Select(l => l.UserId).ToList();
            var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
            for (var i = 0; i < batch.Count; i++)
            {
                if (!users.TryGetValue(batch[i].UserId, out var user))
                {
                    continue;
                }

                var outcome = await client.SyncAsync(CentralAwareSignInManager.SyncPayload(user, batch[i].ProviderKey), ct);
                // Shutdown makes the client answer Unreachable; that is not an unreachable portal.
                ct.ThrowIfCancellationRequested();
                if (outcome == CentralSyncOutcome.Unreachable)
                {
                    logger.LogWarning(
                        "Central reconcile stopped at user {UserId}: my.microting.com did not answer; {Skipped} linked users skipped until the next run",
                        user.Id, links.Count - start - i);
                    return;
                }

                if (outcome == CentralSyncOutcome.Accepted)
                {
                    accepted++;
                }
                else
                {
                    notAccepted++;
                    logger.LogWarning("Central resync not accepted for user {UserId}: {Outcome}", user.Id, outcome);
                }
            }
        }

        logger.LogInformation("Central reconcile pushed {Accepted} linked users; {NotAccepted} not accepted",
            accepted, notAccepted);
    }
}
