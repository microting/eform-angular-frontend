/*
The MIT License (MIT)

Copyright (c) 2007 - 2026 Microting A/S

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/

using System;
using System.Collections.Generic;
using System.Linq;
using eFormAPI.Web.Services.PluginsManagement.MenuItemsLoader;
using Microsoft.EntityFrameworkCore;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services
{
    /// <summary>
    /// The loaders place a new top-level item after the highest top-level position. With no top-level
    /// items at all (issue #8248) that maximum is empty and must count as 0 instead of throwing.
    /// </summary>
    [TestFixture]
    public class PluginMenuItemsLoaderEmptyMenuTests : DbTestFixture
    {
        // An empty maximum counts as 0, so the first item lands at 0 + its position + 1 and the
        // second one after it. The dropdown's child keeps its own position.
        [TestCase(false, 1, 3, TestName = "Load_NoTopLevelMenuItems_DropdownFirst_StartsAfterAnEmptyMenu")]
        [TestCase(true, 3, 2, TestName = "Load_NoTopLevelMenuItems_LinkFirst_StartsAfterAnEmptyMenu")]
        public void Load_NoTopLevelMenuItems(bool linkFirst, int dropdownPosition, int linkPosition)
        {
            // ClearDb does not reach MenuItems in this schema and other fixtures rely on the seeded
            // menu, so empty it inside a transaction that is rolled back.
            DbContext.Database.CreateExecutionStrategy().Execute(() =>
            {
                using var transaction = DbContext.Database.BeginTransaction();
                try
                {
                    DbContext.Database.ExecuteSqlRaw(
                        "SET FOREIGN_KEY_CHECKS = 0; DELETE FROM `MenuItems`; SET FOREIGN_KEY_CHECKS = 1;");
                    Assert.That(DbContext.MenuItems, Is.Empty);

                    var pluginId = $"test-plugin-{Guid.NewGuid():N}";
                    DbContext.EformPlugins.Add(new EformPlugin { PluginId = pluginId });
                    DbContext.SaveChanges();

                    var dropdown = new PluginMenuItemModel
                    {
                        E2EId = $"{pluginId}-dropdown",
                        Name = "Dropdown",
                        Type = MenuItemTypeEnum.Dropdown,
                        Position = 0,
                        ChildItems = new List<PluginMenuItemModel> { LinkItem($"{pluginId}-child", 0) }
                    };
                    var topLevelLink = LinkItem($"{pluginId}-link", 1);

                    var items = linkFirst
                        ? new List<PluginMenuItemModel> { topLevelLink, dropdown }
                        : new List<PluginMenuItemModel> { dropdown, topLevelLink };

                    Assert.DoesNotThrow(() => new PluginMenuItemsLoader(DbContext, pluginId).Load(items));

                    var positions = DbContext.MenuItems.Where(x => x.E2EId.StartsWith(pluginId))
                        .ToDictionary(x => x.E2EId, x => x.Position);
                    Assert.That(positions, Is.EquivalentTo(new Dictionary<string, int>
                    {
                        [$"{pluginId}-dropdown"] = dropdownPosition,
                        [$"{pluginId}-child"] = 0,
                        [$"{pluginId}-link"] = linkPosition
                    }));
                }
                finally
                {
                    transaction.Rollback();
                }
            });
        }

        private static PluginMenuItemModel LinkItem(string e2eId, int position)
        {
            return new PluginMenuItemModel
            {
                E2EId = e2eId,
                Name = e2eId,
                Link = $"/{e2eId}",
                Type = MenuItemTypeEnum.Link,
                Position = position,
                MenuTemplate = new PluginMenuTemplateModel
                {
                    Name = e2eId,
                    E2EId = e2eId,
                    DefaultLink = $"/{e2eId}",
                    Permissions = new List<PluginMenuTemplatePermissionModel>()
                }
            };
        }
    }
}
