using System.Threading.Tasks;

namespace eFormAPI.Web.Abstractions;

/// <summary>
/// Keeps the SDK worker of a phone-only login (#8274) in step when my.microting.com changes that
/// login. BackendConfiguration finds the login of a worker without an e-mail by its phone, so a
/// worker left on the old number would make the next Medarbejdere save create a second login.
/// The worker is the one live, e-mail-less worker whose phone normalises to the old number; with
/// none or several, nothing is changed.
/// </summary>
public interface IPhoneOnlyWorkerSync
{
    /// <summary>The login moved from <paramref name="oldE164"/> to <paramref name="newE164"/>.</summary>
    Task PhoneChangedAsync(int userId, string oldE164, string newE164);

    /// <summary>The login on <paramref name="oldE164"/> moved to the real address <paramref name="email"/>; the phone is kept.</summary>
    Task EmailAddedAsync(int userId, string oldE164, string email);
}
