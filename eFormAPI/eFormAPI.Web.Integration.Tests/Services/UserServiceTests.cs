// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using NUnit.Framework;
using System;
using System.Threading.Tasks;
using eFormAPI.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using NSubstitute;
using Microting.eFormApi.BasePn.Abstractions;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class UserServiceTests : DbTestFixture
    {
#pragma warning disable NUnit1032
        private UserManager<EformUser> _userManager;
#pragma warning restore NUnit1032
        private IHttpContextAccessor _httpAccessor;
        private IEFormCoreService _coreHelper;
        private UserService _userService;

        public override void DoSetup()
        {
            var store = Substitute.For<IUserStore<EformUser>>();
            _userManager = Substitute.For<UserManager<EformUser>>(store, null, null, null, null, null, null, null, null);
            _httpAccessor = Substitute.For<IHttpContextAccessor>();
            _coreHelper = Substitute.For<IEFormCoreService>();

            _userService = new UserService(
                DbContext,
                _userManager,
                _httpAccessor,
                _coreHelper);
        }

        [Test]
        public async Task GetByIdAsync_WithValidId_ShouldReturnUser()
        {
            // Arrange
            var user = new EformUser
            {
                Email = "test@example.com",
                FirstName = "Test",
                LastName = "User",
                UserName = "testuser"
            };
            DbContext.Users.Add(user);
            await DbContext.SaveChangesAsync();

            // Act
            var result = await _userService.GetByIdAsync(user.Id);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Id, Is.EqualTo(user.Id));
            Assert.That(result.Email, Is.EqualTo(user.Email));
        }

        [Test]
        public async Task GetByIdAsync_WithInvalidId_ShouldReturnNull()
        {
            // Act
            var result = await _userService.GetByIdAsync(999);

            // Assert
            Assert.That(result, Is.Null);
        }

        [Test]
        public async Task GetByUsernameAsync_WithValidUsername_ShouldReturnUser()
        {
            // Arrange
            var user = new EformUser
            {
                Email = "test@example.com",
                FirstName = "Test",
                LastName = "User",
                UserName = "testuser"
            };
            DbContext.Users.Add(user);
            await DbContext.SaveChangesAsync();

            // Act
            var result = await _userService.GetByUsernameAsync("testuser");

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.UserName, Is.EqualTo(user.UserName));
        }

        [Test]
        public async Task GetByUsernameAsync_WithEmail_ShouldReturnUser()
        {
            // Arrange
            var user = new EformUser
            {
                Email = "test@example.com",
                FirstName = "Test",
                LastName = "User",
                UserName = "differentusername"
            };
            DbContext.Users.Add(user);
            await DbContext.SaveChangesAsync();

            // Mock is needed because GetByUsernameAsync calls UpdateAsync when finding user by email
            _userManager.UpdateAsync(Arg.Any<EformUser>())
                .Returns(IdentityResult.Success);

            // Act
            var result = await _userService.GetByUsernameAsync("test@example.com");

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Email, Is.EqualTo(user.Email));
        }

        [Test]
        public async Task GetByUsernameAsync_WithInvalidUsername_ShouldReturnNull()
        {
            // Act
            var result = await _userService.GetByUsernameAsync("nonexistentuser");

            // Assert
            Assert.That(result, Is.Null);
        }
    }
}
