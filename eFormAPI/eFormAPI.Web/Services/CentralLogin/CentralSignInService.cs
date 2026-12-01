using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.Helpers.DbOptions;
using eFormAPI.Web.Hosting.Security;
using eFormAPI.Web.Infrastructure.Models.Auth;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;

namespace eFormAPI.Web.Services.CentralLogin;

/// <summary>
/// The tenant half of central web login (central-login spec §8.7, §13.7): my.microting.com
/// has checked the password, code or provider and signed a 120-second assertion for one of
/// this tenant's linked users; this resolves that user and mints the tenant's own token
/// through <see cref="IAuthService.GenerateToken"/>, exactly as a password login would.
///
/// The user is resolved ONLY by (<see cref="ExternalLoginProviders.MyMicrotingCentral"/>,
/// <c>sub</c>), and the assertion's <c>tuid</c> must name that same user, so a link and an
/// assertion have to agree before anyone gets in. Never provisions, never writes. The same
/// levers that stop a password login stop this one (inactive, unconfirmed email, the tenant's
/// forced two-factor for a user who has not enrolled), user Id 1 and delegated principals are
/// never targets. Unlike delegated sign-in, admins may sign in:
/// these are the tenant's own users, whose roles the tenant gave them.
///
/// This file is on NoRuntimeBindingSourceTests' link-API allowlist: it reads the central link
/// to resolve the user and can never set a credential.
/// </summary>
public sealed class CentralSignInService(
    UserManager<EformUser> userManager,
    IAuthService authService,
    IUserService userService,
    IDbOptions<ApplicationSettings> appSettings,
    ILogger<CentralSignInService> logger) : ICentralSignInService
{
    /// <summary>
    /// The one refusal, whatever the cause, here and at <c>api/auth/central</c>; the reason is
    /// logged, never returned. static readonly for SonarC# S2339.
    /// </summary>
    public static readonly string RefusedMessage = "CentralSignInRefused";

    public async Task<OperationDataResult<EformAuthorizeResult>> SignInAsync(
        DelegatedAssertion assertion, CancellationToken ct)
    {
        if (assertion == null || assertion.Kind != DelegatedAssertionClaims.CentralKind || assertion.TenantUserId <= 0)
        {
            logger.LogError("Central sign-in called without a validated central assertion.");
            return Refused();
        }

        ct.ThrowIfCancellationRequested();
        var jwtId = DelegatedAssertionValidator.ForLog(assertion.JwtId);

        var user = await userManager.FindByLoginAsync(ExternalLoginProviders.MyMicrotingCentral, assertion.Subject);
        if (user == null)
        {
            logger.LogWarning("Central sign-in refused: no local user is linked to the account (jti {JwtId}).", jwtId);
            return Refused();
        }

        if (user.Id != assertion.TenantUserId)
        {
            logger.LogWarning(
                "Central sign-in refused: the link resolves to local user {UserId}, the assertion names {TenantUserId} (jti {JwtId}).",
                user.Id, assertion.TenantUserId, jwtId);
            return Refused();
        }

        // The installation's first admin has no central account; a link to it should not exist.
        if (user.Id == 1)
        {
            logger.LogError("Central sign-in refused: a central link resolves to user 1 (jti {JwtId}).", jwtId);
            return Refused();
        }

        if (!user.IsActive || !user.EmailConfirmed)
        {
            logger.LogWarning(
                "Central sign-in refused: local user {UserId} is disabled (isActive={IsActive}, emailConfirmed={EmailConfirmed}, jti {JwtId}).",
                user.Id, user.IsActive, user.EmailConfirmed, jwtId);
            return Refused();
        }

        // A lockout set on the tenant (failed local logins, or by hand) holds here too.
        if (await userManager.IsLockedOutAsync(user))
        {
            logger.LogWarning("Central sign-in refused: local user {UserId} is locked out (jti {JwtId}).", user.Id, jwtId);
            return Refused();
        }

        // The tenant forces two-factor and this user has not enrolled: enrolment happens in the
        // tenant's own login (?local=1), as AuthService requires, never by skipping it here.
        if (appSettings.Value.IsTwoFactorForced && !CentralAwareSignInManager.TwoFactorOn(user))
        {
            logger.LogWarning(
                "Central sign-in refused: two-factor is forced and local user {UserId} has not enrolled (jti {JwtId}).",
                user.Id, jwtId);
            return Refused();
        }

        if (await userManager.IsDelegatedPrincipalAsync(user))
        {
            logger.LogError("Central sign-in refused: local user {UserId} is a delegated principal (jti {JwtId}).",
                user.Id, jwtId);
            return Refused();
        }

        // Mirrors AuthenticateUser: a user with no role gets no token.
        var roles = await userManager.GetRolesAsync(user);
        if (roles.Count == 0)
        {
            logger.LogWarning("Central sign-in refused: local user {UserId} holds no role (jti {JwtId}).", user.Id, jwtId);
            return Refused();
        }

        var issued = await authService.GenerateToken(user);
        var firstUserIdInDb = await userService.GetFirstUserIdInDb();

        logger.LogInformation("Central sign-in: localUserId={UserId}, jti={JwtId}.", user.Id, jwtId);

        return new OperationDataResult<EformAuthorizeResult>(true, new EformAuthorizeResult
        {
            Id = user.Id,
            AccessToken = issued.token,
            UserName = user.UserName,
            Role = roles.FirstOrDefault(),
            ExpiresIn = issued.expireIn,
            FirstName = user.FirstName,
            LastName = user.LastName,
            IsFirstUser = user.Id == firstUserIdInDb,
            AvatarUrl = user.ProfilePictureSnapshot != null
                ? $"api/images/login-page-images?fileName={user.ProfilePictureSnapshot}"
                : $"https://www.gravatar.com/avatar/{user.EmailSha256}?s=32&d=identicon"
        });
    }

    private static OperationDataResult<EformAuthorizeResult> Refused() => new(false, RefusedMessage);
}
