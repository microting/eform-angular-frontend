// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.PluginsManagement.MenuItemsLoader;

using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using System.Linq;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;

public class SimpleLinkLoader(BaseDbContext dbContext) : AbstractLoader(dbContext)
{
    private readonly BaseDbContext _dbContext = dbContext;

    public override bool IsExecute(PluginMenuItemModel menuItem)
        => menuItem.Type == MenuItemTypeEnum.Link;

    public override void Load(PluginMenuItemModel MenuItem, string pluginId, int? parentId)
    {
        var menuTemplate = new MenuTemplate()
        {
            Name = MenuItem.MenuTemplate.Name,
            E2EId = MenuItem.MenuTemplate.E2EId,
            DefaultLink = MenuItem.MenuTemplate.DefaultLink,
            EformPluginId = _dbContext.EformPlugins.Single(x => x.PluginId == pluginId).Id
        };

        _dbContext.MenuTemplates.Add(menuTemplate);
        _dbContext.SaveChanges();

        foreach (var translation in MenuItem.MenuTemplate.Translations)
        {
            var menuTemplateTranslation = new MenuTemplateTranslation
            {
                Language = translation.Language,
                LocaleName = translation.LocaleName,
                Name = translation.Name,
                MenuTemplateId = menuTemplate.Id
            };

            _dbContext.MenuTemplateTranslations.Add(menuTemplateTranslation);
            _dbContext.SaveChanges();
        }

        MenuTemplatePermissionWriter.Link(_dbContext, menuTemplate.Id, MenuItem.MenuTemplate.Permissions);

        var newMenuItem = new MenuItem()
        {
            E2EId = MenuItem.E2EId,
            Name = MenuItem.Name,
            Link = MenuItem.Link,
            Type = MenuItem.Type,
            Position = parentId != null 
                ? MenuItem.Position 
                : (_dbContext.MenuItems.Where(x => x.ParentId == null).Max(x => (int?)x.Position) ?? 0) + MenuItem.Position + 1,
            MenuTemplateId = menuTemplate.Id,
            ParentId = parentId
        };

        _dbContext.MenuItems.Add(newMenuItem);
        _dbContext.SaveChanges();

        foreach (var menuItemTranslation in MenuItem.Translations)
        {
            var translation = new MenuItemTranslation
            {
                Language = menuItemTranslation.Language,
                LocaleName = menuItemTranslation.LocaleName,
                Name = menuItemTranslation.Name,
                MenuItemId = newMenuItem.Id
            };

            _dbContext.MenuItemTranslations.Add(translation);
            _dbContext.SaveChanges();
        }
    }
}