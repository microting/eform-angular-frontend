using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microting.eForm.Infrastructure;
using Microting.eForm.Infrastructure.Constants;
using Microting.eForm.Infrastructure.Data.Entities;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;

namespace eFormAPI.Web.Services.CentralLogin;

/// <inheritdoc cref="IPhoneOnlyWorkerSync"/>
/// <remarks>Logs ids and counts only, never a number or an address.</remarks>
public class PhoneOnlyWorkerSync(IEFormCoreService coreHelper, ILogger<PhoneOnlyWorkerSync> logger)
    : IPhoneOnlyWorkerSync
{
    public async Task PhoneChangedAsync(int userId, string oldE164, string newE164)
    {
        var core = await coreHelper.GetCore();
        await using var sdkDbContext = core.DbContextHelper.GetDbContext();
        var worker = await SingleWorkerAsync(sdkDbContext, userId, oldE164);
        if (worker == null)
        {
            return;
        }

        worker.PhoneNumber = newE164;
        // A worker on the login's synthetic address follows it; a legacy worker without an e-mail keeps none.
        var followsAddress = worker.Email == PhoneOnlyLogin.SyntheticEmail(oldE164);
        if (followsAddress)
        {
            worker.Email = PhoneOnlyLogin.SyntheticEmail(newE164);
        }

        await worker.Update(sdkDbContext);
        // The phone is not part of the Microting backend's worker record; only a changed address is pushed.
        if (followsAddress && !await PushToBackendAsync(worker))
        {
            logger.LogWarning("Phone-only user {UserId}: worker {WorkerId} got the new address, the Microting backend did not",
                userId, worker.Id);
            return;
        }

        logger.LogInformation("Phone-only user {UserId}: worker {WorkerId} follows the new phone", userId, worker.Id);
    }

    public async Task EmailAddedAsync(int userId, string oldE164, string email)
    {
        if (string.IsNullOrWhiteSpace(email) || PhoneOnlyLogin.IsSynthetic(email))
        {
            return; // only a real address replaces the worker's synthetic or empty one
        }

        var core = await coreHelper.GetCore();
        await using var sdkDbContext = core.DbContextHelper.GetDbContext();
        var worker = await SingleWorkerAsync(sdkDbContext, userId, oldE164);
        if (worker == null)
        {
            return;
        }

        // Stored here first: that is what BackendConfiguration reads to find the login.
        worker.Email = email;
        await worker.Update(sdkDbContext);
        if (!await PushToBackendAsync(worker))
        {
            logger.LogWarning("Phone-only user {UserId}: worker {WorkerId} got the e-mail, the Microting backend did not",
                userId, worker.Id);
            return;
        }

        logger.LogInformation("Phone-only user {UserId}: worker {WorkerId} follows the new e-mail", userId, worker.Id);
    }

    /// <summary>The SDK's worker update (as WorkersService), which also tells the Microting backend and so the devices.</summary>
    protected virtual async Task<bool> PushToBackendAsync(Worker worker)
        => await (await coreHelper.GetCore())
            .Advanced_WorkerUpdate(worker.MicrotingUid, worker.FirstName, worker.LastName, worker.Email);

    /// <summary>
    /// The one live worker on the login's old synthetic address or, when there is none, the one legacy
    /// worker without an e-mail whose phone normalises to the old number. None or several: no change.
    /// </summary>
    private async Task<Worker?> SingleWorkerAsync(MicrotingDbContext sdkDbContext, int userId, string oldE164)
    {
        var e164 = PhoneOnlyLogin.ToE164(oldE164);
        var matches = new List<Worker>();
        if (e164 != null)
        {
            var liveWorkers = sdkDbContext.Workers.Where(x => x.WorkflowState != Constants.WorkflowStates.Removed);
            var synthetic = PhoneOnlyLogin.SyntheticEmail(e164);
            matches = await liveWorkers.Where(x => x.Email == synthetic).ToListAsync();
            if (matches.Count == 0)
            {
                // Stored phones are free text ("20 00 00 01", "0045..."), so they are normalised in memory.
                matches = (await liveWorkers
                        .Where(x => (x.Email == null || x.Email == "") && x.PhoneNumber != null && x.PhoneNumber != "")
                        .ToListAsync())
                    .Where(x => PhoneOnlyLogin.ToE164(x.PhoneNumber) == e164)
                    .ToList();
            }
        }

        if (matches.Count == 1)
        {
            return matches[0];
        }

        // No worker is normal (a login without one); several is a conflict worth a look.
        logger.Log(matches.Count == 0 ? LogLevel.Information : LogLevel.Warning,
            "Phone-only user {UserId}: {Count} workers match the old login, none was changed", userId, matches.Count);
        return null;
    }
}
