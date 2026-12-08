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

        // The phone is not part of the Microting backend's worker record, so the SDK database is all there is.
        worker.PhoneNumber = newE164;
        await worker.Update(sdkDbContext);
        logger.LogInformation("Phone-only user {UserId}: worker {WorkerId} follows the new phone", userId, worker.Id);
    }

    public async Task EmailAddedAsync(int userId, string oldE164, string email)
    {
        if (string.IsNullOrWhiteSpace(email) || PhoneOnlyLogin.IsSynthetic(email))
        {
            return; // the synthetic address never reaches a worker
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

    private async Task<Worker?> SingleWorkerAsync(MicrotingDbContext sdkDbContext, int userId, string oldE164)
    {
        var e164 = PhoneOnlyLogin.ToE164(oldE164);
        // Stored phones are free text ("20 00 00 01", "0045..."), so they are normalised in memory.
        var matches = e164 == null
            ? []
            : (await sdkDbContext.Workers
                .Where(x => x.WorkflowState != Constants.WorkflowStates.Removed)
                .Where(x => (x.Email == null || x.Email == "") && x.PhoneNumber != null && x.PhoneNumber != "")
                .ToListAsync())
            .Where(x => PhoneOnlyLogin.ToE164(x.PhoneNumber) == e164)
            .ToList();
        if (matches.Count == 1)
        {
            return matches[0];
        }

        logger.LogWarning("Phone-only user {UserId}: {Count} workers have the old phone, none was changed",
            userId, matches.Count);
        return null;
    }
}
