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
    public class EntitySelectServiceTests : DbTestFixture
    {
        private IEFormCoreService _coreHelper;
        private ILocalizationService _localizationService;
        private ILogger<EntitySelectService> _logger;
        private EntitySelectService _entitySelectService;

        public override void DoSetup()
        {
            _coreHelper = Substitute.For<IEFormCoreService>();
            _localizationService = Substitute.For<ILocalizationService>();
            _logger = Substitute.For<ILogger<EntitySelectService>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _entitySelectService = new EntitySelectService(
                DbContext,
                _localizationService,
                _coreHelper,
                _logger);
        }

        [Test]
        public void EntitySelectService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_entitySelectService, Is.Not.Null);
        }
    }
}
