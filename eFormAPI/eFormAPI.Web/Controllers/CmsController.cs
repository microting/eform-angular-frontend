// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Controllers;

using System.Collections.Generic;
using System.Threading.Tasks;
using Abstractions;
using Infrastructure.Models.Cms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

[Authorize]
[Route("api/cms")]
public class CmsController(ICmsService cmsService) : Controller
{
    // ── Public endpoints (no auth) ───────────────────────────────────────────

    [AllowAnonymous]
    [HttpGet]
    [Route("public/config")]
    public async Task<OperationDataResult<CmsPublicConfigModel>> GetPublicConfig()
    {
        return await cmsService.GetPublicConfig();
    }

    [AllowAnonymous]
    [HttpGet]
    [Route("public/landing")]
    public async Task<OperationDataResult<CmsPublicLandingModel>> GetPublicLanding()
    {
        return await cmsService.GetPublicLanding();
    }

    [AllowAnonymous]
    [HttpGet]
    [Route("public/pages/{slug}")]
    public async Task<OperationDataResult<CmsPublicLandingModel>> GetPublicPage(string slug)
    {
        return await cmsService.GetPublicPage(slug);
    }

    // ── Settings ─────────────────────────────────────────────────────────────

    [HttpGet]
    [Authorize(Roles = EformRole.Admin)]
    [Route("settings")]
    public async Task<OperationDataResult<CmsSettingsModel>> GetSettings()
    {
        return await cmsService.GetSettings();
    }

    [HttpPut]
    [Authorize(Roles = EformRole.Admin)]
    [Route("settings")]
    public async Task<OperationResult> UpdateSettings([FromBody] CmsSettingsModel model)
    {
        return await cmsService.UpdateSettings(model);
    }

    // ── Pages ────────────────────────────────────────────────────────────────

    [HttpGet]
    [Route("pages")]
    public async Task<OperationDataResult<List<CmsPageListModel>>> GetAllPages()
    {
        return await cmsService.GetAllPages();
    }

    [HttpGet]
    [Route("pages/{id:int}")]
    public async Task<OperationDataResult<CmsPageModel>> GetPage(int id)
    {
        return await cmsService.GetPage(id);
    }

    [HttpPost]
    [Authorize(Roles = EformRole.Admin)]
    [Route("pages")]
    public async Task<OperationResult> CreatePage([FromBody] CmsPageModel model)
    {
        return await cmsService.CreatePage(model);
    }

    [HttpPut]
    [Authorize(Roles = EformRole.Admin)]
    [Route("pages/{id:int}")]
    public async Task<OperationResult> UpdatePage(int id, [FromBody] CmsPageModel model)
    {
        return await cmsService.UpdatePage(id, model);
    }

    [HttpDelete]
    [Authorize(Roles = EformRole.Admin)]
    [Route("pages/{id:int}")]
    public async Task<OperationResult> DeletePage(int id)
    {
        return await cmsService.DeletePage(id);
    }

    // ── Menus ────────────────────────────────────────────────────────────────

    [HttpGet]
    [Route("menus")]
    public async Task<OperationDataResult<List<CmsMenuModel>>> GetAllMenus()
    {
        return await cmsService.GetAllMenus();
    }

    [HttpGet]
    [Route("menus/{id:int}")]
    public async Task<OperationDataResult<CmsMenuModel>> GetMenu(int id)
    {
        return await cmsService.GetMenu(id);
    }

    [HttpPost]
    [Authorize(Roles = EformRole.Admin)]
    [Route("menus")]
    public async Task<OperationResult> CreateMenu([FromBody] CmsMenuModel model)
    {
        return await cmsService.CreateMenu(model);
    }

    [HttpDelete]
    [Authorize(Roles = EformRole.Admin)]
    [Route("menus/{id:int}")]
    public async Task<OperationResult> DeleteMenu(int id)
    {
        return await cmsService.DeleteMenu(id);
    }

    [HttpPut]
    [Authorize(Roles = EformRole.Admin)]
    [Route("menus/{menuId:int}/items")]
    public async Task<OperationResult> SaveMenuItems(int menuId, [FromBody] List<CmsMenuItemSaveModel> items)
    {
        return await cmsService.SaveMenuItems(menuId, items);
    }
}
