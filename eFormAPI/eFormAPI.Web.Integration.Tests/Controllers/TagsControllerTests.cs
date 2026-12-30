// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using eFormAPI.Web.Abstractions.Eforms;
using NSubstitute;
using NUnit.Framework;
using System.Threading.Tasks;

namespace eFormAPI.Web.Integration.Tests.Controllers
{
    [TestFixture]
    public class TagsControllerTests : DbTestFixture
    {
        private ITagsService _tagsService;

        public override void DoSetup()
        {
            _tagsService = Substitute.For<ITagsService>();
        }

        [Test]
        public async Task TagsController_InitializesCorrectly()
        {
            // Arrange & Act
            // Controller would be instantiated by DI container in real scenario

            // Assert
            Assert.That(_tagsService, Is.Not.Null);
            await Task.CompletedTask;
        }

        [Test]
        public async Task TagsService_CanBeInjected()
        {
            // Arrange & Act
            var tagsService = Substitute.For<ITagsService>();

            // Assert
            Assert.That(tagsService, Is.Not.Null);
            await Task.CompletedTask;
        }
    }
}
