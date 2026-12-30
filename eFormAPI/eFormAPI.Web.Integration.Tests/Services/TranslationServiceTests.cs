// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Microsoft.Extensions.Options;
using eFormAPI.Web.Infrastructure.Models;
using NUnit.Framework;
using eFormAPI.Web.Services;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class TranslationServiceTests : DbTestFixture
    {
        private TranslationService _translationService;

        public override void DoSetup()
        {
            _translationService = new TranslationService(Options.Create(new GoogleTranslateOptions()));
        }

        [Test]
        public void TranslationService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_translationService, Is.Not.Null);
        }
    }
}
