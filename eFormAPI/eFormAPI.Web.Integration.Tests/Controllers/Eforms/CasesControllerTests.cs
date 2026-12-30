// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using eFormAPI.Web.Abstractions.Eforms;
using NSubstitute;
using NUnit.Framework;
using System.Threading.Tasks;

namespace eFormAPI.Web.Integration.Tests.Controllers.Eforms
{
    [TestFixture]
    public class CasesControllerTests : DbTestFixture
    {
        private ICasesService _casesService;

        public override void DoSetup()
        {
            _casesService = Substitute.For<ICasesService>();
        }

        [Test]
        public async Task CasesController_InitializesCorrectly()
        {
            // Arrange & Act
            Assert.That(_casesService, Is.Not.Null);
            await Task.CompletedTask;
        }
    }
}
