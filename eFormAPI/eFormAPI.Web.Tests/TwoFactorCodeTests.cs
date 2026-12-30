using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Infrastructure.Models.Auth;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.Cache.AuthCache;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Tests;

/// <summary>
/// The second factor accepts the current code and one 30-second step either side (RFC 6238,
/// section 5.2), and nothing older or newer. The codes are computed here from the RFC, not by
/// the library AuthService uses, so the tests hold whichever library that is.
/// </summary>
[TestFixture]
public class TwoFactorCodeTests
{
    private const string Username = "jane.doe+2fa@example.com";
    private const string StoredKey = "JBSWY3DPEHPK3PXP";
    private const int StepSeconds = 30;

    private EformUser _user;
    private AuthService _authService;

    [SetUp]
    public void SetUp()
    {
        _user = new EformUser
        {
            Id = 7,
            UserName = Username,
            Email = Username,
            EmailConfirmed = true,
            IsActive = true,
            TwoFactorEnabled = true,
            IsGoogleAuthenticatorEnabled = true,
            GoogleAuthenticatorSecretKey = StoredKey,
            TimeZone = "Europe/Copenhagen",
            Formats = "de-DE"
        };

        var userManager = Substitute.For<UserManager<EformUser>>(
            Substitute.For<IUserStore<EformUser>>(), null, null, null, null, null, null, null, null);
        userManager.FindByNameAsync(Arg.Any<string>()).Returns(_user);
        userManager.UpdateAsync(Arg.Any<EformUser>()).Returns(IdentityResult.Success);
        userManager.GetRolesAsync(Arg.Any<EformUser>()).Returns(new List<string> { EformRole.User });
        userManager.GetClaimsAsync(Arg.Any<EformUser>()).Returns(new List<Claim>());

        var signInManager = Substitute.For<SignInManager<EformUser>>(
            userManager,
            Substitute.For<IHttpContextAccessor>(),
            Substitute.For<IUserClaimsPrincipalFactory<EformUser>>(),
            null, null, null, null);
        signInManager.CheckPasswordSignInAsync(Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(SignInResult.Success);

        var userService = Substitute.For<IUserService>();
        userService.GetByUsernameAsync(Arg.Any<string>()).Returns(_user);

        var appSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
        appSettings.Value.Returns(new ApplicationSettings());

        _authService = new AuthService(
            Options.Create(new EformTokenOptions { Issuer = "test", SigningKey = new string('k', 64) }),
            Substitute.For<ILogger<AuthService>>(),
            appSettings,
            Substitute.For<RoleManager<EformRole>>(Substitute.For<IRoleStore<EformRole>>(), null, null, null, null),
            signInManager,
            userManager,
            userService,
            Substitute.For<ILocalizationService>(),
            Substitute.For<IClaimsService>(),
            Substitute.For<IAuthCacheService>());
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(1)]
    public async Task CodeWithinOneStep_IsAccepted(int steps)
    {
        var result = await LogInWithCode(StoredKey, steps);

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Model.AccessToken, Is.Not.Empty);
    }

    [TestCase(-300, TestName = "CodeFromTwoAndAHalfHoursAgo_IsRefused")]
    [TestCase(-10, TestName = "CodeFromFiveMinutesAgo_IsRefused")]
    [TestCase(-2, TestName = "CodeFromTwoStepsAgo_IsRefused")]
    [TestCase(2, TestName = "CodeFromTwoStepsAhead_IsRefused")]
    [TestCase(10, TestName = "CodeFromFiveMinutesAhead_IsRefused")]
    [TestCase(290, TestName = "CodeFromAlmostTwoAndAHalfHoursAhead_IsRefused")]
    public async Task CodeOutsideTheWindow_IsRefused(int steps)
    {
        var result = await LogInWithCode(StoredKey, steps);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Invalid code"));
    }

    [Test]
    public async Task Enrolment_GivesTheSameUrlFormat_AndAKeyThatLogsIn()
    {
        _user.GoogleAuthenticatorSecretKey = null;
        _user.IsGoogleAuthenticatorEnabled = false;

        var enrolment = await _authService.GetGoogleAuthenticator(new LoginModel { Username = Username, Password = "p" });

        Assert.That(enrolment.Success, Is.True, enrolment.Message);
        var key = enrolment.Model.PSK;
        Assert.That(key, Does.Match("^[A-Z2-7]{32}$"));
        Assert.That(_user.GoogleAuthenticatorSecretKey, Is.EqualTo(key));
        Assert.That(HttpUtility.UrlDecode(enrolment.Model.BarcodeUrl), Is.EqualTo(
            $"otpauth://totp/{WebUtility.UrlEncode(Username)}?secret={key}&issuer=EformApplication"));

        var login = await LogInWithCode(key, 0);

        Assert.That(login.Success, Is.True, login.Message);
        Assert.That(_user.IsGoogleAuthenticatorEnabled, Is.True);
    }

    private async Task<OperationDataResult<EformAuthorizeResult>> LogInWithCode(string key, int steps)
    {
        // A step that ends between here and the check would shift every offset by one.
        var millisecondsLeft = StepSeconds * 1000 - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % (StepSeconds * 1000);
        if (millisecondsLeft < 5000)
        {
            await Task.Delay((int)millisecondsLeft + 50);
        }

        var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / StepSeconds + steps;
        return await _authService.AuthenticateUser(
            new LoginModel { Username = Username, Password = "p", Code = Code(key, step) });
    }

    /// <summary>RFC 4226, section 5.3, with the time step as the counter.</summary>
    private static string Code(string key, long step)
    {
        var counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(FromBase32(key), counter);
        var offset = hash[^1] & 0x0f;
        var binary = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7fffffff;
        return (binary % 1_000_000).ToString("D6");
    }

    /// <summary>RFC 4648, section 6, for the unpadded keys used here.</summary>
    private static byte[] FromBase32(string key)
    {
        var bits = string.Concat(key.Select(c =>
            Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c), 2).PadLeft(5, '0')));
        return bits.Chunk(8).Where(b => b.Length == 8).Select(b => Convert.ToByte(new string(b), 2)).ToArray();
    }
}
