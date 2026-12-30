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
    public class EFormColumnsServiceTests : DbTestFixture
    {
        private ILocalizationService _localizationService;
        private IUserService _userService;
        private IEFormCoreService _coreHelper;
        private ILogger<EFormColumnsService> _logger;
        private EFormColumnsService _eformColumnsService;

        public override void DoSetup()
        {
            _localizationService = Substitute.For<ILocalizationService>();
            _userService = Substitute.For<IUserService>();
            _coreHelper = Substitute.For<IEFormCoreService>();
            _logger = Substitute.For<ILogger<EFormColumnsService>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _eformColumnsService = new EFormColumnsService(
                _localizationService,
                _userService,
                _coreHelper,
                _logger);
        }

        [Test]
        public void EFormColumnsService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_eformColumnsService, Is.Not.Null);
        }
    }
}
