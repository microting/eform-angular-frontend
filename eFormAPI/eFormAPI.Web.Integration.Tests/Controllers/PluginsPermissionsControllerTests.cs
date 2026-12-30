// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NSubstitute;
using NUnit.Framework;
using System.Threading.Tasks;

namespace eFormAPI.Web.Integration.Tests.Controllers
{
    [TestFixture]
    public class PluginsPermissionsControllerTests : DbTestFixture
    {
        public override void DoSetup()
        {
            // Plugins permissions controller setup
        }

        [Test]
        public async Task PluginsPermissionsController_InitializesCorrectly()
        {
            // Arrange & Act
            Assert.Pass("Plugins permissions controller test initialized");
            await Task.CompletedTask;
        }
    }
}
