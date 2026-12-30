// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.Users;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

namespace eFormAPI.Web.Abstractions;

public interface IAdminService
{
    Task<OperationDataResult<Paged<UserInfoViewModel>>> Index(UserInfoRequest paginationModel);

    Task<OperationResult> Create(UserRegisterModel userRegisterModel);

    Task<OperationDataResult<UserRegisterModel>> Read(int userId);

    Task<OperationResult> Update(UserRegisterModel userRegisterModel);

    Task<OperationResult> Delete(int userId);

    Task<OperationResult> ConfirmEmail(int userId);

    Task<OperationResult> DisableTwoFactorAuthForce();

    Task<OperationResult> EnableTwoFactorAuthForce();
}