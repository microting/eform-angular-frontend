// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Helpers;

using System.Threading.Tasks;
using Microting.eFormApi.BasePn.Abstractions;

internal static class FirstUserHelper
{
    /// <summary>
    /// The first user is the account with the lowest AspNetUsers Id. A caller without a
    /// user id is never the first user, even when the users table is empty.
    /// </summary>
    public static async Task<bool> IsFirstUserAsync(this IUserService userService)
    {
        var userId = userService.UserId;
        return userId > 0 && userId == await userService.GetFirstUserIdInDb();
    }
}
