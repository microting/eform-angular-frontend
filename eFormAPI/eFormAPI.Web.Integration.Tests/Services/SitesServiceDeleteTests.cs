// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System.Threading.Tasks;
using NUnit.Framework;
using eFormAPI.Web.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Integration.Tests.Services
{
    /// <summary>
    /// The first-user delete rule on Advanced &gt; Sites, which removes the same Site row.
    /// </summary>
    [TestFixture]
    public class SitesServiceDeleteTests : FirstUserOnlyDeleteTestsBase
    {
        protected override Task<OperationResult> DeleteAsync(int id) =>
            new SitesService(
                CoreHelper,
                LocalizationService,
                UserService,
                Substitute.For<ILogger<SitesService>>()).Delete(id);

        protected override string SdkFailureMessageKey => "SiteParamCouldNotBeDeleted";
    }
}
