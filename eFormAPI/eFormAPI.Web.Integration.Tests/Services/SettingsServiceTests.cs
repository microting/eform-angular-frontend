/*
The MIT License (MIT)

Copyright (c) 2007 - 2021 Microting A/S

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/

using NUnit.Framework;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using Microting.eFormApi.BasePn.Infrastructure.Helpers.WritableOptions;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using eFormAPI.Web.Infrastructure.Models;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using Microsoft.Extensions.Options;
using eFormAPI.Web.Infrastructure.Models.Settings.Admin;
using eFormAPI.Web.Infrastructure.Models.Settings.Initial;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class SettingsServiceTests : DbTestFixture
    {
        private ILogger<SettingsService> _logger;
        private IWritableOptions<ConnectionStrings> _connectionStrings;
        private IDbOptions<ApplicationSettings> _applicationSettings;
        private IDbOptions<LoginPageSettings> _loginPageSettings;
        private IDbOptions<HeaderSettings> _headerSettings;
        private IDbOptions<AppearanceSettings> _appearanceSettings;
        private IDbOptions<EmailSettings> _emailSettings;
        private IEFormCoreService _coreHelper;
        private ILocalizationService _localizationService;
        private IDbOptions<ConnectionStringsSdk> _connectionStringsSdk;
        private IDbOptions<EformTokenOptions> _tokenOptions;
        private IOptionsMonitor<IdentityModeOptions> _identityMode;
        private SettingsService _settingsService;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<SettingsService>>();
            _connectionStrings = Substitute.For<IWritableOptions<ConnectionStrings>>();
            _applicationSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
            _loginPageSettings = Substitute.For<IDbOptions<LoginPageSettings>>();
            _headerSettings = Substitute.For<IDbOptions<HeaderSettings>>();
            _appearanceSettings = Substitute.For<IDbOptions<AppearanceSettings>>();
            _emailSettings = Substitute.For<IDbOptions<EmailSettings>>();
            _coreHelper = Substitute.For<IEFormCoreService>();
            _localizationService = Substitute.For<ILocalizationService>();
            _connectionStringsSdk = Substitute.For<IDbOptions<ConnectionStringsSdk>>();
            _tokenOptions = Substitute.For<IDbOptions<EformTokenOptions>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _connectionStringsSdk.Value.Returns(new ConnectionStringsSdk());
            // Note: _applicationSettings.Value is not set here to allow individual tests to configure it
            _loginPageSettings.Value.Returns(new LoginPageSettings());
            _headerSettings.Value.Returns(new HeaderSettings());
            _appearanceSettings.Value.Returns(new AppearanceSettings());
            _emailSettings.Value.Returns(new EmailSettings());
            _tokenOptions.Value.Returns(new EformTokenOptions());
            _identityMode = Substitute.For<IOptionsMonitor<IdentityModeOptions>>();
            _identityMode.CurrentValue.Returns(new IdentityModeOptions());

            _settingsService = new SettingsService(
                _logger,
                _connectionStrings,
                _applicationSettings,
                _loginPageSettings,
                _headerSettings,
                _appearanceSettings,
                _emailSettings,
                _coreHelper,
                _localizationService,
                _connectionStringsSdk,
                DbContext,
                _tokenOptions,
                _identityMode);
        }

        [Test]
        public void SettingsService_InitializesCorrectly()
        {
            // Arrange
            _applicationSettings.Value.Returns(new ApplicationSettings());
            
            // Assert
            Assert.That(_settingsService, Is.Not.Null);
        }

        [Test]
        public void GetDefaultLocale_WithNoLocale_ShouldReturnEnUS()
        {
            // Arrange
            var appSettings = new ApplicationSettings { DefaultLocale = null };
            _applicationSettings.Value.Returns(appSettings);

            // Act
            var result = _settingsService.GetDefaultLocale();

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Success, Is.True);
            // The service returns "en-US" as the default when locale is null or empty
            Assert.That(result.Model, Is.EqualTo("en-US"));
        }

        [Test]
        public void GetDefaultLocale_WithCustomLocale_ShouldReturnCustomLocale()
        {
            // Arrange
            var customLocale = "de-DE";
            _applicationSettings.Value.Returns(new ApplicationSettings { DefaultLocale = customLocale });

            // Act
            var result = _settingsService.GetDefaultLocale();

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Success, Is.True);
            Assert.That(result.Model, Is.EqualTo(customLocale));
        }

        [Test]
        public void ConnectionStringExist_WithNoConnectionString_ShouldReturnFalse()
        {
            // Arrange
            _connectionStringsSdk.Value.Returns(new ConnectionStringsSdk { SdkConnection = null });

            // Act
            var result = _settingsService.ConnectionStringExist();

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Success, Is.False);
        }

        [Test]
        public void ConnectionStringExist_WithConnectionString_ShouldReturnTrue()
        {
            // Arrange
            _connectionStringsSdk.Value.Returns(new ConnectionStringsSdk { SdkConnection = "Server=localhost;" });

            // Act
            var result = _settingsService.ConnectionStringExist();

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Success, Is.True);
        }

        // Central login (spec 8.2): the login page shows the my.microting.com button in Shadow
        // and Central, and redirects only in Central with WebRedirect on. No Identity rows is Local.
        [TestCase(null, false, false, false, false)]
        [TestCase("Local", true, false, false, false)]
        [TestCase("Shadow", false, true, false, false)]
        [TestCase("Shadow", true, true, false, false)]
        [TestCase("Central", false, true, true, false)]
        [TestCase("Central", true, true, true, true)]
        [TestCase("bogus", true, false, false, false)]
        public void GetLoginPageSettings_CentralFlags_FollowIdentityMode(
            string mode, bool webRedirect, bool expectedCentralLogin, bool expectedCentralMode,
            bool expectedWebRedirect)
        {
            var identity = new IdentityModeOptions { WebRedirect = webRedirect };
            if (mode != null)
            {
                identity.Mode = mode;
            }
            _identityMode.CurrentValue.Returns(identity);

            var result = _settingsService.GetLoginPageSettings();

            Assert.That(result.Success, Is.True);
            Assert.That(result.Model.CentralLogin, Is.EqualTo(expectedCentralLogin));
            Assert.That(result.Model.CentralMode, Is.EqualTo(expectedCentralMode));
            Assert.That(result.Model.WebRedirect, Is.EqualTo(expectedWebRedirect));
        }
    }
}
