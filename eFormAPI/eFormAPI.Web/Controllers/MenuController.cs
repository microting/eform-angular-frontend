// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using eFormAPI.Web.Services.NavigationMenu;
using System.Collections.Generic;
using MenuModel = eFormAPI.Web.Infrastructure.Models.Menu.MenuModel;

namespace eFormAPI.Web.Controllers;

[Authorize]
public class MenuController(IMenuService menuService) : Controller
{
    [HttpGet]
    [Route("api/menu/current-user")]
    public Task<OperationDataResult<MenuModel>> GetCurrentUserMenu()
    {
        return menuService.GetCurrentUserMenu();
    }

    [HttpGet]
    [Route("api/navigation-menu")]
    public async Task<OperationDataResult<NavigationMenuModel>> GetCurrentNavigationMenu()
    {
        return await menuService.GetCurrentNavigationMenu();
    }

    [HttpPut]
    [Route("api/navigation-menu")]
    public Task<OperationDataResult<NavigationMenuModel>> UpdateCurrentUserMenu([FromBody]List<NavigationMenuItemModel> menuItemModels)
    {
        return menuService.UpdateCurrentUserMenu(menuItemModels);
    }

    [HttpPost]
    [Route("api/navigation-menu/reset")]
    public Task<OperationResult> ResetCurrentUserMenu()
    {
        return menuService.ResetCurrentUserMenu();
    }
}