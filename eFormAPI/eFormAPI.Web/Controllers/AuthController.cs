// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;

namespace eFormAPI.Web.Controllers;

[Authorize]
public class AuthController(
    IAuthService authService,
    ILocalizationService localizationService)
    : Controller
{
    [HttpPost]
    [AllowAnonymous]
    [Route("api/auth/token")]
    public async Task<OperationResult> AuthenticateUser(LoginModel model)
    {
        Log.LogEvent("api/auth/token called");
        var result = await authService.AuthenticateUser(model);
        if (LoginRateLimit.CountsAsFailure(result, model?.Code))
        {
            LoginRateLimit.MarkFailed(HttpContext);
        }
        return result;
    }

    [HttpGet]
    [Route("api/auth/token/refresh")]
    public async Task<OperationResult> RefreshToken()
    {
        return await authService.RefreshToken();
    }

    [HttpGet]
    [Route("api/auth/logout")]
    public OperationResult Logout()
    {
        return authService.LogOut();
    }

    [HttpGet]
    [Route("api/auth/claims")]
    public IActionResult GetCurrentUserClaims()
    {
        try
        {
            return Ok(authService.GetCurrentUserClaims());

        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return Forbid();
        }
    }

    [HttpGet]
    [AllowAnonymous]
    [Route("api/auth/two-factor-info")]
    public OperationDataResult<bool> TwoFactorAuthForceInfo()
    {
        return authService.TwoFactorAuthForceInfo();
    }

    [HttpGet]
    [Route("api/auth/google-auth-info")]
    public async Task<OperationDataResult<GoogleAuthInfoModel>> GetGoogleAuthenticatorInfo()
    {
        return await authService.GetGoogleAuthenticatorInfo();
    }

    [HttpPost]
    [Route("api/auth/google-auth-info")]
    public async Task<OperationResult> UpdateGoogleAuthenticatorInfo([FromBody] GoogleAuthInfoModel requestModel)
    {
        return await authService.UpdateGoogleAuthenticatorInfo(requestModel);
    }

    [HttpDelete]
    [Route("api/auth/google-auth-info")]
    public async Task<OperationResult> DeleteGoogleAuthenticatorInfo()
    {
        return await authService.DeleteGoogleAuthenticatorInfo();
    }

    /// <summary>
    /// Get secret key and barcode to enable GoogleAuthenticator for account
    /// </summary>
    /// <returns></returns>
    [HttpPost]
    [AllowAnonymous]
    [Route("api/auth/google-auth-key")]
    public async Task<OperationDataResult<GoogleAuthenticatorModel>> GetGoogleAuthenticator(
        [FromBody] LoginModel loginModel)
    {
        // check model
        if (!ModelState.IsValid)
        {
            LoginRateLimit.MarkFailed(HttpContext);
            return new OperationDataResult<GoogleAuthenticatorModel>(false,
                localizationService.GetString("InvalidUserNameOrPassword"));
        }

        // Anonymous password check: braked like the login itself (LoginRateLimit covers this path).
        var result = await authService.GetGoogleAuthenticator(loginModel);
        if (LoginRateLimit.CountsAsFailure(result, loginModel?.Code))
        {
            LoginRateLimit.MarkFailed(HttpContext);
        }
        return result;
    }
}