// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.


namespace eFormAPI.Web.Hosting.Settings;

using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Factories;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Seed.SeedItems;
using Castle.Core.Internal;
using Microsoft.Extensions.Configuration;
using Microting.eFormApi.BasePn.Infrastructure.Delegates;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;

public class EfConfigurationProvider : ConfigurationProvider
{
    private readonly string _connectionString;

    public EfConfigurationProvider(string connectionString)
    {
        _connectionString = connectionString;
        ReloadDbConfigurationDelegates.ReloadDbConfigurationDelegate += ReloadConfiguration;
    }

    private void ReloadConfiguration()
    {
        Load();
        OnReload();
    }

    // Load config data from EF DB.
    public override void Load()
    {
        if (string.IsNullOrEmpty(_connectionString) || _connectionString == "...")
        {
            var seedData = ConfigurationSeed.Data;
            Data = seedData.ToDictionary(
                item => item.Id,
                item => item.Value);
        }
        else
        {
            var contextFactory = new BaseDbContextFactory();
            using (var dbContext = contextFactory.CreateDbContext(new[] {_connectionString}))
            {
                if (dbContext.Database.GetPendingMigrations().Any())
                {
                    Log.LogEvent("Migrating Angular DB");
                    dbContext.Database.Migrate();
                }
                Data = dbContext.ConfigurationValues
                    .AsNoTracking()
                    .ToDictionary(c => c.Id, c => c.Value);
            }
        }
    }
}