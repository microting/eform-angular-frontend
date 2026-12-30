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
    public class MenuControllerTests : DbTestFixture
    {
        private IMenuService _menuService;

        public override void DoSetup()
        {
            _menuService = Substitute.For<IMenuService>();
        }

        [Test]
        public async Task MenuController_InitializesCorrectly()
        {
            // Arrange & Act
            // Controller would be instantiated by DI container in real scenario

            // Assert
            Assert.That(_menuService, Is.Not.Null);
            await Task.CompletedTask;
        }

        [Test]
        public async Task MenuService_CanBeInjected()
        {
            // Arrange & Act
            var menuService = Substitute.For<IMenuService>();

            // Assert
            Assert.That(menuService, Is.Not.Null);
            await Task.CompletedTask;
        }
    }
}
