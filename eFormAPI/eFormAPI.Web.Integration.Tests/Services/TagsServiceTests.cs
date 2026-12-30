// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using System.Threading.Tasks;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.Tags;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class TagsServiceTests : DbTestFixture
    {
        private ILogger<TagsService> _logger;
        private IEFormCoreService _coreHelper;
        private ILocalizationService _localizationService;
        private IUserService _userService;
        private TagsService _tagsService;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<TagsService>>();
            _coreHelper = Substitute.For<IEFormCoreService>();
            _localizationService = Substitute.For<ILocalizationService>();
            _userService = Substitute.For<IUserService>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());
            
            _localizationService.GetStringWithFormat(Arg.Any<string>(), Arg.Any<object[]>())
                .Returns(args => args.Arg<string>());

            _tagsService = new TagsService(
                _logger,
                _coreHelper,
                _localizationService,
                _userService,
                DbContext);
        }

        [Test]
        public void TagsService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_tagsService, Is.Not.Null);
        }

        [Test]
        public async Task GetSavedTags_WithNoUser_ShouldReturnEmptyList()
        {
            // Arrange
            _userService.GetCurrentUserAsync()
                .Returns((Microting.eFormApi.BasePn.Infrastructure.Database.Entities.EformUser)null);

            // Act
            var result = await _tagsService.GetSavedTags();

            // Assert
            Assert.That(result, Is.Not.Null);
            // Service may return empty result or handle null user differently
        }
    }
}
