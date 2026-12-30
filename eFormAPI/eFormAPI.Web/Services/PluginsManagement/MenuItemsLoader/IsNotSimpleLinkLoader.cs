// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.PluginsManagement.MenuItemsLoader;

using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using System.Collections.Generic;
using System.Linq;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;

public class IsNotSimpleLinkLoader(BaseDbContext dbContext) : AbstractLoader(dbContext)
{
    private readonly BaseDbContext _dbContext = dbContext;

    public override bool IsExecute(PluginMenuItemModel menuItem)
        => menuItem.Type != MenuItemTypeEnum.Link;

    public override void Load(PluginMenuItemModel menuItem, string pluginId, int? parentId)
    {
        int currentPosition;

        if (menuItem.Type == MenuItemTypeEnum.Dropdown)
        {
            currentPosition = (_dbContext.MenuItems
                .Where(x => x.ParentId == null)
                .Max(x => (int?)x.Position) ?? 0) + menuItem.Position + 1;
        }
        else
        {
            currentPosition = parentId != null
                ? menuItem.Position
                : (_dbContext.MenuItems
                    .Where(x => x.ParentId == null)
                    .Max(x => (int?)x.Position) ?? 0) + menuItem.Position + 1;
        }

        var newMenuItem = new MenuItem()
        {
            E2EId = menuItem.E2EId,
            Name = menuItem.Type == MenuItemTypeEnum.Dropdown ? "Dropdown" : menuItem.Name,
            Link = menuItem.Link,
            Type = menuItem.Type,
            Position = currentPosition,
            MenuTemplateId = null,
            ParentId = parentId
        };

        _dbContext.MenuItems.Add(newMenuItem);
        _dbContext.SaveChanges();

        foreach (var translation in menuItem.Translations
                     .Select(menuItemTranslation => new MenuItemTranslation
                     {
                         Language = menuItemTranslation.Language,
                         LocaleName = menuItemTranslation.LocaleName,
                         Name = menuItemTranslation.Name,
                         MenuItemId = newMenuItem.Id
                     }))
        {
            _dbContext.MenuItemTranslations.Add(translation);
            _dbContext.SaveChanges();
        }

        if (menuItem.ChildItems.Any())
        {
            foreach (var menuItemChild in menuItem.ChildItems)
            {
                var loaders = new List<AbstractLoader>()
                {
                    new SimpleLinkLoader(_dbContext),
                    new IsNotSimpleLinkLoader(_dbContext)
                };

                foreach (var loader in loaders.Where(loader => loader.IsExecute(menuItemChild)))
                {
                    loader.Load(menuItemChild, pluginId, newMenuItem.Id);
                }
            }
        }
    }
}