// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.PluginsManagement.MenuItemsLoader;

using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;

public abstract class AbstractLoader(BaseDbContext dbContext)
{
    private readonly BaseDbContext _dbContext = dbContext;

    public abstract bool IsExecute(PluginMenuItemModel menuItem);

    public abstract void Load(PluginMenuItemModel menuItem, string pluginId, int? parentId);
}