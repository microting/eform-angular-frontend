using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Infrastructure.Models;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.Settings.Admin;
using eFormAPI.Web.Infrastructure.Models.Settings.Initial;
using eFormAPI.Web.Infrastructure.Models.Settings.User;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.Mailing.EmailService;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eForm;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers.WritableOptions;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services
{
    /// <summary>
    /// "eForm classic" was removed: whatever is stored or posted, the theme reads and saves as "workspace".
    /// </summary>
    [TestFixture]
    public class ThemeVariantLockTests : DbTestFixture
    {
        private const string Eform = "eform";

        public override void DoSetup()
        {
            // ConfigurationValues is not part of the fixture's ClearDb, so start every test without the row.
            DbContext.ConfigurationValues.RemoveRange(
                DbContext.ConfigurationValues.Where(x => x.Id == ThemeVariants.ConfigurationKey));
            DbContext.SaveChanges();
        }

        [Test]
        public async Task GetAdminSettings_StoredEform_ReturnsWorkspace()
        {
            StoreThemeRow(Eform);
            var service = CreateSettingsService(Eform);

            var result = await service.GetAdminSettings();

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(result.Model.ThemeVariant, Is.EqualTo(ThemeVariants.Workspace));
        }

        [Test]
        public async Task UpdateAdminSettings_Eform_StaysWorkspace()
        {
            StoreThemeRow(ThemeVariants.Workspace);
            var service = CreateSettingsService(ThemeVariants.Workspace);

            var update = await service.UpdateAdminSettings(new AdminSettingsModel
            {
                SendGridSettingsModel = new SendGridSettingsModel(),
                ThemeVariant = Eform
            });
            var read = await service.GetAdminSettings();

            Assert.That(update.Success, Is.True, update.Message);
            Assert.That(StoredThemeRow(), Is.EqualTo(ThemeVariants.Workspace));
            Assert.That(read.Model.ThemeVariant, Is.EqualTo(ThemeVariants.Workspace));
        }

        [Test]
        public async Task PublicCmsConfig_StoredGarbage_ReturnsWorkspace()
        {
            StoreThemeRow("classic");
            var service = new CmsService(Substitute.For<ILogger<CmsService>>(), DbContext);

            var result = await service.GetPublicConfig();

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(result.Model.ThemeVariant, Is.EqualTo(ThemeVariants.Workspace));
        }

        [Test]
        public void UserInfo_UserThemeEform_ReturnsWorkspace()
        {
            var model = AccountService.BuildUserSettingsModel(new EformUser { ThemeVariant = Eform }, 1, null);

            Assert.That(model.ThemeVariant, Is.EqualTo(ThemeVariants.Workspace));
        }

        [Test]
        public async Task UpdateUserSettings_Eform_StaysWorkspace()
        {
            var user = new EformUser { Id = 1, Email = "jane.doe@example.org", ThemeVariant = Eform };
            var userService = Substitute.For<IUserService>();
            userService.GetCurrentUserAsync().Returns(user);
            var userManager = Substitute.For<UserManager<EformUser>>(
                Substitute.For<IUserStore<EformUser>>(), null, null, null, null, null, null, null, null);
            userManager.UpdateAsync(Arg.Any<EformUser>()).Returns(IdentityResult.Success);
            var localization = Substitute.For<ILocalizationService>();
            localization.GetString(Arg.Any<string>()).Returns(args => args.Arg<string>());
            var accessor = Substitute.For<IHttpContextAccessor>();
            accessor.HttpContext.Returns(new DefaultHttpContext());
            var service = new AccountService(
                Substitute.For<IEFormCoreService>(),
                userManager,
                userService,
                Substitute.For<IDbOptions<ApplicationSettings>>(),
                localization,
                DbContext,
                Substitute.For<IEmailService>(),
                accessor,
                Substitute.For<IWorkerAccountLookup>(),
                Substitute.For<IClaimsService>(),
                Substitute.For<ILogger<AccountService>>());

            var result = await service.UpdateUserSettings(new UserSettingsModel
            {
                Locale = "en", TimeZone = "UTC", Formats = "en-US", ThemeVariant = Eform
            });

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(user.ThemeVariant, Is.EqualTo(ThemeVariants.Workspace));
            Assert.That(AccountService.BuildUserSettingsModel(user, 1, null).ThemeVariant,
                Is.EqualTo(ThemeVariants.Workspace));
        }

        [Test]
        public void StartupSeed_MissingRow_SeedsWorkspace()
        {
            ThemeVariants.EnsureStoredWorkspace(DbContext);

            Assert.That(StoredThemeRow(), Is.EqualTo(ThemeVariants.Workspace));
        }

        [Test]
        public void StartupSeed_EformRow_NormalisedToWorkspace()
        {
            StoreThemeRow(Eform);

            ThemeVariants.EnsureStoredWorkspace(DbContext);
            ThemeVariants.EnsureStoredWorkspace(DbContext);

            Assert.That(StoredThemeRow(), Is.EqualTo(ThemeVariants.Workspace));
            Assert.That(DbContext.ConfigurationValues.Count(x => x.Id == ThemeVariants.ConfigurationKey), Is.EqualTo(1));
        }

        private void StoreThemeRow(string value)
        {
            DbContext.ConfigurationValues.Add(new EformConfigurationValue { Id = ThemeVariants.ConfigurationKey, Value = value });
            DbContext.SaveChanges();
        }

        private string StoredThemeRow() => DbContext.ConfigurationValues.AsNoTracking()
            .Single(x => x.Id == ThemeVariants.ConfigurationKey).Value;

        /// <summary>A SettingsService whose appearance options are the real DB-backed ones, so a save reaches the row.</summary>
        private SettingsService CreateSettingsService(string inMemoryThemeVariant)
        {
            var monitor = Substitute.For<IOptionsMonitor<AppearanceSettings>>();
            monitor.CurrentValue.Returns(new AppearanceSettings { ThemeVariant = inMemoryThemeVariant });

            // The SDK core is a concrete class; a core with a silent log answers GetSdkSetting with "N/A"
            // instead of throwing, which is all GetAdminSettings needs here.
            var coreHelper = Substitute.For<IEFormCoreService>();
            coreHelper.GetCore().Returns(_ => new eFormCore.Core { Log = new Log(Substitute.For<LogWriter>()) });

            var localization = Substitute.For<ILocalizationService>();
            localization.GetString(Arg.Any<string>()).Returns(args => args.Arg<string>());

            var identityMode = Substitute.For<IOptionsMonitor<IdentityModeOptions>>();
            identityMode.CurrentValue.Returns(new IdentityModeOptions());

            return new SettingsService(
                Substitute.For<ILogger<SettingsService>>(),
                Substitute.For<IWritableOptions<ConnectionStrings>>(),
                OptionsReturning(new ApplicationSettings()),
                OptionsReturning(new LoginPageSettings()),
                OptionsReturning(new HeaderSettings()),
                new DbOptions<AppearanceSettings>(monitor),
                OptionsReturning(new EmailSettings()),
                coreHelper,
                localization,
                OptionsReturning(new ConnectionStringsSdk()),
                DbContext,
                OptionsReturning(new EformTokenOptions()),
                identityMode);
        }

        private static IDbOptions<T> OptionsReturning<T>(T value) where T : class, new()
        {
            var options = Substitute.For<IDbOptions<T>>();
            options.Value.Returns(value);
            return options;
        }
    }
}
