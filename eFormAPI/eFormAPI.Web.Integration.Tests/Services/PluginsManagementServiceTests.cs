// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;
using System;
using System.Net.Http;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Infrastructure.Models.Settings.Plugins;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class PluginsManagementServiceTests : DbTestFixture
    {
        private ILocalizationService _localizationService;
        private ILogger<PluginsManagementService> _logger;
        private IHttpClientFactory _httpClientFactory;
        private IServiceProvider _serviceProvider;
        private IDbOptions<PluginStoreSettings> _options;
        private PluginsManagementService _pluginsManagementService;

        public override void DoSetup()
        {
            _localizationService = Substitute.For<ILocalizationService>();
            _logger = Substitute.For<ILogger<PluginsManagementService>>();
            _httpClientFactory = Substitute.For<IHttpClientFactory>();
            _serviceProvider = Substitute.For<IServiceProvider>();
            _options = Substitute.For<IDbOptions<PluginStoreSettings>>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _options.Value.Returns(new PluginStoreSettings());

            _pluginsManagementService = new PluginsManagementService(
                DbContext,
                _localizationService,
                _logger,
                _httpClientFactory,
                _serviceProvider,
                _options);
        }

        [Test]
        public void PluginsManagementService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_pluginsManagementService, Is.Not.Null);
        }
    }
}
