// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Abstractions;

using System.Collections.Generic;
using System.Threading.Tasks;
using Infrastructure.Models.Cms;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

public interface ICmsService
{
    // Pages
    Task<OperationDataResult<List<CmsPageListModel>>> GetAllPages();
    Task<OperationDataResult<CmsPageModel>> GetPage(int id);
    Task<OperationResult> CreatePage(CmsPageModel model);
    Task<OperationResult> UpdatePage(int id, CmsPageModel model);
    Task<OperationResult> DeletePage(int id);

    // Menus
    Task<OperationDataResult<List<CmsMenuModel>>> GetAllMenus();
    Task<OperationDataResult<CmsMenuModel>> GetMenu(int id);
    Task<OperationResult> CreateMenu(CmsMenuModel model);
    Task<OperationResult> DeleteMenu(int id);
    Task<OperationResult> SaveMenuItems(int menuId, List<CmsMenuItemSaveModel> items);

    // Settings
    Task<OperationDataResult<CmsSettingsModel>> GetSettings();
    Task<OperationResult> UpdateSettings(CmsSettingsModel model);

    // Public (no auth)
    Task<OperationDataResult<CmsPublicConfigModel>> GetPublicConfig();
    Task<OperationDataResult<CmsPublicLandingModel>> GetPublicLanding();
    Task<OperationDataResult<CmsPublicLandingModel>> GetPublicPage(string slug);
}
