// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using NUnit.Framework;
using System;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;

namespace eFormAPI.Web.Tests
{
    [TestFixture]
    public class UsersTest : DbTestFixture
    {

        public override void DoSetup()
        {

        }

        [Test]
        public void EformInGroupTest_CreateEformInGroup_ShouldCreatEformInGroup()
        {
            // Arrange
            EformUser eformUser = new EformUser();
            eformUser.Email = Guid.NewGuid().ToString();
            eformUser.FirstName = Guid.NewGuid().ToString();
            eformUser.LastName = Guid.NewGuid().ToString();

            DbContext.Users.Add(eformUser);
            DbContext.SaveChanges();

            // Act

            EformUser foundeformUser = DbContext.Users.Find(eformUser.Id);

            // Assert
            Assert.That(foundeformUser, Is.Not.Null);
            Assert.That(eformUser.FirstName, Is.EqualTo(foundeformUser.FirstName));

        }
    }
}
