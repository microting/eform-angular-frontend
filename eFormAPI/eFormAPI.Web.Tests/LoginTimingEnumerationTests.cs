using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.Cache.AuthCache;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Tests;

/// <summary>
/// #8259: an unknown username must cost the same password work as an existing one, or the
/// response time of the anonymous login endpoints tells which usernames exist. The hasher
/// is the seam: an unknown username has to reach VerifyHashedPassword exactly once, and the
/// answer it gets has to be the one a wrong password gets.
/// </summary>
[TestFixture]
public class LoginTimingEnumerationTests
{
    private const string Username = "jane.doe@example.com";
    private const string Guess = "not-the-right-phrase";

    /// <summary>A real hasher that counts verifications. One iteration keeps the tests fast.</summary>
    private sealed class CountingHasher() : PasswordHasher<EformUser>(
        Options.Create(new PasswordHasherOptions { IterationCount = 1 }))
    {
        private int _verifications;
        public int Verifications => _verifications;

        public override PasswordVerificationResult VerifyHashedPassword(EformUser user, string hashedPassword,
            string providedPassword)
        {
            Interlocked.Increment(ref _verifications);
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
    public void SetUp()
    {
        _hasher = new CountingHasher();
        _userService = Substitute.For<IUserService>();
        _userManager = Substitute.For<UserManager<EformUser>>(
            Substitute.For<IUserStore<EformUser>>(), null, _hasher, null, null, null, null, null, null);
        _signInManager = Substitute.For<SignInManager<EformUser>>(
            _userManager,
            Substitute.For<IHttpContextAccessor>(),
            Substitute.For<IUserClaimsPrincipalFactory<EformUser>>(),
            null, null, null, null);

        var localization = Substitute.For<ILocalizationService>();
        localization.GetString(Arg.Any<string>()).Returns(args => args.Arg<string>());
        var appSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
        appSettings.Value.Returns(new ApplicationSettings());

        _authService = new AuthService(
            Substitute.For<IOptions<EformTokenOptions>>(),
            Substitute.For<ILogger<AuthService>>(),
            appSettings,
            Substitute.For<RoleManager<EformRole>>(Substitute.For<IRoleStore<EformRole>>(), null, null, null, null),
            _signInManager,
            _userManager,
            _userService,
            localization,
            Substitute.For<IClaimsService>(),
            Substitute.For<IAuthCacheService>());
    }

    private static LoginModel Login(string guess = Guess) => new() { Username = Username, Password = guess };

    private static EformUser ExistingUser() => new()
    {
        Id = 7,
        UserName = Username,
        Email = Username,
        EmailConfirmed = true,
        IsActive = true
    };

    private void GivenUnknownUser()
    {
        _userService.GetByUsernameAsync(Arg.Any<string>()).Returns((EformUser)null);
        _userManager.FindByNameAsync(Arg.Any<string>()).Returns((EformUser)null);
    }

    private void GivenExistingUserWithAnotherPassword()
    {
        var user = ExistingUser();
        _userService.GetByUsernameAsync(Arg.Any<string>()).Returns(user);
        _userManager.FindByNameAsync(Arg.Any<string>()).Returns(user);
        _signInManager.CheckPasswordSignInAsync(Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(SignInResult.Failed);
    }

    [Test]
    public async Task AuthenticateUser_UnknownUsername_VerifiesOnePassword()
    {
        GivenUnknownUser();

        var result = await _authService.AuthenticateUser(Login());

        Assert.That(result.Success, Is.False);
        Assert.That(_hasher.Verifications, Is.EqualTo(1),
            "an unknown username must cost one hash verification, like an existing one");
    }

    [Test]
    public async Task GetGoogleAuthenticator_UnknownUsername_VerifiesOnePassword()
    {
        GivenUnknownUser();

        var result = await _authService.GetGoogleAuthenticator(Login());

        Assert.That(result.Success, Is.False);
        Assert.That(_hasher.Verifications, Is.EqualTo(1),
            "an unknown username must cost one hash verification, like an existing one");
    }

    [Test]
    public async Task GetGoogleAuthenticator_UnknownUsernameWithoutPassword_StillRefusesQuietly()
    {
        GivenUnknownUser();

        var result = await _authService.GetGoogleAuthenticator(Login(guess: null));

        Assert.That(result.Success, Is.False);
        Assert.That(_hasher.Verifications, Is.EqualTo(1));
    }

    [Test]
    public async Task ExistingUsername_IsNotVerifiedAgainstTheDummyHash()
    {
        GivenExistingUserWithAnotherPassword();

        await _authService.AuthenticateUser(Login());
        await _authService.GetGoogleAuthenticator(Login());

        // The sign-in manager does the real check for an existing user; a second, dummy
        // verification would make existing usernames the slow ones instead.
        Assert.That(_hasher.Verifications, Is.Zero);
        await _signInManager.Received(2).CheckPasswordSignInAsync(Arg.Any<EformUser>(), Guess, true);
    }

    [Test]
    public async Task AuthenticateUser_UnknownUsernameAndWrongPassword_GetTheSameResponse()
    {
        GivenExistingUserWithAnotherPassword();
        var wrongPassword = JsonSerializer.Serialize(await _authService.AuthenticateUser(Login()));

        GivenUnknownUser();
        var unknown = JsonSerializer.Serialize(await _authService.AuthenticateUser(Login()));

        Assert.That(unknown, Is.EqualTo(wrongPassword));
    }

    [Test]
    public async Task GetGoogleAuthenticator_UnknownUsernameAndWrongPassword_GetTheSameResponse()
    {
        GivenExistingUserWithAnotherPassword();
        var wrongPassword = JsonSerializer.Serialize(await _authService.GetGoogleAuthenticator(Login()));

        GivenUnknownUser();
        var unknown = JsonSerializer.Serialize(await _authService.GetGoogleAuthenticator(Login()));

        Assert.That(unknown, Is.EqualTo(wrongPassword));
    }
}
