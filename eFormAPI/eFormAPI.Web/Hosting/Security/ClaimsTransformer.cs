// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Hosting.Security;

using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Services.Cache.AuthCache;

public class ClaimsTransformer : IClaimsTransformation
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuthCacheService _authCacheService;

    public ClaimsTransformer(
        IHttpContextAccessor httpContextAccessor,
        IAuthCacheService authCacheService)
    {
        _httpContextAccessor = httpContextAccessor;
        _authCacheService = authCacheService;
    }

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        // create a copy
        var cp = principal.Clone();

        // get Identity
        var ci = (ClaimsIdentity) cp.Identity;

        var list = ci.Claims.Select(x => new {key = x.Type, value = x.Value}).ToList();

        var userIdClaim = list.FirstOrDefault(x => x.key == ClaimTypes.NameIdentifier);
        var timeClaim = list.FirstOrDefault(x => x.key == AuthConsts.ClaimLastUpdateKey);


        if (userIdClaim == null)
        {
            throw new Exception("user claim not found");
        }

        if (timeClaim == null)
        {
            throw new Exception("time claim not found");
        }

        var userId = int.Parse(userIdClaim.value);

        // try to get user info from memory storage
        var auth = _authCacheService.TryGetValue(userId);

        if (auth == null)
        {
            _httpContextAccessor.HttpContext.Response.Headers[AuthConsts.UpdateHeaderName] = AuthConsts.UpdateHeaderValue;
        }
        else
        {
            // check timestamp
            var timeValue = long.Parse(timeClaim.value);

            if (timeValue != auth.TimeStamp)
            {
                _httpContextAccessor.HttpContext.Response.Headers[AuthConsts.UpdateHeaderName] = AuthConsts.UpdateHeaderValue;
            }

            // Add claims
            foreach (var authClaim in auth.Claims)
            {
                ci.AddClaim(authClaim);
            }
        }

        return await Task.FromResult(cp);
    }
}