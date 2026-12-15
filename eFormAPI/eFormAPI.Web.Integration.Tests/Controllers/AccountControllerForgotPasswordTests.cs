using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Controllers;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Integration.Tests.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Controllers;

/// <summary>
/// Forgot password in central login (spec 8.7): in Central mode a user with a
/// "my.microting.com/central" link is sent to my.microting.com's reset flow; every other
/// user, and every other mode, gets the tenant's own reset mail exactly as before.
/// Real Identity store, so the link lookup is the production one.
/// </summary>
[TestFixture]
public class AccountControllerForgotPasswordTests : DbTestFixture
{
    private IAccountService _accountService;
    private ICentralIdentityClient _centralClient;
    private EmailSettings _emailSettings;
    private RecordingLogger<AccountController> _log;

    public override void DoSetup()
    {
        _accountService = Substitute.For<IAccountService>();
        _accountService.ForgotPassword(Arg.Any<ForgotPasswordModel>())
            .Returns(new OperationResult(true));
        _centralClient = Substitute.For<ICentralIdentityClient>();
        _emailSettings = new EmailSettings { SendGridKey = "configured-for-tests" };
        _log = new RecordingLogger<AccountController>();
    }

    private AccountController Controller(IdentityTestHost host, string mode, IUserService userService = null)
    {
        var identity = Substitute.For<IOptionsMonitor<IdentityModeOptions>>();
        identity.CurrentValue.Returns(new IdentityModeOptions { Mode = mode });
        return new AccountController(
            _accountService,
            Substitute.For<IEFormCoreService>(),
            userService ?? Substitute.For<IUserService>(),
            host.UserManager,
            Substitute.For<ILocalizationService>(),
            identity,
            _centralClient,
            EmailOptions(),
            _log);
    }

    private IDbOptions<EmailSettings> EmailOptions()
    {
        var options = Substitute.For<IDbOptions<EmailSettings>>();
        options.Value.Returns(_ => _emailSettings);
        return options;
    }

    [Test]
    public async Task ForgotPassword_CentralLinked_ForwardsToPortal()
    {
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, Guid.NewGuid().ToString("N"));

        var result = await Controller(host, "Central")
            .ForgotPassword(new ForgotPasswordModel { Email = user.Email }, CancellationToken.None);

        Assert.That(result.Success, Is.True);
        await _centralClient.Received(1).ForgotAsync(user.Email, Arg.Any<CancellationToken>());
        await _accountService.DidNotReceive().ForgotPassword(Arg.Any<ForgotPasswordModel>());
    }

    [Test]
    public async Task ForgotPassword_Local_UsesExistingMail()
    {
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");
        // Linked, but the tenant is Local: the link must not change anything.
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, Guid.NewGuid().ToString("N"));

        var result = await Controller(host, "Local")
            .ForgotPassword(new ForgotPasswordModel { Email = user.Email }, CancellationToken.None);

        Assert.That(result.Success, Is.True);
        await _accountService.Received(1).ForgotPassword(Arg.Is<ForgotPasswordModel>(m => m.Email == user.Email));
        await _centralClient.DidNotReceiveWithAnyArgs().ForgotAsync(default, default);
    }

    [TestCase("Shadow")]
    [TestCase("Central")]
    public async Task ForgotPassword_UnlinkedUser_UsesExistingMail(string mode)
    {
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");
        // A link of another provider is not a central account.
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicroting, "4821");

        await Controller(host, mode)
            .ForgotPassword(new ForgotPasswordModel { Email = user.Email }, CancellationToken.None);

        await _accountService.Received(1).ForgotPassword(Arg.Any<ForgotPasswordModel>());
        await _centralClient.DidNotReceiveWithAnyArgs().ForgotAsync(default, default);
    }

    [Test]
    public async Task ForgotPassword_ShadowLinked_UsesExistingMail()
    {
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, Guid.NewGuid().ToString("N"));

        await Controller(host, "Shadow")
            .ForgotPassword(new ForgotPasswordModel { Email = user.Email }, CancellationToken.None);

        await _accountService.Received(1).ForgotPassword(Arg.Any<ForgotPasswordModel>());
        await _centralClient.DidNotReceiveWithAnyArgs().ForgotAsync(default, default);
    }

    [Test]
    public async Task ForgotPassword_CentralUnknownEmail_UsesExistingService()
    {
        await using var host = new IdentityTestHost(DbContext);
        var email = $"nobody-{Guid.NewGuid():N}@example.test";

        await Controller(host, "Central")
            .ForgotPassword(new ForgotPasswordModel { Email = email }, CancellationToken.None);

        await _accountService.Received(1).ForgotPassword(Arg.Any<ForgotPasswordModel>());
        await _centralClient.DidNotReceiveWithAnyArgs().ForgotAsync(default, default);
    }

    [Test]
    public async Task ForgotPassword_CentralUnlinked_NoSendGrid_GenericSuccess_NoMail()
    {
        _emailSettings.SendGridKey = "";
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");

        var result = await Controller(host, "Central")
            .ForgotPassword(new ForgotPasswordModel { Email = user.Email }, CancellationToken.None);

        Assert.That(result.Success, Is.True, "the same answer as a sent mail");
        await _accountService.DidNotReceive().ForgotPassword(Arg.Any<ForgotPasswordModel>());
        await _centralClient.DidNotReceiveWithAnyArgs().ForgotAsync(default, default);
        var logged = _log.At(LogLevel.Information).Single();
        Assert.That(logged, Does.Contain("no reset mail sent"));
        Assert.That(logged, Does.Not.Contain(user.Email), "the address is never logged");
    }

    [Test]
    public async Task ForgotPassword_CentralUnknownEmail_NoSendGrid_GenericSuccess()
    {
        _emailSettings.SendGridKey = null;
        await using var host = new IdentityTestHost(DbContext);

        var result = await Controller(host, "Central")
            .ForgotPassword(new ForgotPasswordModel { Email = $"nobody-{Guid.NewGuid():N}@example.test" },
                CancellationToken.None);

        Assert.That(result.Success, Is.True);
        await _accountService.DidNotReceive().ForgotPassword(Arg.Any<ForgotPasswordModel>());
    }

    [Test]
    public async Task ForgotPassword_LocalUnlinked_NoSendGrid_UsesExistingService()
    {
        _emailSettings.SendGridKey = "";
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");

        await Controller(host, "Local")
            .ForgotPassword(new ForgotPasswordModel { Email = user.Email }, CancellationToken.None);

        await _accountService.Received(1).ForgotPassword(Arg.Any<ForgotPasswordModel>());
    }

    [TestCase("Local", true, false)]
    [TestCase("Shadow", true, true)]
    [TestCase("Central", true, true)]
    [TestCase("Central", false, false)]
    public async Task CentralLoginLink_IsTrueOnlyForALinkedUser_InShadowOrCentral(string mode, bool linked, bool expected)
    {
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");
        if (linked)
        {
            await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, Guid.NewGuid().ToString("N"));
        }

        var userService = Substitute.For<IUserService>();
        userService.GetCurrentUserAsync().Returns(user);

        var result = await Controller(host, mode, userService).HasCentralLoginLink();

        Assert.That(result.Success, Is.True);
        Assert.That(result.Model, Is.EqualTo(expected));
    }

    // Logout to my.microting.com: only a Central tenant sends a linked user to the portal; an unlinked
    // user cannot sign in there, and Shadow/Local tenants keep their own login page.
    [TestCase("Central", true, true)]
    [TestCase("Central", false, false)]
    [TestCase("Shadow", true, false)]
    [TestCase("Local", true, false)]
    [TestCase("Local", false, false)]
    public async Task CentralLogout_IsTrueOnlyForALinkedUser_InCentral(string mode, bool linked, bool expected)
    {
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");
        if (linked)
        {
            await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, Guid.NewGuid().ToString("N"));
        }

        var userService = Substitute.For<IUserService>();
        userService.GetCurrentUserAsync().Returns(user);

        var result = await Controller(host, mode, userService).HasCentralLogout();

        Assert.That(result.Success, Is.True);
        Assert.That(result.Model, Is.EqualTo(expected));
    }

    [Test]
    public async Task CentralLogout_Central_OtherProviderLinkOnly_IsFalse()
    {
        await using var host = new IdentityTestHost(DbContext);
        var user = await host.CreateUserAsync("correct-horse");
        // A link of another provider is not a central account.
        await host.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicroting, "4821");

        var userService = Substitute.For<IUserService>();
        userService.GetCurrentUserAsync().Returns(user);

        var result = await Controller(host, "Central", userService).HasCentralLogout();

        Assert.That(result.Model, Is.False);
    }
}
