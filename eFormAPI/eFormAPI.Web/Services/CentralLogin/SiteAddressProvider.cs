using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Abstractions;

namespace eFormAPI.Web.Services.CentralLogin;

public sealed class SiteAddressProvider(IEFormCoreService coreHelper) : ISiteAddressProvider
{
    public async Task<string> GetSiteAddressAsync()
    {
        var core = await coreHelper.GetCore();
        return await core.GetSdkSetting(Settings.httpServerAddress) ?? "";
    }
}
