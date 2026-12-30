// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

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
    public class CasesServiceTests : DbTestFixture
    {
        private IEFormCoreService _coreHelper;
        private IUserService _userService;
        private ILocalizationService _localizationService;
        private ILogger<CasesService> _logger;
        private CasesService _casesService;

        public override void DoSetup()
        {
            _coreHelper = Substitute.For<IEFormCoreService>();
            _userService = Substitute.For<IUserService>();
            _localizationService = Substitute.For<ILocalizationService>();
            _logger = Substitute.For<ILogger<CasesService>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _casesService = new CasesService(
                _coreHelper,
                _userService,
                _localizationService,
                _logger);
        }

        [Test]
        public void CasesService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_casesService, Is.Not.Null);
        }
    }
}
