// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.NavigationMenu.Builder;

using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;

public abstract class AbstractBehavior(
    BaseDbContext dbContext,
    NavigationMenuItemModel menuItemModel,
    int? parentId = null)
{
    protected readonly BaseDbContext DbContext = dbContext;
    protected readonly int? ParentId = parentId;
    public NavigationMenuItemModel MenuItemModel { get; set; } = menuItemModel;

    public abstract bool IsExecute();

    public abstract void Setup(MenuItem menuItem);

    protected void SetTranslations(int menuItemId)
    {
        foreach(var translationModel in MenuItemModel.Translations)
        {
            var menuItemTranslation = new MenuItemTranslation()
            {
                MenuItemId = menuItemId,
                LocaleName = translationModel.LocaleName,
                Name = translationModel.Name,
                Language = translationModel.Language
            };

            DbContext.MenuItemTranslations.Add(menuItemTranslation);
            DbContext.SaveChanges();
        }
    }

}