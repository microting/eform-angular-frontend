/*
The MIT License (MIT)

Copyright (c) 2007 - 2021 Microting A/S

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.Cache.AuthCache;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services
{
    /// <summary>
    /// #8274: a phone-only login user (UserName = E.164, Email = synthetic) signs in with its
    /// number as typed: local (`20 00 00 01`) or E.164. The phone lookup is a fallback that runs
    /// only after the normal username/e-mail lookup found nobody, so every existing login keeps
    /// its exact meaning, and an unknown number costs the same dummy hash as an unknown user.
    ///
    /// Pure unit tests like AuthServiceDisabledAccountTests: every collaborator is a
    /// substitute and nothing touches the database.
    /// </summary>
    [TestFixture]
    public class AuthServicePhoneLoginTests
    {
        private const string E164 = "+4520000001";
        private const string GenericMessageKey = "UserNameOrPasswordIncorrect";

        // Made at runtime: no credential-shaped literal in the source.
        private static readonly string Passphrase = Guid.NewGuid().ToString("N");

        /// <summary>A real hasher that counts verifications. One iteration keeps the tests fast.</summary>
        private sealed class CountingHasher() : PasswordHasher<EformUser>(
            Options.Create(new PasswordHasherOptions { IterationCount = 1 }))
        {
            public int Verifications;

            public override PasswordVerificationResult VerifyHashedPassword(EformUser user, string hashedPassword,
                string providedPassword)
            {
                Interlocked.Increment(ref Verifications);
                return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
            }
        }

        private CountingHasher _hasher;
        private IUserService _userService;
        private SignInManager<EformUser> _signInManager;
#pragma warning disable NUnit1032
        private UserManager<EformUser> _userManager;
#pragma warning restore NUnit1032
        private AuthService _authService;

        [SetUp]
        public void Setup()
        {
            _hasher = new CountingHasher();
            var tokenOptions = Substitute.For<IOptions<EformTokenOptions>>();
            var appSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
            var localizationService = Substitute.For<ILocalizationService>();

            _userService = Substitute.For<IUserService>();
            _userManager = Substitute.For<UserManager<EformUser>>(
                Substitute.For<IUserStore<EformUser>>(), null, _hasher, null, null, null, null, null, null);
            _signInManager = Substitute.For<SignInManager<EformUser>>(
                _userManager,
                Substitute.For<Microsoft.AspNetCore.Http.IHttpContextAccessor>(),
                Substitute.For<IUserClaimsPrincipalFactory<EformUser>>(),
                null, null, null, null);

            localizationService.GetString(Arg.Any<string>()).Returns(args => args.Arg<string>());
            tokenOptions.Value.Returns(new EformTokenOptions
            {
                SigningKey = "test-signing-key-that-is-long-enough-for-hmac-sha256",
                Issuer = "tests"
            });
            appSettings.Value.Returns(new ApplicationSettings());

            // Nobody is found unless a test says so.
            _userService.GetByUsernameAsync(Arg.Any<string>()).Returns((EformUser)null);
            _userManager.FindByNameAsync(Arg.Any<string>()).Returns((EformUser)null);
            _userManager.GetRolesAsync(Arg.Any<EformUser>()).Returns(new List<string> { "user" });
            _signInManager.CheckPasswordSignInAsync(Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>())
                .Returns(args => args.ArgAt<string>(1) == Passphrase ? SignInResult.Success : SignInResult.Failed);

            _authService = new AuthService(
                tokenOptions,
                Substitute.For<ILogger<AuthService>>(),
                appSettings,
                Substitute.For<RoleManager<EformRole>>(
                    Substitute.For<IRoleStore<EformRole>>(), null, null, null, null),
                _signInManager,
                _userManager,
                _userService,
                localizationService,
                Substitute.For<IClaimsService>(),
                Substitute.For<IAuthCacheService>());
        }

        private static EformUser PhoneOnlyUser(bool isActive = true) => new()
        {
            Id = 7,
            UserName = E164,
            Email = PhoneOnlyLogin.SyntheticEmail(E164),
            EmailConfirmed = true,
            IsActive = isActive
        };

        private static LoginModel Login(string username) => new() { Username = username, Password = Passphrase };

        private void GivenPhoneOnlyUser(EformUser user) =>
            _userManager.FindByNameAsync(E164).Returns(user);

        [Test]
        public async Task Login_ByLocalPhone_FindsPhoneOnlyUser()
        {
            var user = PhoneOnlyUser();
            GivenPhoneOnlyUser(user);

            var result = await _authService.AuthenticateUser(Login("20 00 00 01"));

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(result.Model.Id, Is.EqualTo(user.Id));
            Assert.That(result.Model.AccessToken, Is.Not.Empty);
            // The normal lookup ran first, with the text as typed.
            await _userService.Received(1).GetByUsernameAsync("20 00 00 01");
        }

        [Test]
        public async Task Login_ByE164_FindsPhoneOnlyUser()
        {
            // E.164 is the UserName itself, so the normal lookup finds it; no fallback needed.
            var user = PhoneOnlyUser();
            _userService.GetByUsernameAsync(E164).Returns(user);

            var result = await _authService.AuthenticateUser(Login(E164));

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(result.Model.Id, Is.EqualTo(user.Id));
            await _userManager.DidNotReceive().FindByNameAsync(Arg.Any<string>());
        }

        [Test]
        public async Task Login_ByE164WithInternationalPrefix_FindsPhoneOnlyUser()
        {
            var user = PhoneOnlyUser();
            GivenPhoneOnlyUser(user);

            var result = await _authService.AuthenticateUser(Login("004520000001"));

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(result.Model.Id, Is.EqualTo(user.Id));
        }

        [Test]
        public async Task Login_ExactUserNameWins_OverPhoneFallback()
        {
            var legacy = new EformUser
            {
                Id = 3,
                UserName = "20000001",
                Email = "jane.doe@example.org",
                EmailConfirmed = true,
                IsActive = true
            };
            _userService.GetByUsernameAsync("20000001").Returns(legacy);
            GivenPhoneOnlyUser(PhoneOnlyUser());

            var result = await _authService.AuthenticateUser(Login("20000001"));

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(result.Model.Id, Is.EqualTo(legacy.Id), "the legacy user whose UserName is the text wins");
            await _userManager.DidNotReceive().FindByNameAsync(Arg.Any<string>());
        }

        [Test]
        public async Task Login_Email_Unchanged()
        {
            var user = new EformUser
            {
                Id = 5,
                UserName = "jane.doe@example.org",
                Email = "jane.doe@example.org",
                EmailConfirmed = true,
                IsActive = true
            };
            _userService.GetByUsernameAsync("jane.doe@example.org").Returns(user);

            var result = await _authService.AuthenticateUser(Login("jane.doe@example.org"));
            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(result.Model.Id, Is.EqualTo(user.Id));

            // An unknown e-mail never reaches the phone path either.
            await _authService.AuthenticateUser(Login("john.doe@example.org"));
            await _userManager.DidNotReceive().FindByNameAsync(Arg.Any<string>());
        }

        [Test]
        public async Task Login_UnknownPhone_DummyHashAndInvalid()
        {
            var unknownPhone = await _authService.AuthenticateUser(Login("20 00 00 02"));
            var phoneVerifications = _hasher.Verifications;
            var unknownUser = await _authService.AuthenticateUser(Login("john.doe@example.org"));

            Assert.That(unknownPhone.Success, Is.False);
            Assert.That(unknownPhone.Message, Is.EqualTo(GenericMessageKey));
            Assert.That(unknownPhone.Message, Is.EqualTo(unknownUser.Message));
            Assert.That(phoneVerifications, Is.EqualTo(1), "an unknown number pays the dummy hash once");
            Assert.That(_hasher.Verifications, Is.EqualTo(2), "an unknown user pays the same");
            await _userManager.Received(1).FindByNameAsync("+4520000002");
            await _signInManager.DidNotReceive().CheckPasswordSignInAsync(
                Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>());
        }

        [Test]
        public async Task Login_PhoneOnly_Inactive_Refused()
        {
            GivenPhoneOnlyUser(PhoneOnlyUser(isActive: false));

            var result = await _authService.AuthenticateUser(Login("20000001"));

            Assert.That(result.Success, Is.False);
            Assert.That(result.Message, Is.EqualTo(GenericMessageKey));
            // Refused after the password check, like any disabled account (timing).
            await _signInManager.Received(1).CheckPasswordSignInAsync(
                Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>());
        }

        [Test]
        public async Task Login_PhoneOnly_WrongPassword_Refused()
        {
            GivenPhoneOnlyUser(PhoneOnlyUser());

            var result = await _authService.AuthenticateUser(
                new LoginModel { Username = "20000001", Password = Guid.NewGuid().ToString("N") });

            Assert.That(result.Success, Is.False);
            Assert.That(result.Message, Is.EqualTo(GenericMessageKey));
        }

        [Test]
        public async Task Login_TypedSyntheticAddress_DoesNotRenamePhoneOnlyUser()
        {
            // UserService.GetByUsernameAsync's e-mail fallback renames the user it finds to the typed
            // text and saves, before any password check. The synthetic address must never reach it.
            var user = PhoneOnlyUser();
            var synthetic = user.Email;
            _userService.GetByUsernameAsync(synthetic).Returns(_ =>
            {
                user.UserName = synthetic;
                return user;
            });

            var result = await _authService.AuthenticateUser(Login(synthetic));

            Assert.That(result.Success, Is.False);
            Assert.That(result.Message, Is.EqualTo(GenericMessageKey));
            Assert.That(user.UserName, Is.EqualTo(E164), "the login stays the number");
            await _userService.DidNotReceive().GetByUsernameAsync(Arg.Any<string>());
            await _userManager.DidNotReceive().UpdateAsync(Arg.Any<EformUser>());
            Assert.That(_hasher.Verifications, Is.EqualTo(1), "refused like an unknown user: dummy hash paid");
        }

        [Test]
        public async Task Login_PhoneOnly_LockedOut_DummyHashAndInvalid()
        {
            var user = PhoneOnlyUser();
            GivenPhoneOnlyUser(user);
            _userManager.IsLockedOutAsync(user).Returns(true);

            var result = await _authService.AuthenticateUser(Login("20 00 00 01"));

            Assert.That(result.Success, Is.False);
            Assert.That(result.Message, Is.EqualTo(GenericMessageKey));
            await _userManager.Received(1).FindByNameAsync(E164);
            Assert.That(_hasher.Verifications, Is.EqualTo(1), "a locked account pays the dummy hash");
            await _signInManager.DidNotReceive().CheckPasswordSignInAsync(
                Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>());
        }

        [Test]
        public async Task Login_PhoneOnly_NotConfirmed_NeverShowsSyntheticAddress()
        {
            var user = PhoneOnlyUser();
            user.EmailConfirmed = false;
            GivenPhoneOnlyUser(user);

            var result = await _authService.AuthenticateUser(Login("20000001"));

            Assert.That(result.Success, Is.False);
            Assert.That(result.Message, Does.Not.Contain(PhoneOnlyLogin.Domain));
            Assert.That(result.Message, Does.Contain(E164));
        }

        [Test]
        public async Task GoogleAuthenticatorKey_ByPhone_Works()
        {
            var user = PhoneOnlyUser();
            _userManager.FindByNameAsync("20 00 00 01").Returns((EformUser)null);
            GivenPhoneOnlyUser(user);

            var result = await _authService.GetGoogleAuthenticator(Login("20 00 00 01"));

            Assert.That(result.Success, Is.True, result.Message);
            await _signInManager.Received(1).CheckPasswordSignInAsync(user, Passphrase, true);
        }

        [Test]
        public async Task GoogleAuthenticatorKey_UnknownPhone_DummyHashAndInvalid()
        {
            var result = await _authService.GetGoogleAuthenticator(Login("20 00 00 02"));

            Assert.That(result.Success, Is.False);
            Assert.That(result.Message, Is.EqualTo(GenericMessageKey));
            Assert.That(_hasher.Verifications, Is.EqualTo(1));
        }

        [Test]
        public async Task GoogleAuthenticatorKey_ExactUserNameWins_OverPhoneFallback()
        {
            var legacy = new EformUser { Id = 3, UserName = "20000001", EmailConfirmed = true, IsActive = true };
            _userManager.FindByNameAsync("20000001").Returns(legacy);
            GivenPhoneOnlyUser(PhoneOnlyUser());

            await _authService.GetGoogleAuthenticator(Login("20000001"));

            await _signInManager.Received(1).CheckPasswordSignInAsync(legacy, Passphrase, true);
            await _userManager.DidNotReceive().FindByNameAsync(E164);
        }
    }
}
