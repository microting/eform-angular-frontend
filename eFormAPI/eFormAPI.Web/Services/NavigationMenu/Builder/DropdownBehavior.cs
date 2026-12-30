// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.NavigationMenu.Builder;

using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;

public class DropdownBehavior : AbstractBehavior
{
    public DropdownBehavior(BaseDbContext dbContext, NavigationMenuItemModel menuItemModel, int? parentId = null) 
        : base(dbContext, menuItemModel, parentId)
    {
    }

    public override bool IsExecute()
        => MenuItemModel.Type == MenuItemTypeEnum.Dropdown;

    public override void Setup(MenuItem menuItem)
    {
        menuItem.Name = "Dropdown";
        menuItem.MenuTemplateId = null; // because menuitem is dropdown
        menuItem.ParentId = null; // null is always

        DbContext.MenuItems.Add(menuItem);
        DbContext.SaveChanges();

        //Set translation for menu item
        SetTranslations(menuItem.Id);

        foreach (var securityGroupId in MenuItemModel.SecurityGroupsIds)
        {
            var menuItemSecurityGroup = new MenuItemSecurityGroup()
            {
                SecurityGroupId = securityGroupId,
                MenuItemId = menuItem.Id
            };

            DbContext.MenuItemSecurityGroups.Add(menuItemSecurityGroup);
            DbContext.SaveChanges();
        }

        for (int i = 0; i < MenuItemModel.Children.Count; i++)
        {
            var menuItemBuilder = new MenuItemBuilder(DbContext, MenuItemModel.Children[i], i, menuItem.Id);

            menuItemBuilder.Build();
        }
    }
}