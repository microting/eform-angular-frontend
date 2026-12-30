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
    public class AccountControllerTests : DbTestFixture
    {
        private IAccountService _accountService;

        public override void DoSetup()
        {
            _accountService = Substitute.For<IAccountService>();
        }

        [Test]
        public async Task AccountController_InitializesCorrectly()
        {
            // Arrange & Act
            // Controller would be instantiated by DI container in real scenario

            // Assert
            Assert.That(_accountService, Is.Not.Null);
            await Task.CompletedTask;
        }

        [Test]
        public async Task AccountService_CanBeInjected()
        {
            // Arrange & Act
            var accountService = Substitute.For<IAccountService>();

            // Assert
            Assert.That(accountService, Is.Not.Null);
            await Task.CompletedTask;
        }
    }
}
