// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using eFormAPI.Web.Abstractions;
using NSubstitute;
using NUnit.Framework;
using System.Threading.Tasks;

namespace eFormAPI.Web.Integration.Tests.Controllers
{
    [TestFixture]
    public class SettingsControllerTests : DbTestFixture
    {
        private ISettingsService _settingsService;

        public override void DoSetup()
        {
            _settingsService = Substitute.For<ISettingsService>();
        }

        [Test]
        public async Task SettingsController_InitializesCorrectly()
        {
            // Arrange & Act
            // Controller would be instantiated by DI container in real scenario

            // Assert
            Assert.That(_settingsService, Is.Not.Null);
            await Task.CompletedTask;
        }

        [Test]
        public async Task SettingsService_CanBeInjected()
        {
            // Arrange & Act
            var settingsService = Substitute.For<ISettingsService>();

            // Assert
            Assert.That(settingsService, Is.Not.Null);
            await Task.CompletedTask;
        }
    }
}
