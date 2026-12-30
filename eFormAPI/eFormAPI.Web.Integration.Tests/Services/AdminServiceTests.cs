// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microsoft.AspNetCore.Identity;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using eFormAPI.Web.Abstractions;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class AdminServiceTests : DbTestFixture
    {
        private ILogger<AdminService> _logger;
#pragma warning disable NUnit1032
        private UserManager<EformUser> _userManager;
#pragma warning restore NUnit1032
        private IDbOptions<ApplicationSettings> _appSettings;
        private IUserService _userService;
        private ILocalizationService _localizationService;
        private IEFormCoreService _coreHelper;
        private AdminService _adminService;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<AdminService>>();
            var store = Substitute.For<IUserStore<EformUser>>();
            _userManager = Substitute.For<UserManager<EformUser>>(store, null, null, null, null, null, null, null, null);
            _appSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
            _userService = Substitute.For<IUserService>();
            _localizationService = Substitute.For<ILocalizationService>();
            _coreHelper = Substitute.For<IEFormCoreService>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _appSettings.Value.Returns(new ApplicationSettings());

            _adminService = new AdminService(
                _logger,
                _userManager,
                _appSettings,
                _userService,
                _localizationService,
                DbContext,
                _coreHelper);
        }

        [Test]
        public void AdminService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_adminService, Is.Not.Null);
        }
    }
}
