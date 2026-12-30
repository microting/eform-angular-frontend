// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Threading.Tasks;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using eFormAPI.Web.Services.NavigationMenu;
using System.Collections.Generic;
using MenuModel = eFormAPI.Web.Infrastructure.Models.Menu.MenuModel;

namespace eFormAPI.Web.Abstractions;

public interface IMenuService
{
    Task<OperationDataResult<MenuModel>> GetCurrentUserMenu();
    Task<OperationResult> ResetCurrentUserMenu();
    Task<OperationDataResult<NavigationMenuModel>> GetCurrentNavigationMenu();
    Task<OperationDataResult<NavigationMenuModel>> UpdateCurrentUserMenu(List<NavigationMenuItemModel> menuItemModels);
       
}