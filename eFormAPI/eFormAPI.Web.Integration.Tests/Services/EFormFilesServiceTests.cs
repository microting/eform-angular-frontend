// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class EFormFilesServiceTests : DbTestFixture
    {
        private EFormFilesService _eformFilesService;

        public override void DoSetup()
        {
            _eformFilesService = new EFormFilesService();
        }

        [Test]
        public void EFormFilesService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_eformFilesService, Is.Not.Null);
        }
    }
}
