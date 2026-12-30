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
    public class WorkersServiceTests : DbTestFixture
    {
        private IEFormCoreService _coreHelper;
        private ILocalizationService _localizationService;
        private ILogger<WorkersService> _logger;
        private WorkersService _workersService;

        public override void DoSetup()
        {
            _coreHelper = Substitute.For<IEFormCoreService>();
            _localizationService = Substitute.For<ILocalizationService>();
            _logger = Substitute.For<ILogger<WorkersService>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());
            
            _localizationService.GetStringWithFormat(Arg.Any<string>(), Arg.Any<object[]>())
                .Returns(args => args.Arg<string>());

            _workersService = new WorkersService(
                _coreHelper,
                _localizationService,
                _logger);
        }

        [Test]
        public void WorkersService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_workersService, Is.Not.Null);
        }
    }
}
