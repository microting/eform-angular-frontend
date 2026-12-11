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

using System.Collections.Generic;
using Microting.eForm.Infrastructure.Constants;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eForm.Infrastructure.Data.Entities;
using Sentry;

namespace eFormAPI.Web.Services;

using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Permissions;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Extensions;
using System;
using System.Linq;
using System.Threading.Tasks;
using Abstractions;
using Hosting.Helpers.DbOptions;
using Hosting.Security;
using Infrastructure.Models.Settings.Admin;
using Infrastructure.Models.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public class AdminService(
    ILogger<AdminService> logger,
    UserManager<EformUser> userManager,
    IDbOptions<ApplicationSettings> appSettings,
    IUserService userService,
    ILocalizationService localizationService,
    BaseDbContext dbContext,
    IEFormCoreService coreHelper)
    : IAdminService
{
    /// <summary>A phone-only user's address is a placeholder for the login: the users list never shows it.</summary>
    public static void BlankSyntheticEmails(IEnumerable<UserInfoViewModel> users)
    {
        foreach (var user in users.Where(u => PhoneOnlyLogin.IsSynthetic(u.Email)))
        {
            user.Email = "";
        }
    }

    /// <summary>The e-mail the Users edit modal shows: blank for a phone-only user's synthetic address.</summary>
    public static string DisplayEmail(string email) => PhoneOnlyLogin.IsSynthetic(email) ? "" : email;

    /// <summary>
    /// The login e-mail and user name a Users-modal save writes. The modal shows a phone-only user's
    /// address as blank, so a blank (or the same synthetic) address back means "unchanged": the
    /// phone-only login (UserName = E.164, synthetic e-mail) is kept. Any other address is applied as before.
    /// </summary>
    public static void ApplyLoginEmail(EformUser user, string incomingEmail)
    {
        if (PhoneOnlyLogin.IsSynthetic(user.Email)
            && (string.IsNullOrWhiteSpace(incomingEmail)
                || string.Equals(incomingEmail, user.Email, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        user.Email = incomingEmail;
        user.UserName = incomingEmail;
    }

    public async Task<OperationDataResult<Paged<UserInfoViewModel>>> Index(UserInfoRequest requestModel)
    {
        try
        {
            var core = await coreHelper.GetCore();
            var sdkDbContext = core.DbContextHelper.GetDbContext();
            var userQuery = dbContext.Users
                .GroupJoin(
                    dbContext.SecurityGroupUsers,
                    user => user.Id,
                    securityGroupUser => securityGroupUser.EformUserId,
                    (user, securityGroupUsers) => new { user, securityGroupUsers })
                .SelectMany(
                    x => x.securityGroupUsers.DefaultIfEmpty(),
                    (x, securityGroupUser) => new
                    {
                        x.user.Id,
                        x.user.FirstName,
                        x.user.LastName,
                        x.user.UserRoles,
                        x.user.UserName,
                        x.user.Email,
                        x.user.EmailConfirmed,
                        x.user.Locale,
                        x.user.TimeZone,
                        x.user.Formats,
                        x.user.DarkTheme,
                        x.user.ArchiveModel,
                        x.user.ArchiveManufacturer,
                        x.user.ArchiveOsVersion,
                        x.user.ArchiveSoftwareVersion,
                        x.user.TimeRegistrationModel,
                        x.user.TimeRegistrationManufacturer,
                        x.user.TimeRegistrationOsVersion,
                        x.user.TimeRegistrationSoftwareVersion,
                        GroupName = securityGroupUser != null ? securityGroupUser.SecurityGroup.Name : null
                    })
                .AsNoTracking()
                .AsQueryable();

            // get count
            var totalUsers = await userQuery.Select(x => x.Id).CountAsync();

            // pagination
            userQuery = userQuery
                .Skip(requestModel.Offset)
                .Take(requestModel.PageSize);

            // add select
            var userQueryWithSelect = userQuery.Select(x => new UserInfoViewModel
            {
                Role = x.UserRoles.Select(y => y.Role.Name).FirstOrDefault(),
                GroupName = x.GroupName,
                FirstName = x.FirstName,
                LastName = x.LastName,
                FullName = x.FirstName + " " + x.LastName,
                Id = x.Id,
                UserName = x.UserName,
                Email = x.Email,
                EmailConfirmed = x.EmailConfirmed,
                DarkTheme = x.DarkTheme,
                ThemeVariant = ThemeVariants.Workspace,
                Language = x.Locale,
                TimeZone = x.TimeZone,
                Formats = x.Formats,
                IsDeviceUser = false,
                ArchiveModel = x.ArchiveModel,
                ArchiveManufacturer = x.ArchiveManufacturer,
                ArchiveOsVersion = x.ArchiveOsVersion,
                ArchiveSoftwareVersion = x.ArchiveSoftwareVersion,
                TimeRegistrationModel = x.TimeRegistrationModel,
                TimeRegistrationManufacturer = x.TimeRegistrationManufacturer,
                TimeRegistrationOsVersion = x.TimeRegistrationOsVersion,
                TimeRegistrationSoftwareVersion = x.TimeRegistrationSoftwareVersion
            });

            // sort
            if (!string.IsNullOrEmpty(requestModel.Sort))
            {
                if (requestModel.IsSortDsc)
                {
                    userQueryWithSelect = userQueryWithSelect
                        .CustomOrderByDescending(requestModel.Sort);
                }
                else
                {
                    userQueryWithSelect = userQueryWithSelect
                        .CustomOrderBy(requestModel.Sort);
                }
            }
            else
            {
                userQueryWithSelect = userQueryWithSelect
                    .OrderBy(x => x.Id);
            }

            // get from db
            var userResult = await userQueryWithSelect.ToListAsync();

            foreach (UserInfoViewModel userInfoViewModel in userResult)
            {
                var workers = await sdkDbContext.Workers
                    .Where(x => x.Email == userInfoViewModel.Email
                                && x.WorkflowState != Constants.WorkflowStates.Removed)
                    .FirstOrDefaultAsync();
                if (workers != null)
                {
                    userInfoViewModel.IsDeviceUser = true;
                }
            }

            BlankSyntheticEmails(userResult);

            return new OperationDataResult<Paged<UserInfoViewModel>>(true, new Paged<UserInfoViewModel>
            {
                Total = totalUsers,
                Entities = userResult
            });
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<Paged<UserInfoViewModel>>(false,
                localizationService.GetString("ErrorWhileObtainUsers"));
        }
    }

    public async Task<OperationResult> Create(UserRegisterModel userRegisterModel)
    {
        try
        {
            // Only an admin may create an admin. Checked before any SDK or Identity work,
            // so a refused request changes nothing.
            if (userRegisterModel.Role == EformRole.Admin && !userService.IsAdmin())
            {
                return new OperationResult(false, localizationService.GetString("OnlyAdminsCanAssignTheAdminRole"));
            }

            var core = await coreHelper.GetCore();
            var sdkDbContext = core.DbContextHelper.GetDbContext();
            if (userRegisterModel.Role != EformRole.Admin && userRegisterModel.Role != EformRole.User)
            {
                return new OperationResult(false,
                    localizationService.GetString("RoleNotFound"));
            }

            if (string.IsNullOrEmpty(userRegisterModel.Password) || userRegisterModel.Password.Length < 6)
            {
                return new OperationResult(false,
                    localizationService.GetString("PasswordIsNotValid"));
            }

            var userResult = await userManager.FindByNameAsync(userRegisterModel.Email);

            if (userResult != null)
            {
                return new OperationResult(false,
                    localizationService.GetStringWithFormat("UserUserNameAlreadyExist", userRegisterModel.Email));
            }

            var dbUser = await dbContext.Users
                .SingleOrDefaultAsync(x => x.FirstName == userRegisterModel.FirstName
                                           && x.LastName == userRegisterModel.LastName);

            if (dbUser != null)
            {
                return new OperationResult(false,
                    localizationService.GetStringWithFormat("UserUserNameAlreadyExist", userRegisterModel.FirstName + " " + userRegisterModel.LastName));
            }

            if (userRegisterModel.Role != EformRole.Admin && !dbContext.SecurityGroups.Any(x => x.Id == userRegisterModel.GroupId))
            {
                return new OperationResult(false,
                    localizationService.GetString("SecurityGroupNotFound"));
            }

            var user = new EformUser
            {
                Email = userRegisterModel.Email,
                UserName = userRegisterModel.Email,
                FirstName = userRegisterModel.FirstName.Trim(),
                LastName = userRegisterModel.LastName.Trim(),
                Locale = "da",
                EmailConfirmed = true,
                TwoFactorEnabled = false,
                IsGoogleAuthenticatorEnabled = false,
                TimeZone = "Europe/Copenhagen",
                Formats = "de-DE"
            };

            var result = await userManager.CreateAsync(user, userRegisterModel.Password);
            if (!result.Succeeded)
            {
                return new OperationResult(false, string.Join(" ", result.Errors.Select(x => x.Description).ToArray()));
            }

            // change role
            await userManager.AddToRoleAsync(user, userRegisterModel.Role);
            // add to group
            if (userRegisterModel.GroupId > 0 && user.Id > 0 && userRegisterModel.Role != EformRole.Admin)
            {
                var securityGroupUser = new SecurityGroupUser()
                {
                    SecurityGroupId = (int)userRegisterModel.GroupId,
                    EformUserId = user.Id
                };
                dbContext.SecurityGroupUsers.Add(securityGroupUser);
                await dbContext.SaveChangesAsync();
            }

            var worker = await sdkDbContext.Workers.FirstOrDefaultAsync(x => x.Email == user.Email && x.WorkflowState != Constants.WorkflowStates.Removed);
            if (worker != null)
            {
                worker.IsLocked = true;
                await worker.Update(sdkDbContext);

                var siteWorker = await sdkDbContext.SiteWorkers
                    .Include(x => x.Site)
                    .Where(x => x.WorkerId == worker.Id && x.WorkflowState != Constants.WorkflowStates.Removed)
                    .FirstOrDefaultAsync();

                var site = await sdkDbContext.Sites.SingleOrDefaultAsync(x => x.Id == siteWorker.SiteId && x.WorkflowState != Constants.WorkflowStates.Removed);
                // lock site and units
                if (site != null)
                {
                    site.IsLocked = true;
                    await site.Update(sdkDbContext);
                    var units = await sdkDbContext.Units.Where(x => x.SiteId == site.Id).ToListAsync();
                    foreach (Unit unit in units)
                    {
                        unit.IsLocked = true;
                        await unit.Update(sdkDbContext);
                    }
                }
            }

            return new OperationResult(true,
                localizationService.GetStringWithFormat("UserUserNameWasCreated", user.UserName));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileCreatingUser"));
        }
    }

    public async Task<OperationDataResult<UserRegisterModel>> Read(int userId)
    {
        try
        {
            var user = await userService.GetByIdAsync(userId);
            if (user == null)
            {
                return new OperationDataResult<UserRegisterModel>(false,
                    localizationService.GetString("UserNotFound"));
            }
            var core = await coreHelper.GetCore();
            var sdkDbContext = core.DbContextHelper.GetDbContext();
            var worker = await sdkDbContext.Workers.AnyAsync(x => x.Email == user.Email
                                                                            && x.WorkflowState != Constants.WorkflowStates.Removed);

            var result = new UserRegisterModel()
            {
                Email = DisplayEmail(user.Email),
                Id = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                UserName = user.UserName,
                IsDeviceUser = worker
            };
            // get role
            var roles = await userManager.GetRolesAsync(user);
            result.Role = roles.FirstOrDefault();
            // get user group
            result.GroupId = await dbContext.SecurityGroupUsers
                .Where(x => x.EformUserId == user.Id)
                .Select(x => x.SecurityGroup.Id)
                .FirstOrDefaultAsync();

            return new OperationDataResult<UserRegisterModel>(true, result);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<UserRegisterModel>(false,
                localizationService.GetString("ErrorWhileObtainUsers"));
        }
    }

    public async Task<OperationResult> Update(UserRegisterModel userRegisterModel)
    {
        try
        {
            // Only an admin may promote to admin — including promoting themselves.
            var callerIsAdmin = userService.IsAdmin();
            if (userRegisterModel.Role == EformRole.Admin && !callerIsAdmin)
            {
                return new OperationResult(false, localizationService.GetString("OnlyAdminsCanAssignTheAdminRole"));
            }

            // A non-admin editing their own account may change their profile, but not set a
            // password without the current one, nor move themselves into another group.
            if (!callerIsAdmin && userRegisterModel.Id == userService.UserId)
            {
                var settingPassword = !string.IsNullOrEmpty(userRegisterModel.Password)
                                      && userRegisterModel.Password != " ";
                var currentGroupId = await dbContext.SecurityGroupUsers
                    .Where(x => x.EformUserId == userRegisterModel.Id)
                    .Select(x => (int?)x.SecurityGroupId)
                    .FirstOrDefaultAsync();
                var changingGroup = userRegisterModel.GroupId.HasValue
                                    && userRegisterModel.GroupId != currentGroupId;
                if (settingPassword || changingGroup)
                {
                    return new OperationResult(false,
                        localizationService.GetString("YouCantChangeYourOwnPasswordOrGroupHere"));
                }
            }

            var core = await coreHelper.GetCore();
            var sdkDbContext = core.DbContextHelper.GetDbContext();
            if (userRegisterModel.Id == 1 && userService.UserId != 1)
            {
                return new OperationResult(false, localizationService.GetString("CantEditPrimaryAdminUser"));
            }

            if (userRegisterModel.Role != EformRole.Admin && userRegisterModel.Role != EformRole.User)
            {
                return new OperationResult(false,
                    localizationService.GetString("RoleNotFound"));
            }

            var user = await userService.GetByIdAsync(userRegisterModel.Id);
            if (user == null)
            {
                return new OperationResult(false,
                    localizationService.GetStringWithFormat("UserNotFoundUserName", userRegisterModel.UserName));
            }

            // get role
            var roles = await userManager.GetRolesAsync(user);
            if (user.Id == 1 && roles.Any(x => x != userRegisterModel.Role))
            {
                return new OperationResult(false, localizationService.GetString("CantUpdateRoleForPrimaryAdminUser"));
            }

            var isAdmin = await userManager.IsInRoleAsync(user, EformRole.Admin);
            if (!dbContext.SecurityGroups.Any(x => x.Id == userRegisterModel.GroupId) && !isAdmin && userRegisterModel.Role != EformRole.Admin)
            {
                return new OperationResult(false,
                    localizationService.GetString("SecurityGroupNotFound"));
            }

            if (isAdmin && userService.Role != EformRole.Admin)
            {
                return new OperationResult(false, localizationService.GetString("YouCantViewChangeOrDeleteAdmin"));
            }

            var worker = await sdkDbContext.Workers.FirstOrDefaultAsync(x => x.Email == user.Email && x.WorkflowState != Constants.WorkflowStates.Removed);
            if (worker != null)
            {
                var siteWorker = await sdkDbContext.SiteWorkers
                    .Where(x => x.WorkerId == worker.Id && x.WorkflowState != Constants.WorkflowStates.Removed)
                    .FirstOrDefaultAsync();

                var site = await sdkDbContext.Sites.SingleOrDefaultAsync(x => x.Id == siteWorker.SiteId
                                                                              && x.WorkflowState !=
                                                                              Constants.WorkflowStates.Removed);
                if (site != null)
                {
                    var language = await sdkDbContext.Languages.SingleAsync(x => x.Id == site.LanguageId);

                    await core.SiteUpdate((int)site.MicrotingUid!,
                        $"{userRegisterModel.FirstName} {userRegisterModel.LastName}", userRegisterModel.FirstName,
                        userRegisterModel.LastName, userRegisterModel.Email, language.LanguageCode);
                }
            }
            user.EmailConfirmed = true;
            ApplyLoginEmail(user, userRegisterModel.Email);
            user.FirstName = userRegisterModel.FirstName;
            user.LastName = userRegisterModel.LastName;
            if (worker != null)
            {
                worker.Email = userRegisterModel.Email;
                await worker.Update(sdkDbContext);
            }

            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return new OperationResult(false, string.Join(" ", result.Errors.Select(x => x.Description).ToArray()));
            }

            // password
            if (!string.IsNullOrEmpty(userRegisterModel.Password) && userRegisterModel.Password != " ")
            {
                await userManager.ReplacePasswordAsync(user, userRegisterModel.Password, logger);
            }

            // change role
            if (!await userManager.IsInRoleAsync(user, userRegisterModel.Role))
            {
                var currentUserRole = await userManager.GetRolesAsync(user);
                await userManager.RemoveFromRolesAsync(user, currentUserRole);

                await userManager.AddToRoleAsync(user, userRegisterModel.Role);
            }

            // Change group
            if (userRegisterModel.GroupId > 0 && user.Id > 0)
            {
                var securityGroupUsers = dbContext.SecurityGroupUsers
                    .Where(x => x.EformUserId == user.Id
                                && x.SecurityGroupId != userRegisterModel.GroupId);

                dbContext.SecurityGroupUsers.RemoveRange(securityGroupUsers);
                if (!dbContext.SecurityGroupUsers.Any(x =>
                        x.EformUserId == user.Id && x.SecurityGroupId == userRegisterModel.GroupId))
                {
                    var securityGroupUser = new SecurityGroupUser()
                    {
                        SecurityGroupId = (int)userRegisterModel.GroupId,
                        EformUserId = user.Id
                    };
                    dbContext.SecurityGroupUsers.Add(securityGroupUser);
                }

                await dbContext.SaveChangesAsync();
            }

            if (userRegisterModel.Role == EformRole.Admin)
            {
                var securityGroupUsers = await dbContext.SecurityGroupUsers.Where(x => x.EformUserId == user.Id)
                    .ToListAsync();

                if (securityGroupUsers.Any())
                {
                    dbContext.SecurityGroupUsers.RemoveRange(securityGroupUsers);

                    await dbContext.SaveChangesAsync();
                }
            }

            return new OperationResult(true,
                localizationService.GetStringWithFormat("UserUserNameWasUpdated", user.UserName));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileUpdatingUser"));
        }
    }

    public async Task<OperationResult> Delete(int userId)
    {
        try
        {
            var core = await coreHelper.GetCore();
            var sdkDbContext = core.DbContextHelper.GetDbContext();
            if (userId == 1)
            {
                return new OperationResult(false, localizationService.GetString("CantDeletePrimaryAdminUser"));
            }

            var user = await userService.GetByIdAsync(userId);
            if (await userManager.IsInRoleAsync(user, EformRole.Admin)
                && userService.Role != EformRole.Admin)
            {
                return new OperationResult(false, localizationService.GetString("YouCantViewChangeOrDeleteAdmin"));
            }

            var worker = await sdkDbContext.Workers.FirstOrDefaultAsync(x => x.Email == user.Email && x.WorkflowState != Constants.WorkflowStates.Removed);
            if (worker != null)
            {
                return new OperationResult(false, localizationService.GetStringWithFormat("ErrorWhileDeletingUser", userId));
            }

            var result = await userManager.DeleteAsync(user);
            return !result.Succeeded
                ? new OperationResult(false, string.Join(" ", result.Errors.Select(x => x.Description).ToArray()))
                : new OperationResult(true, localizationService.GetStringWithFormat("UserParamWasDeleted", userId));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false, localizationService.GetString("ErrorWhileDeletingUser"));
        }
    }

    public async Task<OperationResult> ConfirmEmail(int userId)
    {
        try
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                return new OperationResult(false,
                    localizationService.GetString("UserNotFound"));
            }

            if (user.EmailConfirmed)
            {
                return new OperationResult(true,
                    localizationService.GetString("EmailConfirmed"));
            }

            user.EmailConfirmed = true;
            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return new OperationResult(false,
                    string.Join(" ", result.Errors.Select(x => x.Description).ToArray()));
            }

            return new OperationResult(true,
                localizationService.GetString("EmailConfirmed"));
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false,
                localizationService.GetString("ErrorWhileConfirmingEmail"));
        }
    }

    public async Task<OperationResult> EnableTwoFactorAuthForce()
    {
        try
        {
            await appSettings.UpdateDb((options) => { options.IsTwoFactorForced = true; }, dbContext);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false);
        }

        return new OperationResult(true);
    }

    public async Task<OperationResult> DisableTwoFactorAuthForce()
    {
        try
        {
            await appSettings.UpdateDb((options) => { options.IsTwoFactorForced = false; }, dbContext);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationResult(false);
        }

        return new OperationResult(true);
    }
}