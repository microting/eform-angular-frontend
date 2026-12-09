using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microting.eForm.Infrastructure.Constants;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;

namespace eFormAPI.Web.Services;

/// <summary>
/// "Live property worker" means an SDK Worker with this email that is not removed —
/// the same test AdminService.Read uses for IsDeviceUser, so the two agree on who is a
/// worker. A phone-only login (#8274) has a synthetic address, which its worker stores on
/// Worker.Email too; a legacy phone-only worker has no e-mail and is matched by phone number.
/// </summary>
public class WorkerAccountLookup(IEFormCoreService coreHelper) : IWorkerAccountLookup
{
    public async Task<bool> IsLiveWorkerAsync(string email)
    {
        if (string.IsNullOrEmpty(email))
        {
            return false;
        }

        var core = await coreHelper.GetCore();
        await using var sdkDbContext = core.DbContextHelper.GetDbContext();
        var liveWorkers = sdkDbContext.Workers.Where(x => x.WorkflowState != Constants.WorkflowStates.Removed);
        // A phone-only worker stores its login's synthetic address too (BackendConfiguration #1577).
        if (await liveWorkers.AnyAsync(x => x.Email == email))
        {
            return true;
        }

        if (!PhoneOnlyLogin.IsSynthetic(email))
        {
            return false;
        }

        // A legacy phone-only worker has no e-mail. Stored phones are free text ("20 00 00 01", "0045..."),
        // so they are normalised in memory.
        var phones = await liveWorkers
            .Where(x => (x.Email == null || x.Email == "") && x.PhoneNumber != null && x.PhoneNumber != "")
            .Select(x => x.PhoneNumber)
            .ToListAsync();
        return IsPhoneOnlyWorker(email, phones);
    }

    /// <summary>
    /// True when one of the e-mail-less workers' phones normalises to the number behind the synthetic
    /// address. The address is <c>SyntheticEmail(UserName)</c>, so this is the same as matching the
    /// login's E.164 UserName.
    /// </summary>
    public static bool IsPhoneOnlyWorker(string syntheticEmail, IEnumerable<string> workerPhones)
    {
        if (!PhoneOnlyLogin.IsSynthetic(syntheticEmail))
        {
            return false;
        }

        var e164 = PhoneOnlyLogin.ToE164("+" + syntheticEmail[..syntheticEmail.IndexOf('@')]);
        return e164 != null && workerPhones.Any(phone => PhoneOnlyLogin.ToE164(phone) == e164);
    }
}
