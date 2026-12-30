// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class SitesServiceTests : DbTestFixture
    {
        private IEFormCoreService _coreHelper;
        private ILocalizationService _localizationService;
        private ILogger<SitesService> _logger;
        private SitesService _sitesService;

        public override void DoSetup()
        {
            _coreHelper = Substitute.For<IEFormCoreService>();
            _localizationService = Substitute.For<ILocalizationService>();
            var userService = Substitute.For<IUserService>();
            _logger = Substitute.For<ILogger<SitesService>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _sitesService = new SitesService(
                _coreHelper,
                _localizationService,
                userService,
                _logger);
        }

        [Test]
        public void SitesService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_sitesService, Is.Not.Null);
        }
    }
}
