using System;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Services.CentralLogin;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Tests;

/// <summary>
/// The user-1 refusal of <see cref="CentralSignInService"/>. The integration database cannot
/// safely hand out user Id 1, so the store is substituted here; every other gate rule runs
/// against the real store in CentralSignInServiceTests.
/// </summary>
[TestFixture]
public sealed class CentralSignInServiceGateTests
{
    [Test]
    public async Task Central_LinkToUserOne_Refused()
    {
        var userManager = Substitute.For<UserManager<EformUser>>(
            Substitute.For<IUserStore<EformUser>>(), null, null, null, null, null, null, null, null);
        userManager.FindByLoginAsync(ExternalLoginProviders.MyMicrotingCentral, "account-1")
            .Returns(new EformUser { Id = 1, IsActive = true, EmailConfirmed = true, UserName = "admin@example.org" });
        var authService = Substitute.For<IAuthService>();
        var appSettings = Substitute.For<IDbOptions<ApplicationSettings>>();
        appSettings.Value.Returns(new ApplicationSettings());
        var service = new CentralSignInService(userManager, authService, Substitute.For<IUserService>(), appSettings,
            NullLogger<CentralSignInService>.Instance);

        var result = await service.SignInAsync(
            new DelegatedAssertion("account-1", "", "", "jti-1", DateTimeOffset.UtcNow.AddMinutes(2), "state-1",
                Kind: DelegatedAssertionClaims.CentralKind, TenantUserId: 1),
            CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo(CentralSignInService.RefusedMessage));
        await authService.DidNotReceiveWithAnyArgs().GenerateToken(default!);
    }
}
