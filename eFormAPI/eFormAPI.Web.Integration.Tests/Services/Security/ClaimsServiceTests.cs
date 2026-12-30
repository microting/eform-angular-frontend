// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using eFormAPI.Web.Services.Security;
using Microsoft.Extensions.Logging;
using NSubstitute;
using eFormAPI.Web.Services.Cache.AuthCache;

namespace eFormAPI.Web.Integration.Tests.Services.Security
{
    [TestFixture]
    public class ClaimsServiceTests : DbTestFixture
    {
        private IAuthCacheService _authCacheService;
        private ILogger<ClaimsService> _logger;
        private ClaimsService _claimsService;

        public override void DoSetup()
        {
            _authCacheService = Substitute.For<IAuthCacheService>();
            _logger = Substitute.For<ILogger<ClaimsService>>();

            _claimsService = new ClaimsService(
                DbContext,
                _authCacheService,
                _logger);
        }

        [Test]
        public void ClaimsService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_claimsService, Is.Not.Null);
        }
    }
}
