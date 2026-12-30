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
using Microsoft.AspNetCore.Http;

namespace eFormAPI.Web.Integration.Tests.Services.Security
{
    [TestFixture]
    public class EformGroupServiceTests : DbTestFixture
    {
        private ILogger<EformGroupService> _logger;
        private ILocalizationService _localizationService;
        private IEFormCoreService _coreHelper;
        private IUserService _userService;
        private IHttpContextAccessor _httpContextAccessor;
        private EformGroupService _eformGroupService;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<EformGroupService>>();
            _localizationService = Substitute.For<ILocalizationService>();
            _coreHelper = Substitute.For<IEFormCoreService>();
            _userService = Substitute.For<IUserService>();
            _httpContextAccessor = Substitute.For<IHttpContextAccessor>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _eformGroupService = new EformGroupService(
                _logger,
                DbContext,
                _localizationService,
                _coreHelper,
                _userService,
                _httpContextAccessor);
        }

        [Test]
        public void EformGroupService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_eformGroupService, Is.Not.Null);
        }
    }
}
