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
    public class WordServiceTests : DbTestFixture
    {
        private ILogger<WordService> _logger;
        private ILocalizationService _localizationService;
        private IEFormCoreService _coreHelper;
        private WordService _wordService;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<WordService>>();
            _localizationService = Substitute.For<ILocalizationService>();
            _coreHelper = Substitute.For<IEFormCoreService>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _wordService = new WordService(
                _logger,
                _localizationService,
                _coreHelper);
        }

        [Test]
        public void WordService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_wordService, Is.Not.Null);
        }
    }
}
