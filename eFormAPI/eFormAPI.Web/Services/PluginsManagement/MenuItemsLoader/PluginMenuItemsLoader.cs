// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.PluginsManagement.MenuItemsLoader;

using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using System.Collections.Generic;
using Microting.EformAngularFrontendBase.Infrastructure.Data;

public class PluginMenuItemsLoader
{
    private readonly BaseDbContext _dbContext;
    private readonly List<AbstractLoader> _loaders;
    private readonly string _pluginId;

    public PluginMenuItemsLoader(BaseDbContext dbContext, string pluginId)
    {
        _dbContext = dbContext;
        _pluginId = pluginId;
        _loaders = new List<AbstractLoader>()
        {
            new SimpleLinkLoader(_dbContext),
            new IsNotSimpleLinkLoader(_dbContext)
        };
    }

    public void Load(List<PluginMenuItemModel> menuItems)
    {
        foreach(var menuItem in menuItems)
        {
            foreach(var loader in _loaders)
            {
                if (loader.IsExecute(menuItem))
                {
                    loader.Load(menuItem, _pluginId, null);
                }
            }
        }
    }
}