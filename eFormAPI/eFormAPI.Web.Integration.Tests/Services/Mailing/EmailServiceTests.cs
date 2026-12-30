// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services.Mailing.EmailService;
using Microsoft.Extensions.Logging;
using NSubstitute;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;

namespace eFormAPI.Web.Integration.Tests.Services.Mailing
{
    [TestFixture]
    public class EmailServiceTests : DbTestFixture
    {
        private IDbOptions<EmailSettings> _emailSettings;
        private ILogger<EmailService> _logger;
        private EmailService _emailService;

        public override void DoSetup()
        {
            _emailSettings = Substitute.For<IDbOptions<EmailSettings>>();
            _logger = Substitute.For<ILogger<EmailService>>();

            _emailSettings.Value.Returns(new EmailSettings());

            _emailService = new EmailService(_emailSettings, _logger);
        }

        [Test]
        public void EmailService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_emailService, Is.Not.Null);
        }
    }
}
