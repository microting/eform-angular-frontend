// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace eFormAPI.Web.Integration.Tests
{
    [TestFixture]
    public abstract class DbTestFixture
    {
        protected BaseDbContext DbContext;
        protected string ConnectionString;

        private void GetContext(string connectionStr)
        {

            DbContextOptionsBuilder<BaseDbContext> dbContextOptionsBuilder = new DbContextOptionsBuilder<BaseDbContext>();
            dbContextOptionsBuilder.UseMySql(connectionStr,
                    new MariaDbServerVersion(
                        ServerVersion.AutoDetect(connectionStr)),
                    b => b.EnableRetryOnFailure()
                        .UseParameterizedCollectionMode(ParameterTranslationMode.Constant));
            DbContext = new BaseDbContext(dbContextOptionsBuilder.Options);

            DbContext.Database.Migrate();
            DbContext.Database.EnsureCreated();
        }

        [SetUp]
        public async Task Setup()
        {
            ConnectionString = @"Server = 127.0.0.1; port = 3306; Database = angular-tests; user = root; password = secretpassword; Convert Zero Datetime = true;";

            GetContext(ConnectionString);

            DbContext.Database.SetCommandTimeout(300);

            try
            {
                await ClearDb();
            }
            catch
            {
                await DbContext.Database.MigrateAsync();
            }

            DoSetup();
        }

        [TearDown]
        public async Task TearDown()
        {
            await ClearDb();

            await DbContext.DisposeAsync();
        }

        private async Task ClearDb()
        {
            Console.WriteLine("ClearDb called.");
            List<string> modelNames = new List<string>
            {
                "UserTokens",
                "UserRoles",
                "UserLogins",
                "UserClaims",
                "SecurityGroups",
                "Users",
                "Roles",
                "RoleClaims",
                "GroupPermissions",
                "EformPermissions",
                "EformInGroups",
                "MenuItems",
                "Permissions",
                "SecurityGroupUsers"
            };

            foreach (var modelName in modelNames)
            {
                try
                {
                    string sqlCmd;
                    if (DbContext.Database.IsMySql())
                    {
                        sqlCmd = $"SET FOREIGN_KEY_CHECKS = 0;TRUNCATE `{"eformsdk-tests"}`.`{modelName}`";
                    }
                    else
                    {
                        sqlCmd = $"DELETE FROM [{modelName}]";
                    }
#pragma warning disable EF1000 // Possible SQL injection vulnerability.
                    await DbContext.Database.ExecuteSqlRawAsync(sqlCmd);
#pragma warning restore EF1000 // Possible SQL injection vulnerability.

                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }
        }

        public virtual void DoSetup() { }

    }
}
