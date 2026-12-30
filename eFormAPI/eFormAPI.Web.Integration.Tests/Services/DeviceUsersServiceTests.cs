// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System;
using System.Threading.Tasks;
using NUnit.Framework;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Advanced;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class DeviceUsersServiceTests : DbTestFixture
    {
        private ILocalizationService _localizationService;
        private IEFormCoreService _coreHelper;
        private ILogger<DeviceUsersService> _logger;
        private DeviceUsersService _deviceUsersService;

        public override void DoSetup()
        {
            _localizationService = Substitute.For<ILocalizationService>();
            _coreHelper = Substitute.For<IEFormCoreService>();
            var userService = Substitute.For<IUserService>();
            _logger = Substitute.For<ILogger<DeviceUsersService>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _deviceUsersService = new DeviceUsersService(
                _localizationService,
                _coreHelper,
                userService,
                _logger);
        }

        [Test]
        public async Task SkipCloudDeploy_WhenTheSettingCannotBeRead_ReturnsFalseSoTheColumnShows()
        {
            // Arrange: the SDK core is a concrete class, so the read failure is the path that can be stubbed.
            _coreHelper.GetCore()
                .Returns<eFormCore.Core>(_ => throw new InvalidOperationException("SDK unavailable"));

            // Act
            var result = await _deviceUsersService.SkipCloudDeploy();

            // Assert
            Assert.That(result.Success, Is.False);
            Assert.That(result.Model, Is.False);
        }

        [Test]
        public void DeviceUsersService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_deviceUsersService, Is.Not.Null);
        }
    }
}
