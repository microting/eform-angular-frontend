// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services;
using NSubstitute;
using Microsoft.Extensions.Localization;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class LocalizationServiceTests : DbTestFixture
    {
        private IStringLocalizerFactory _factory;
        private LocalizationService _localizationService;

        public override void DoSetup()
        {
            _factory = Substitute.For<IStringLocalizerFactory>();
            var localizer = Substitute.For<IStringLocalizer>();

            // Setup the factory to return our mock localizer
            _factory.Create(Arg.Any<string>(), Arg.Any<string>())
                .Returns(localizer);

            // Setup the localizer to return the key as the value
            localizer[Arg.Any<string>()]
                .Returns(args => new LocalizedString(args.Arg<string>(), args.Arg<string>()));

            _localizationService = new LocalizationService(_factory);
        }

        [Test]
        public void LocalizationService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_localizationService, Is.Not.Null);
        }

        [Test]
        public void GetString_WithValidKey_ReturnsValue()
        {
            // Arrange
            var key = "TestKey";

            // Act
            var result = _localizationService.GetString(key);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.EqualTo(key));
        }

        [Test]
        public void GetString_WithNullKey_ReturnsNull()
        {
            // Act
            var result = _localizationService.GetString(null);

            // Assert
            Assert.That(result, Is.Null);
        }

        [Test]
        public void GetString_WithEmptyKey_ReturnsEmpty()
        {
            // Act
            var result = _localizationService.GetString("");

            // Assert
            Assert.That(result, Is.Empty);
        }
    }
}
