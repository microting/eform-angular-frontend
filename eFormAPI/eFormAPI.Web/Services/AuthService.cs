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

using Sentry;

namespace eFormAPI.Web.Services;

using Cache.AuthCache;
using Infrastructure.Models.Auth;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Abstractions;
using eFormAPI.Web.Abstractions.Security;
using Hosting.Helpers.DbOptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;
using OtpNet;

public class AuthService(
    IOptions<EformTokenOptions> tokenOptions,
    ILogger<AuthService> logger,
    IDbOptions<ApplicationSettings> appSettings,
    RoleManager<EformRole> roleManager,
    SignInManager<EformUser> signInManager,
    UserManager<EformUser> userManager,
    IUserService userService,
    ILocalizationService localizationService,
    IClaimsService claimsService,
    IAuthCacheService authCacheService)
    : IAuthService
{
    public async Task<OperationDataResult<EformAuthorizeResult>> AuthenticateUser(LoginModel model)
    {
        Log.LogEvent("AuthService.AuthenticateUser: called");
        if (string.IsNullOrEmpty(model.Username) || string.IsNullOrEmpty(model.Password))
            return new OperationDataResult<EformAuthorizeResult>(false, "Empty username or password");

        // A typed synthetic address (#8274) skips GetByUsernameAsync: its e-mail fallback would rename
        // the phone-only user's login to that address before any password check. Nobody signs in with it.
        var user = (PhoneOnlyLogin.IsSynthetic(model.Username)
                       ? null
                       : await userService.GetByUsernameAsync(model.Username))
                   ?? await FindByPhoneLoginAsync(model.Username);

        // A locked account is refused by the sign-in manager before any hash is computed, so
        // it pays the dummy hash here like an unknown one; skipping the check changes no
        // lockout count, since a locked account is never counted (#8259).
        if (user == null || await userManager.IsLockedOutAsync(user))
        {
            VerifyAgainstDummyHash(model.Password);
            return InvalidCredentialsResult<EformAuthorizeResult>();
        }

        var signInResult =
            await signInManager.CheckPasswordSignInAsync(user, model.Password, true);

        // Deliberately after the password check, not before. Checking IsActive first would
        // be cheaper, but it would answer without computing the password hash, putting
        // disabled accounts in the same fast bucket as accounts that do not exist while a
        // wrong password takes tens of milliseconds - a timing oracle. It also keeps
        // lockout counting identical for disabled accounts; see InvalidCredentialsResult.
        if (!user.IsActive)
        {
            return InvalidCredentialsResult<EformAuthorizeResult>();
        }

        if (!signInResult.Succeeded && !signInResult.RequiresTwoFactor)
        {
            return InvalidCredentialsResult<EformAuthorizeResult>();
        }

        // Confirmed email check
        if (!user.EmailConfirmed)
        {
            // A phone-only user's synthetic address is never shown; its login (the number) is.
            var shownLogin = PhoneOnlyLogin.IsSynthetic(user.Email) ? user.UserName : user.Email;
            return new OperationDataResult<EformAuthorizeResult>(false, $"Email {shownLogin} not confirmed");
        }

        // TwoFactor check
        var psk = user.GoogleAuthenticatorSecretKey;
        var code = model.Code;
        var isTwoFactorAuthForced = appSettings.Value.IsTwoFactorForced;
        if (user.TwoFactorEnabled || isTwoFactorAuthForced)
        {
            // check input params
            if (string.IsNullOrEmpty(psk) || string.IsNullOrEmpty(code))
            {
                return new OperationDataResult<EformAuthorizeResult>(false, "PSK or code is empty");
            }

            if (psk != user.GoogleAuthenticatorSecretKey)
            {
                return new OperationDataResult<EformAuthorizeResult>(false, "PSK is invalid");
            }

            // check code
            var otp = new Totp(Base32Encoding.ToBytes(user.GoogleAuthenticatorSecretKey));
            // The window counts 30-second steps, not seconds: one either side, as RFC 6238 recommends.
            var isCodeValid = otp.VerifyTotp(code, out _, new VerificationWindow(previous: 1, future: 1));
            if (!isCodeValid)
            {
                return new OperationDataResult<EformAuthorizeResult>(false, "Invalid code");
            }

            // update user entity
            if (!user.IsGoogleAuthenticatorEnabled)
            {
                user.IsGoogleAuthenticatorEnabled = true;
                var updateResult = userManager.UpdateAsync(user).Result;
                if (!updateResult.Succeeded)
                {
                    return new OperationDataResult<EformAuthorizeResult>(false, "PSK or code is empty");
                }
            }
        }

        var token = await GenerateToken(user);
        var roleList = userManager.GetRolesAsync(user).Result;
        if (!roleList.Any())
        {
            return new OperationDataResult<EformAuthorizeResult>(false,
                $"Role for user {model.Username} not found");
        }
        if (user.TimeZone == null)
        {
            user.TimeZone = "Europe/Copenhagen";
            await userManager.UpdateAsync(user);
        }
        if (user.Formats == null)
        {
            user.Formats = "de-DE";
            await userManager.UpdateAsync(user);
        }

        var firstUserIdInDb = await userService.GetFirstUserIdInDb();

        return new OperationDataResult<EformAuthorizeResult>(true, new EformAuthorizeResult
        {
            Id = user.Id,
            AccessToken = token.token,
            UserName = user.UserName,
            Role = roleList.FirstOrDefault(),
            ExpiresIn = token.expireIn,
            FirstName = user.FirstName,
            LastName = user.LastName,
            IsFirstUser = user.Id == firstUserIdInDb,
            AvatarUrl = user.ProfilePictureSnapshot != null
                ? $"api/images/login-page-images?fileName={user.ProfilePictureSnapshot}"
                : $"https://www.gravatar.com/avatar/{user.EmailSha256}?s=32&d=identicon"
        });
    }

    public async Task<OperationDataResult<EformAuthorizeResult>> RefreshToken()
    {
        var user = await userService.GetByIdAsync(userService.UserId);

        // Refusing here matters as much as refusing at login: this endpoint mints a fresh
        // 24h token from any still-valid one, so without the IsActive check a disabled
        // account could roll its session forward indefinitely.
        if (user == null || !user.IsActive)
        {
            return InvalidCredentialsResult<EformAuthorizeResult>();
        }

        var token = await GenerateToken(user);
        var roleList = await userManager.GetRolesAsync(user);
        if (!roleList.Any())
        {
            return new OperationDataResult<EformAuthorizeResult>(false,
                $"Role for user {userService.UserId} not found");
        }

        var firstUserIdInDb = await userService.GetFirstUserIdInDb();

        return new OperationDataResult<EformAuthorizeResult>(true, new EformAuthorizeResult
        {
            Id = user.Id,
            AccessToken = token.token,
            UserName = user.UserName,
            Role = roleList.FirstOrDefault(),
            ExpiresIn = token.expireIn,
            FirstName = user.FirstName,
            LastName = user.LastName,
            IsFirstUser = user.Id == firstUserIdInDb,
            AvatarUrl = user.ProfilePictureSnapshot != null
                ? $"api/images/login-page-images?fileName={user.ProfilePictureSnapshot}"
                : $"https://www.gravatar.com/avatar/{user.EmailSha256}?s=32&d=identicon"
        });
    }

    public async Task<(string token, DateTime expireIn)> GenerateToken(EformUser user)
    {
        if (user != null)
        {
            var timeStamp = new DateTimeOffset(DateTime.UtcNow).ToUnixTimeMilliseconds();
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new(AuthConsts.ClaimLastUpdateKey, timeStamp.ToString())
            };

            if (!string.IsNullOrEmpty(user.Locale))
            {
                claims.Add(new Claim("locale", user.Locale));
            }

            // Add user and roles claims
            var userClaims = userManager.GetClaimsAsync(user).Result;
            var userRoles = userManager.GetRolesAsync(user).Result;
            claims.AddRange(userClaims);
            foreach (var userRole in userRoles)
            {
                claims.Add(new Claim(ClaimTypes.Role, userRole));
                var role = roleManager.FindByNameAsync(userRole).Result;
                if (role != null)
                {
                    var roleClaims = roleManager.GetClaimsAsync(role).Result;
                    foreach (var roleClaim in roleClaims)
                    {
                        claims.Add(roleClaim);
                    }
                }
            }

            var userInMemoryClaims = await claimsService.GetUserPermissions(
                user.Id,
                userRoles.Contains(EformRole.Admin));

            // Add to memory
            var authItem = new AuthItem
            {
                TimeStamp = timeStamp,
                Claims = userInMemoryClaims
            };

            authCacheService.Set(authItem, user.Id);

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenOptions.Value.SigningKey));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expireIn = DateTime.Now.AddHours(24);
            var token = new JwtSecurityToken(tokenOptions.Value.Issuer,
                tokenOptions.Value.Issuer,
                claims.ToArray(),
                expires: expireIn,
                signingCredentials: credentials);

            return (new JwtSecurityTokenHandler().WriteToken(token), expireIn);
        }

        return (null, DateTime.Now);
    }


    public OperationDataResult<Dictionary<string, string>> GetCurrentUserClaims()
    {
        var result = new Dictionary<string, string>();
        var userId = userService.UserId;
        if (userId < 1)
        {
            throw new Exception("Current user not found!");
        }

        var auth = authCacheService.TryGetValue(userService.UserId);

        if (auth == null)
        {
            // since auth is not found return unauthorized
            throw new Exception("Current user not found!");

            //return new OperationDataResult<Dictionary<string, string>>(true, result);
        }

        foreach (var authClaim in auth.Claims)
        {
            result.Add(authClaim.Type, authClaim.Value);
        }

        return new OperationDataResult<Dictionary<string, string>>(true, result);
    }

    public OperationResult LogOut()
    {
        try
        {
            authCacheService.Remove(userService.UserId);
            return new OperationResult(true);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, e.Message);
        }
    }

    public OperationDataResult<bool> TwoFactorAuthForceInfo()
    {
        try
        {
            return new OperationDataResult<bool>(true, appSettings.Value.IsTwoFactorForced);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<bool>(false);
        }
    }

    public async Task<OperationDataResult<GoogleAuthInfoModel>> GetGoogleAuthenticatorInfo()
    {
        try
        {
            var user = await userService.GetCurrentUserAsync();
            if (user != null)
            {
                var model = new GoogleAuthInfoModel()
                {
                    PSK = user.GoogleAuthenticatorSecretKey,
                    IsTwoFactorEnabled = user.TwoFactorEnabled,
                    IsTwoFactorForced = appSettings.Value.IsTwoFactorForced
                };
                return new OperationDataResult<GoogleAuthInfoModel>(true, model);
            }
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<GoogleAuthInfoModel>(false);
        }

        return new OperationDataResult<GoogleAuthInfoModel>(false);
    }

    public async Task<OperationResult> UpdateGoogleAuthenticatorInfo(GoogleAuthInfoModel requestModel)
    {
        try
        {
            var user = await userService.GetCurrentUserAsync();
            if (user != null)
            {
                user.TwoFactorEnabled = requestModel.IsTwoFactorEnabled;
                var updateResult = userManager.UpdateAsync(user).Result;
                if (updateResult.Succeeded)
                {
                    return new OperationResult(true);
                }
            }
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false);
        }

        return new OperationResult(false);
    }

    public async Task<OperationResult> DeleteGoogleAuthenticatorInfo()
    {
        try
        {
            var user = await userService.GetCurrentUserAsync();
            if (user != null)
            {
                user.GoogleAuthenticatorSecretKey = null;
                user.IsGoogleAuthenticatorEnabled = false;
                var updateResult = userManager.UpdateAsync(user).Result;
                if (updateResult.Succeeded)
                {
                    return new OperationResult(true);
                }
            }
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false);
        }

        return new OperationResult(false);
    }

    public async Task<OperationDataResult<GoogleAuthenticatorModel>> GetGoogleAuthenticator(LoginModel loginModel)
    {
        // try to sign in with user credentials
        var user = await userManager.FindByNameAsync(loginModel.Username)
                   ?? await FindByPhoneLoginAsync(loginModel.Username);

        // This endpoint is anonymous and confirms a username/password pair, so a disabled
        // account has to be refused here too, or it stays a working credential oracle.
        // Locked accounts pay the dummy hash like unknown ones; see AuthenticateUser (#8259).
        if (user == null || await userManager.IsLockedOutAsync(user))
        {
            VerifyAgainstDummyHash(loginModel.Password);
            return InvalidCredentialsResult<GoogleAuthenticatorModel>();
        }

        var signInResult =
            await signInManager.CheckPasswordSignInAsync(user, loginModel.Password, true);

        // After the password check, for the timing reason given in AuthenticateUser.
        if (!user.IsActive || !signInResult.Succeeded)
        {
            return InvalidCredentialsResult<GoogleAuthenticatorModel>();
        }

        // check if two factor is enabled
        var isTwoFactorAuthForced = appSettings.Value.IsTwoFactorForced;
        if (!user.TwoFactorEnabled && !isTwoFactorAuthForced)
        {
            return new OperationDataResult<GoogleAuthenticatorModel>(true);
        }

        // generate PSK and barcode
        if (!string.IsNullOrEmpty(user.GoogleAuthenticatorSecretKey) && user.IsGoogleAuthenticatorEnabled)
        {
            return new OperationDataResult<GoogleAuthenticatorModel>(true, new GoogleAuthenticatorModel());
        }

        var secret = Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
        // WebUtility, not HttpUtility: its upper-case escapes keep the URL as it was.
        var barcodeUrl =
            $"otpauth://totp/{WebUtility.UrlEncode(user.UserName)}?secret={secret}&issuer=EformApplication";
        var model = new GoogleAuthenticatorModel
        {
            PSK = secret,
            BarcodeUrl = HttpUtility.UrlEncode(barcodeUrl)
        };
        // write PSK to the user entity
        user.GoogleAuthenticatorSecretKey = model.PSK;
        var updateResult = userManager.UpdateAsync(user).Result;
        if (!updateResult.Succeeded)
        {
            return new OperationDataResult<GoogleAuthenticatorModel>(false,
                localizationService.GetString("ErrorWhileUpdatingPSK"));
        }

        // return
        return new OperationDataResult<GoogleAuthenticatorModel>(true, model);
    }

#nullable enable
    /// <summary>
    /// The login of a phone-only user (#8274): <c>UserName</c> is its E.164 number, so a number
    /// typed another way (<c>20 00 00 01</c>, <c>0045...</c>) is looked up by its E.164 form.
    /// Callers use it only after the normal lookup found nobody, so a user whose UserName is
    /// the typed text always wins; an e-mail is not a number, so it is never looked up here. It
    /// avoids <c>UserService.GetByUsernameAsync</c>, whose e-mail fallback renames the user.
    /// An unknown number returns null and pays the dummy hash like any unknown username.
    /// </summary>
    private async Task<EformUser?> FindByPhoneLoginAsync(string? username)
    {
        var e164 = PhoneOnlyLogin.ToE164(username);
        if (e164 == null || e164 == username)
        {
            return null;
        }

        return await userManager.FindByNameAsync(e164);
    }
#nullable restore

    /// <summary>
    /// The single answer every credential failure gives: account unknown, password wrong,
    /// account disabled, or locked out. Telling them apart is what turns a login box into a
    /// list of which emails have accounts.
    ///
    /// Lockout is included deliberately, even though its own message would be friendlier.
    /// Only an existing, active account can ever reach the lockout state, so a distinct
    /// lockout message is an enumeration primitive: eleven anonymous requests with a wrong
    /// password tell you whether an address has a live account.
    /// </summary>
    private OperationDataResult<T> InvalidCredentialsResult<T>() =>
        new(false, localizationService.GetString("UserNameOrPasswordIncorrect"));

    // One dummy hash per hasher type, made once per process. Keyed by type rather than held
    // in a single Lazy so a hash made by one hasher is never verified by a different one.
    private static readonly ConcurrentDictionary<Type, string> DummyHashes = new();

    /// <summary>
    /// The password work an unknown username costs: one verification by the same hasher, of
    /// the presented password against a hash nobody can match. Without it an unknown name is
    /// refused at once while an existing one pays for a full hash, and response time alone
    /// tells which usernames exist (#8259). The result is ignored; the caller refuses anyway.
    /// </summary>
    private void VerifyAgainstDummyHash(string password)
    {
        var hasher = userManager.PasswordHasher;
        var dummyHash = DummyHashes.GetOrAdd(hasher.GetType(),
            _ => hasher.HashPassword(null, Guid.NewGuid().ToString("N")));
        hasher.VerifyHashedPassword(null, dummyHash, password ?? string.Empty);
    }

}