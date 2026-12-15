namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

using System.Linq;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities;

/// <summary>
/// "eForm new design" (workspace) is the only theme; "eForm classic" was removed in 2026-12.
/// The API field <c>themeVariant</c> stays for old clients, but every read returns
/// <see cref="Workspace"/> and every write stores it, whatever was posted.
/// </summary>
public static class ThemeVariants
{
    public static string Workspace => "workspace";

    public static string ConfigurationKey => "AppearanceSettings:ThemeVariant";

    /// <summary>Idempotent startup step: makes the stored tenant setting exist and say "workspace".</summary>
    public static void EnsureStoredWorkspace(BaseDbContext dbContext)
    {
        var row = dbContext.ConfigurationValues.FirstOrDefault(x => x.Id == ConfigurationKey);
        if (row?.Value == Workspace)
        {
            return;
        }

        if (row == null)
        {
            dbContext.ConfigurationValues.Add(new EformConfigurationValue { Id = ConfigurationKey, Value = Workspace });
        }
        else
        {
            row.Value = Workspace;
        }

        dbContext.SaveChanges();
    }
}
