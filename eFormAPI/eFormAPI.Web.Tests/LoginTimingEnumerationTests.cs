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

    public enum Account { Unknown, WrongPassword, LockedOut, Inactive }

    public enum Endpoint { Token, GoogleAuthKey }

    private void Given(Account account)
    {
        var user = account == Account.Unknown ? null : ExistingUser();
        if (user != null)
        {
            user.PasswordHash = _hasher.HashPassword(user, "the-account-phrase");
            user.IsActive = account != Account.Inactive;
        }

        var locked = account == Account.LockedOut;
        _userService.GetByUsernameAsync(Arg.Any<string>()).Returns(user);
        _userManager.FindByNameAsync(Arg.Any<string>()).Returns(user);
        _userManager.IsLockedOutAsync(Arg.Any<EformUser>()).Returns(locked);
        // Behaves like the stock check: a locked account is refused before any hash,
        // every other account costs one verification of its own hash.
        _signInManager.CheckPasswordSignInAsync(Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(call =>
            {
                if (locked)
                {
                    return SignInResult.LockedOut;
                }

                var checkedUser = call.Arg<EformUser>();
                return _hasher.VerifyHashedPassword(checkedUser, checkedUser.PasswordHash, call.ArgAt<string>(1))
                       == PasswordVerificationResult.Failed
                    ? SignInResult.Failed
                    : SignInResult.Success;
            });
    }

    private async Task<string> Call(Endpoint endpoint, LoginModel login) => endpoint == Endpoint.Token
        ? JsonSerializer.Serialize(await _authService.AuthenticateUser(login))
        : JsonSerializer.Serialize(await _authService.GetGoogleAuthenticator(login));

    [Test]
    public async Task EveryRefusal_CostsExactlyOneVerification(
        [Values] Endpoint endpoint, [Values] Account account)
    {
        Given(account);

        await Call(endpoint, Login());

        Assert.That(_hasher.Verifications, Is.EqualTo(1),
            "every refusal must cost one hash verification, or response time tells the accounts apart");
    }

    [Test]
    public async Task EveryRefusal_AnswersLikeAnUnknownUsername(
        [Values] Endpoint endpoint, [Values(Account.WrongPassword, Account.LockedOut, Account.Inactive)] Account account)
    {
        Given(account);
        var refused = await Call(endpoint, Login());

        Given(Account.Unknown);
        var unknown = await Call(endpoint, Login());

        Assert.That(refused, Is.EqualTo(unknown));
    }

    [Test]
    public async Task LockedOutAccount_IsNotCheckedOrCounted([Values] Endpoint endpoint)
    {
        Given(Account.LockedOut);

        await Call(endpoint, Login());

        // The stock check refuses a locked account without counting a failure, so skipping it
        // leaves lockout counting exactly as it was.
        await _signInManager.DidNotReceive()
            .CheckPasswordSignInAsync(Arg.Any<EformUser>(), Arg.Any<string>(), Arg.Any<bool>());
        await _userManager.DidNotReceive().AccessFailedAsync(Arg.Any<EformUser>());
    }

    [Test]
    public async Task ExistingAccount_IsNotAlsoVerifiedAgainstTheDummyHash([Values] Endpoint endpoint)
    {
        Given(Account.WrongPassword);

        await Call(endpoint, Login());

        // One verification, and it is the sign-in manager's; a second, dummy one would make
        // existing usernames the slow ones instead.
        Assert.That(_hasher.Verifications, Is.EqualTo(1));
        await _signInManager.Received(1).CheckPasswordSignInAsync(Arg.Any<EformUser>(), Guess, true);
    }

    // Only the 2FA-key endpoint: the login refuses an empty password before any lookup,
    // the same way for every username.
    [Test]
    public async Task GetGoogleAuthenticator_UnknownUsernameWithoutPassword_StillRefusesQuietly()
    {
        Given(Account.Unknown);

        var result = await _authService.GetGoogleAuthenticator(Login(guess: null));

        Assert.That(result.Success, Is.False);
        Assert.That(_hasher.Verifications, Is.EqualTo(1));
    }
}
