// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.NavigationMenu.Builder;

using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using System.Linq;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;

public class SimpleLinkBehavior : AbstractBehavior
{
    public SimpleLinkBehavior(BaseDbContext dbContext, NavigationMenuItemModel menuItemModel, int? parentId = null)
        : base(dbContext, menuItemModel, parentId)
    {

    }
    public override bool IsExecute()
        => MenuItemModel.Type == MenuItemTypeEnum.Link;

    public override void Setup(MenuItem menuItem)
    {
        menuItem.Name = MenuItemModel.Name;
        // Keep the template link (plugin reseeds delete by template). Only a template that exists and is this link's
        // own (same E2EId) is kept, so a stale or foreign id stays null instead of attaching the link elsewhere.
        var templateId = MenuItemModel.RelatedTemplateItemId;
        if (templateId.HasValue
            && DbContext.MenuTemplates.Any(x => x.Id == templateId.Value && x.E2EId == MenuItemModel.E2EId))
        {
            menuItem.MenuTemplateId = templateId.Value;
        }
        menuItem.E2EId = MenuItemModel.E2EId;
        menuItem.ParentId = ParentId;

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
    }
}