using System;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;

namespace eFormAPI.Web.Services.CentralLogin;

/// <summary>
/// This tenant's customer number, as my.microting.com knows it: Identity:CustomerNo, then
/// DelegatedAccess:Audience, then the first DNS label of the site address. It is both the
/// portal credential's user name and the audience of a central assertion.
/// </summary>
public static class TenantCustomerNumber
{
    /// <returns>A positive customer number, or null when none can be resolved.</returns>
    public static async Task<int?> ResolveAsync(
        IdentityModeOptions identity, DelegatedAccessOptions delegated, ISiteAddressProvider siteAddress)
    {
        if (TryPositive(identity.CustomerNo, out var n) || TryPositive(delegated.Audience, out n))
        {
            return n;
        }

        var address = await siteAddress.GetSiteAddressAsync();
        if (Uri.TryCreate(address, UriKind.Absolute, out var uri) || Uri.TryCreate("https://" + address, UriKind.Absolute, out uri))
        {
            return TryPositive(uri.Host.Split('.')[0], out n) ? n : null;
        }

        return null;
    }

    private static bool TryPositive(string? s, out int n)
        => int.TryParse(s?.Trim(), out n) && n > 0;
}
