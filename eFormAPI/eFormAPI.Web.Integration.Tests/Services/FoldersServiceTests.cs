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
    public class FoldersServiceTests : DbTestFixture
    {
        private IEFormCoreService _coreHelper;
        private ILocalizationService _localizationService;
        private IUserService _userService;
        private ILogger<FoldersService> _logger;
        private FoldersService _foldersService;

        public override void DoSetup()
        {
            _coreHelper = Substitute.For<IEFormCoreService>();
            _localizationService = Substitute.For<ILocalizationService>();
            _userService = Substitute.For<IUserService>();
            _logger = Substitute.For<ILogger<FoldersService>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _foldersService = new FoldersService(
                _coreHelper,
                _localizationService,
                _userService,
                _logger);
        }

        [Test]
        public void FoldersService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_foldersService, Is.Not.Null);
        }
    }
}
