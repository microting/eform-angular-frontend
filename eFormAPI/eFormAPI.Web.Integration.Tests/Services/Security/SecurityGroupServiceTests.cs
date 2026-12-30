// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services.Security;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;

namespace eFormAPI.Web.Integration.Tests.Services.Security
{
    [TestFixture]
    public class SecurityGroupServiceTests : DbTestFixture
    {
        private ILogger<SecurityGroupService> _logger;
        private ILocalizationService _localizationService;
        private IClaimsService _claimsService;
        private SecurityGroupService _securityGroupService;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<SecurityGroupService>>();
            _localizationService = Substitute.For<ILocalizationService>();
            _claimsService = Substitute.For<IClaimsService>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _securityGroupService = new SecurityGroupService(
                DbContext,
                _logger,
                _localizationService,
                _claimsService);
        }

        [Test]
        public void SecurityGroupService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_securityGroupService, Is.Not.Null);
        }
    }
}
