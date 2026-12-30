// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services.Mailing.EmailRecipients;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;

namespace eFormAPI.Web.Integration.Tests.Services.Mailing
{
    [TestFixture]
    public class EmailRecipientsServiceTests : DbTestFixture
    {
        private ILogger<EmailRecipientsService> _logger;
        private IUserService _userService;
        private ILocalizationService _localizationService;
        private EmailRecipientsService _emailRecipientsService;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<EmailRecipientsService>>();
            _userService = Substitute.For<IUserService>();
            _localizationService = Substitute.For<ILocalizationService>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _emailRecipientsService = new EmailRecipientsService(
                _logger,
                _userService,
                _localizationService,
                DbContext);
        }

        [Test]
        public void EmailRecipientsService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_emailRecipientsService, Is.Not.Null);
        }
    }
}
