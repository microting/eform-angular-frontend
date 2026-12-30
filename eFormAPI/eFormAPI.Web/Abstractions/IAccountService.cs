// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.Auth;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Infrastructure.Models.Settings;
using eFormAPI.Web.Infrastructure.Models.Settings.User;
using eFormAPI.Web.Infrastructure.Models.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Auth;

namespace eFormAPI.Web.Abstractions;

public interface IAccountService
{
    Task<OperationResult> ChangePassword(ChangePasswordModel model);
    Task<OperationResult> ForgotPassword(ForgotPasswordModel model);
    Task<UserInfoViewModel> GetUserInfo();
    Task<OperationDataResult<UserSettingsModel>> GetUserSettings();
    Task<OperationResult> ResetPassword(Infrastructure.Models.ResetPasswordModel model);
    Task<OperationResult> UpdateUserSettings(UserSettingsModel model);
    OperationDataResult<TimeZonesModel> AllTimeZones();
    Task<OperationResult> AdminChangePassword(ChangePasswordAdminModel model);
    Task<OperationResult> ProfilePictureDelete();

    /// <summary>
    /// Sets the password of the account linked to (loginProvider, providerKey) - and of
    /// no other account. Takes no email and no user id, by design.
    /// </summary>
    Task<OperationDataResult<SetLinkedPasswordResult>> SetLinkedAccountPassword(
        SetLinkedAccountPasswordModel model);
}