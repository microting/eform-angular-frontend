// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.Security;

using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.eFormApi.BasePn.Abstractions;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Security;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;


public class EformPermissionsService(
    BaseDbContext dbContext,
    IUserService userService) : IEformPermissionsService
{
    public async Task<bool> CheckEform(int eformId, string claimName)
    {
        if (!userService.IsInRole(EformRole.Admin))
        {
            var result = await dbContext
                .EformInGroups
                .Where(x => x.TemplateId == eformId)
                .Where(x => x.SecurityGroup.SecurityGroupUsers.Any(u => u.EformUserId == userService.UserId))
                .Select(x => new
                {
                    iss = x.EformPermissions.Any(y => y.Permission.ClaimName == claimName)
                })
                .FirstOrDefaultAsync();
            if (result != null)
            {
                return result.iss;
            }
        }
        return true;
    }
}