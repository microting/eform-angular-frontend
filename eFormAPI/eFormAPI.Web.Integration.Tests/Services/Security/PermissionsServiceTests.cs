// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services.Security;
using Microsoft.Extensions.Logging;
using NSubstitute;
using eFormAPI.Web.Abstractions;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions.Security;

namespace eFormAPI.Web.Integration.Tests.Services.Security
{
    [TestFixture]
    public class PermissionsServiceTests : DbTestFixture
    {
        private ILocalizationService _localizationService;
        private ILogger<PermissionsService> _logger;
        private IClaimsService _claimsService;
        private PermissionsService _permissionsService;

        public override void DoSetup()
        {
            _localizationService = Substitute.For<ILocalizationService>();
            _logger = Substitute.For<ILogger<PermissionsService>>();
            _claimsService = Substitute.For<IClaimsService>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _permissionsService = new PermissionsService(
                DbContext,
                _localizationService,
                _logger,
                _claimsService);
        }

        [Test]
        public void PermissionsService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_permissionsService, Is.Not.Null);
        }
    }
}
