// Copyright (c) 2007 - 2026 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Hosting
{
    [TestFixture]
    public class DbOptionsTests : DbTestFixture
    {
        // EformAngularFrontendBase 10.0.41 deletes the ApplicationSettings:UserbackToken
        // row, so the property binds as null. Saving the other settings (as the initial
        // connection-string setup does) must still work.
        [Test]
        public async Task UpdateDb_WithANullStringSetting_SavesTheOtherSettings()
        {
            const string key = "ApplicationSettings:DefaultLocale";
            // ClearDb does not reset ConfigurationValues, so the row is put back afterwards.
            var original = await DbContext.ConfigurationValues.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == key);
            await SetRow(key, "en-US");
            try
            {
                var monitor = Substitute.For<IOptionsMonitor<ApplicationSettings>>();
                monitor.CurrentValue.Returns(new ApplicationSettings
                {
                    DefaultLocale = "en-US",
                    SiteLink = "",
                    SecurityCode = "",
                    DefaultPassword = "",
                    UserbackToken = null
                });
                var options = new DbOptions<ApplicationSettings>(monitor);

                await options.UpdateDb(x => x.DefaultLocale = "da-DK", DbContext);

                var saved = await DbContext.ConfigurationValues.AsNoTracking()
                    .SingleAsync(x => x.Id == key);
                Assert.That(saved.Value, Is.EqualTo("da-DK"));
            }
            finally
            {
                if (original == null)
                {
                    await DbContext.ConfigurationValues.Where(x => x.Id == key).ExecuteDeleteAsync();
                }
                else
                {
                    await SetRow(key, original.Value);
                }
            }
        }

        private async Task SetRow(string key, string value)
        {
            var row = await DbContext.ConfigurationValues.SingleOrDefaultAsync(x => x.Id == key);
            if (row == null)
            {
                DbContext.ConfigurationValues.Add(new EformConfigurationValue { Id = key, Value = value });
            }
            else
            {
                row.Value = value;
            }
            await DbContext.SaveChangesAsync();
        }
    }
}
