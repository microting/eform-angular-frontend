// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.NavigationMenu.Builder;

using System.Collections.Generic;
using System.Linq;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;

public class MenuItemBuilder
{
    public NavigationMenuItemModel MenuItemModel { get; set; }

    private int currentPosition = 0;
    private List<AbstractBehavior> _behaviors;

    private readonly BaseDbContext _dbContext;

    public MenuItemBuilder(BaseDbContext dbContext, NavigationMenuItemModel menuItemModel, int currentPosition, int? parentId = null)
    {
        MenuItemModel = menuItemModel;
        _dbContext = dbContext;
        this.currentPosition = currentPosition;
        _behaviors = new List<AbstractBehavior>()
        {
            new SimpleLinkBehavior(_dbContext, MenuItemModel, parentId),
            new CustomLinkBehavior(_dbContext, MenuItemModel, parentId),
            new DropdownBehavior(_dbContext, MenuItemModel, parentId)
        };
    }

    public MenuItem Build()
    {
        var menuItemParent = new MenuItem()
        {
            Position = currentPosition,
            Type = MenuItemModel.Type,
            Link = MenuItemModel.Link,
            E2EId = MenuItemModel.E2EId,
            IsInternalLink = MenuItemModel.IsInternalLink,
            IconName = MenuItemModel.Icon
        };

        foreach (var behavior in _behaviors.Where(behavior => behavior.IsExecute()))
        {
            behavior.Setup(menuItemParent);
        }

        return menuItemParent;
    }
}