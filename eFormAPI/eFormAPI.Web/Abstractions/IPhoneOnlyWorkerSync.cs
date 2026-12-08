using System.Threading.Tasks;

namespace eFormAPI.Web.Abstractions;

/// <summary>
/// Keeps the SDK worker of a phone-only login (#8274) in step when my.microting.com changes that
/// login. A phone-only worker stores the login's synthetic address as its e-mail (a legacy one has
/// none and is found by its phone), so a worker left on the old number would no longer resolve to
/// its login, and the next Medarbejdere save would create a second one.
/// The worker is the one live worker on the old synthetic address or, with none, the one live
/// e-mail-less worker whose phone normalises to the old number; with none or several, nothing changes.
/// </summary>
public interface IPhoneOnlyWorkerSync
{
    /// <summary>
    /// The login moved from <paramref name="oldE164"/> to <paramref name="newE164"/>: the worker gets the new
    /// phone and, when it was on the old synthetic address, the new one (pushed to the backend).
    /// </summary>
    Task PhoneChangedAsync(int userId, string oldE164, string newE164);

    /// <summary>The login on <paramref name="oldE164"/> moved to the real address <paramref name="email"/>: it replaces the worker's synthetic or empty e-mail; the phone is kept.</summary>
    Task EmailAddedAsync(int userId, string oldE164, string email);
}
