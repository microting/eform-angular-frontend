// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System.Collections.Generic;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models;
using eFormAPI.Web.Infrastructure.Models.Settings.Admin;
using eFormAPI.Web.Infrastructure.Models.Settings.Initial;
using Microting.eForm.Infrastructure.Data.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions;

public interface ISettingsService
{
    OperationResult ConnectionStringExist();
    Task<OperationDataResult<AdminSettingsModel>> GetAdminSettings();
    OperationDataResult<string> GetDefaultLocale();
    OperationDataResult<LoginPageSettingsModel> GetLoginPageSettings();
    OperationDataResult<HeaderSettingsModel> GetPageHeaderSettings();
    OperationDataResult<string> GetAssemblyVersion();
    OperationDataResult<string> GetApplicationHostOs();
    OperationDataResult<string> GetLatestVersion();
    Task<OperationResult> ResetLoginPageSettings();
    Task<OperationResult> ResetPageHeaderSettings();
    Task<OperationResult> UpdateAdminSettings(AdminSettingsModel adminSettingsModel);
    Task<OperationResult> UpdateConnectionString(InitialSettingsModel initialSettingsModel);
    Task<OperationResult> IntegrityCheck();
    Task<OperationDataResult<LanguagesModel>> GetLanguages();
    Task<OperationResult> UpdateLanguages(LanguagesModel languages);
}