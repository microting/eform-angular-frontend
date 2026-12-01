using System.Threading.Tasks;

namespace eFormAPI.Web.Abstractions;

/// <summary>The tenant's own site address (SDK httpServerAddress); empty when unknown.</summary>
public interface ISiteAddressProvider
{
    Task<string> GetSiteAddressAsync();
}
