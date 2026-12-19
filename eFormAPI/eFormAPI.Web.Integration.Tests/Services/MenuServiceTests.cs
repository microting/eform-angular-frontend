/*
The MIT License (MIT)

Copyright (c) 2007 - 2021 Microting A/S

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

using NUnit.Framework;
using eFormAPI.Web.Integration.Tests.Identity;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Services;
using eFormAPI.Web.Services.NavigationMenu;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Microting.eFormApi.BasePn;
using Microting.eFormApi.BasePn.Abstractions;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microting.eFormApi.BasePn.Infrastructure.Consts;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using MenuModel = eFormAPI.Web.Infrastructure.Models.Menu.MenuModel;
using WebMenuItem = eFormAPI.Web.Infrastructure.Models.Menu.MenuItemModel;
using PluginHeaderMenu = Microting.eFormApi.BasePn.Infrastructure.Models.Application.MenuModel;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Permissions;

namespace eFormAPI.Web.Integration.Tests.Services
{
    [TestFixture]
    public class MenuServiceTests : DbTestFixture
    {
        private ILogger<MenuService> _logger;
        private IClaimsService _claimsService;
        private IUserService _userService;
        private IServiceProvider _serviceProvider;
        private ILocalizationService _localizationService;
        private MenuService _menuService;
        private IdentityTestHost _identityHost;

        public override void DoSetup()
        {
            _logger = Substitute.For<ILogger<MenuService>>();
            _claimsService = Substitute.For<IClaimsService>();
            _userService = Substitute.For<IUserService>();
            _serviceProvider = Substitute.For<IServiceProvider>();
            _localizationService = Substitute.For<ILocalizationService>();

            _localizationService.GetString(Arg.Any<string>())
                .Returns(args => args.Arg<string>());

            _identityHost = new IdentityTestHost(DbContext);

            _menuService = new MenuService(
                _logger,
                DbContext,
                _claimsService,
                _userService,
                _serviceProvider,
                _localizationService,
                _identityHost.UserManager);
        }

        // Runs before the base TearDown, which disposes DbContext.
        [TearDown]
        public async Task DisposeIdentityHost()
        {
            if (_identityHost != null)
            {
                await _identityHost.DisposeAsync();
            }
        }

        [Test]
        public void MenuService_InitializesCorrectly()
        {
            // Assert
            Assert.That(_menuService, Is.Not.Null);
        }

        private MenuItem AddItem(string name, int? parentId, int? pluginId, int position)
        {
            int? templateId = null;
            if (parentId != null)
            {
                var template = new MenuTemplate { Name = name, E2EId = name, DefaultLink = "/" + name, EformPluginId = pluginId };
                DbContext.MenuTemplates.Add(template);
                DbContext.SaveChanges();
                templateId = template.Id;
            }
            var item = new MenuItem
            {
                Name = name, E2EId = name, Link = "/" + name, Position = position, ParentId = parentId,
                MenuTemplateId = templateId,
                Type = parentId == null ? MenuItemTypeEnum.Dropdown : MenuItemTypeEnum.Link,
            };
            DbContext.MenuItems.Add(item);
            DbContext.SaveChanges();
            DbContext.MenuItemTranslations.Add(new MenuItemTranslation
                { MenuItemId = item.Id, Name = name, LocaleName = LocaleNames.English, Language = "English" });
            DbContext.SaveChanges();
            return item;
        }

        private async Task<OperationDataResult<MenuModel>> GetMenuForAsync(bool delegated)
        {
            var email = $"menu-{Guid.NewGuid():N}@example.test";
            var user = new EformUser
            {
                UserName = email, Email = email, FirstName = "Menu", LastName = "Tester",
                Locale = "en-US", TimeZone = "Europe/Copenhagen", Formats = "de-DE", EmailConfirmed = true
            };
            var created = await _identityHost.UserManager.CreateAsync(user);
            Assert.That(created.Succeeded, Is.True, string.Join(" ", created.Errors.Select(e => e.Description)));
            _identityHost.TrackForCleanup(user.Id);
            if (delegated)
            {
                await _identityHost.AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingDelegated,
                    Guid.NewGuid().ToString("N"));
            }

            _userService.Role.Returns(EformRole.Admin);
            _userService.IsInRole(Arg.Any<string>()).Returns(ci => ci.Arg<string>() == EformRole.Admin);
            _userService.GetCurrentUserLocale().Returns(LocaleNames.English);
            _userService.GetCurrentUserFullName().Returns("Stored Name");
            _userService.GetCurrentUserAsync().Returns(user);
            _claimsService.GetUserClaimsNames(Arg.Any<int>()).Returns(new List<string>());

            var result = await _menuService.GetCurrentUserMenu();
            Assert.That(result.Success, Is.True, result.Message);
            return result;
        }

        private static IEnumerable<string> RightMenuE2EIds(OperationDataResult<MenuModel> result)
            => result.Model.RightMenu.SelectMany(x => x.MenuItems.Select(c => c.E2EId).Prepend(x.E2EId));

        [Test]
        public async Task GetCurrentMenu_ForADelegatedPrincipal_OmitsSettingsAndChangePassword()
        {
            var result = await GetMenuForAsync(delegated: true);

            Assert.That(RightMenuE2EIds(result), Has.None.EqualTo("settings"));
            Assert.That(RightMenuE2EIds(result), Has.None.EqualTo("change-password"));
        }

        [Test]
        public async Task GetCurrentMenu_ForADelegatedPrincipal_KeepsTheUserNodeAndTheRest()
        {
            var result = await GetMenuForAsync(delegated: true);

            var userNode = result.Model.RightMenu.Single(x => x.Name == "Stored Name");
            Assert.That(userNode.MenuItems, Is.Not.Empty);
            Assert.That(RightMenuE2EIds(result), Does.Contain("sign-out"));
            Assert.That(RightMenuE2EIds(result), Does.Contain("open-source-licenses"));
        }

        [Test]
        public async Task GetCurrentMenu_ForAnOrdinaryUser_KeepsSettingsAndChangePassword()
        {
            var result = await GetMenuForAsync(delegated: false);

            Assert.That(RightMenuE2EIds(result), Does.Contain("settings"));
            Assert.That(RightMenuE2EIds(result), Does.Contain("change-password"));
        }

        [TestCase("kanban", new[] { "PluginOnlyTest-Boards" })] // the dropdown also holds a main-app link (Sites)
        [TestCase(EformRole.Admin, new[] { "PluginOnlyTest-Boards", "PluginOnlyTest-Sites" })]
        public async Task GetCurrentUserMenu_MixedDropdown_PluginOnlyUserGetsOnlyItsPluginLinks(string role, string[] expected)
        {
            var plugin = new EformPlugin { PluginId = "plugin-only-test-pn", ConnectionString = "", Status = 1 };
            DbContext.EformPlugins.Add(plugin);
            DbContext.SaveChanges();
            var dropdown = AddItem("PluginOnlyTest-Dropdown", null, null, 9000);
            AddItem("PluginOnlyTest-Boards", dropdown.Id, plugin.Id, 1);
            AddItem("PluginOnlyTest-Sites", dropdown.Id, null, 2);
            var created = DbContext.MenuItems.Where(x => x.Name.StartsWith("PluginOnlyTest-")).Select(x => x.Id).ToList();
            try
            {
                _userService.Role.Returns(role);
                _userService.IsInRole(Arg.Any<string>()).Returns(ci => ci.Arg<string>() == role);
                _userService.GetCurrentUserLocale().Returns(LocaleNames.English);
                _userService.GetCurrentUserAsync().Returns(new EformUser { Id = 987654 });
                _claimsService.GetUserClaimsNames(Arg.Any<int>()).Returns(new List<string>());

                var result = await _menuService.GetCurrentUserMenu();

                Assert.That(result.Success, Is.True, result.Message);
                var kept = result.Model.LeftMenu.Single(x => x.E2EId == "PluginOnlyTest-Dropdown");
                Assert.That(kept.MenuItems.Select(x => x.E2EId), Is.EqualTo(expected),
                    string.Join(",", kept.MenuItems.Select(x => $"{x.E2EId}/{x.Name}")));
                if (role == "kanban")
                {
                    Assert.That(result.Model.LeftMenu.SelectMany(x => x.MenuItems.Select(c => c.E2EId).Prepend(x.E2EId)),
                        Has.None.EqualTo("PluginOnlyTest-Sites"));
                }
            }
            finally
            {
                // ClearDb truncates another schema, so remove the rows here.
                DbContext.MenuItemTranslations.RemoveRange(DbContext.MenuItemTranslations.Where(x => created.Contains(x.MenuItemId)));
                DbContext.MenuItems.RemoveRange(DbContext.MenuItems.Where(x => created.Contains(x.Id)));
                DbContext.SaveChanges();
                DbContext.MenuTemplates.RemoveRange(DbContext.MenuTemplates.Where(x => x.Name.StartsWith("PluginOnlyTest-")));
                DbContext.EformPlugins.Remove(plugin);
                DbContext.SaveChanges();
            }
        }

        [Test]
        public async Task GetCurrentUserMenu_DropdownGuards_AreUnionOfChildren()
        {
            var dropdown = AddItem("GuardUnionTest-Dropdown", null, null, 9100);
            var first = AddItem("GuardUnionTest-A", dropdown.Id, null, 1);
            var second = AddItem("GuardUnionTest-B", dropdown.Id, null, 2);
            var permissions = new List<Permission>();
            foreach (var (item, claim) in new[] { (first, "guard_union_a"), (second, "guard_union_b") })
            {
                var permission = new Permission { PermissionName = claim, ClaimName = claim, PermissionTypeId = 1 };
                DbContext.Permissions.Add(permission);
                DbContext.SaveChanges();
                DbContext.MenuTemplatePermissions.Add(new MenuTemplatePermission
                    { MenuTemplateId = item.MenuTemplateId.Value, PermissionId = permission.Id });
                DbContext.SaveChanges();
                permissions.Add(permission);
            }
            var created = DbContext.MenuItems.Where(x => x.Name.StartsWith("GuardUnionTest-")).Select(x => x.Id).ToList();
            try
            {
                _userService.Role.Returns(EformRole.Admin);
                _userService.IsInRole(Arg.Any<string>()).Returns(ci => ci.Arg<string>() == EformRole.Admin);
                _userService.GetCurrentUserLocale().Returns(LocaleNames.English);
                _userService.GetCurrentUserAsync().Returns(new EformUser { Id = 987654 });
                _claimsService.GetUserClaimsNames(Arg.Any<int>()).Returns(new List<string>());

                var result = await _menuService.GetCurrentUserMenu();

                Assert.That(result.Success, Is.True, result.Message);
                var kept = result.Model.LeftMenu.Single(x => x.E2EId == "GuardUnionTest-Dropdown");
                Assert.That(kept.Guards, Is.EquivalentTo(new[] { "guard_union_a", "guard_union_b" }));
            }
            finally
            {
                DbContext.MenuTemplatePermissions.RemoveRange(DbContext.MenuTemplatePermissions
                    .Where(x => permissions.Select(p => p.Id).Contains(x.PermissionId)));
                DbContext.Permissions.RemoveRange(permissions);
                DbContext.MenuItemTranslations.RemoveRange(DbContext.MenuItemTranslations.Where(x => created.Contains(x.MenuItemId)));
                DbContext.MenuItems.RemoveRange(DbContext.MenuItems.Where(x => created.Contains(x.Id)));
                DbContext.SaveChanges();
                DbContext.MenuTemplates.RemoveRange(DbContext.MenuTemplates.Where(x => x.Name.StartsWith("GuardUnionTest-")));
                DbContext.SaveChanges();
            }
        }

        [Test]
        public async Task GetCurrentUserMenu_PluginItemWithBadgeUrl_CarriesItAndOthersDoNot()
        {
            var plugin = Substitute.For<IEformPlugin>();
            plugin.PluginId.Returns("badge-test-pn");
            plugin.HeaderMenu(Arg.Any<IServiceProvider>())
                .Returns(new PluginHeaderMenu());
            plugin.GetNavigationMenu(Arg.Any<IServiceProvider>()).Returns(new List<PluginMenuItemModel>
            {
                new()
                {
                    E2EId = "BadgeTest-Dropdown",
                    ChildItems = { new PluginMenuItemModel { E2EId = "BadgeTest-Leads", BadgeUrl = "api/badge-test/count" } }
                }
            });
            var dropdown = AddItem("BadgeTest-Dropdown", null, null, 9200);
            AddItem("BadgeTest-Leads", dropdown.Id, null, 1);
            AddItem("BadgeTest-Other", dropdown.Id, null, 2);
            var created = DbContext.MenuItems.Where(x => x.Name.StartsWith("BadgeTest-")).Select(x => x.Id).ToList();
            Program.EnabledPlugins.Add(plugin);
            try
            {
                _userService.Role.Returns(EformRole.Admin);
                _userService.IsInRole(Arg.Any<string>()).Returns(ci => ci.Arg<string>() == EformRole.Admin);
                _userService.GetCurrentUserLocale().Returns(LocaleNames.English);
                _userService.GetCurrentUserAsync().Returns(new EformUser { Id = 987654 });
                _claimsService.GetUserClaimsNames(Arg.Any<int>()).Returns(new List<string>());

                var result = await _menuService.GetCurrentUserMenu();

                Assert.That(result.Success, Is.True, result.Message);
                var kept = result.Model.LeftMenu.Single(x => x.E2EId == "BadgeTest-Dropdown");
                Assert.That(kept.BadgeUrl, Is.Null);
                Assert.That(kept.MenuItems.Single(x => x.E2EId == "BadgeTest-Leads").BadgeUrl, Is.EqualTo("api/badge-test/count"));
                Assert.That(kept.MenuItems.Single(x => x.E2EId == "BadgeTest-Other").BadgeUrl, Is.Null);
            }
            finally
            {
                Program.EnabledPlugins.Remove(plugin);
                DbContext.MenuItemTranslations.RemoveRange(DbContext.MenuItemTranslations.Where(x => created.Contains(x.MenuItemId)));
                DbContext.MenuItems.RemoveRange(DbContext.MenuItems.Where(x => created.Contains(x.Id)));
                DbContext.SaveChanges();
                DbContext.MenuTemplates.RemoveRange(DbContext.MenuTemplates.Where(x => x.Name.StartsWith("BadgeTest-")));
                DbContext.SaveChanges();
            }
        }

        [Test]
        public void ApplyBadgeUrls_NoPluginDeclaresOne_LeavesEveryItemWithoutBadge()
        {
            var items = new List<WebMenuItem>
            {
                new() { E2EId = "leads", MenuItems = { new() { E2EId = "child" } } }
            };

            MenuService.ApplyBadgeUrls(items, new List<PluginMenuItemModel>
            {
                new() { E2EId = "leads" },
                new() { E2EId = "child", BadgeUrl = " " }
            });

            Assert.That(items.SelectMany(x => x.MenuItems.Prepend(x)).Select(x => x.BadgeUrl), Is.All.Null);
        }

        [Test]
        public void ApplyBadgeUrls_TopLevelPluginLink_GetsItsBadgeUrl()
        {
            var items = new List<WebMenuItem> { new() { E2EId = "leads" } };

            MenuService.ApplyBadgeUrls(items, new List<PluginMenuItemModel> { new() { E2EId = "leads", BadgeUrl = "api/crm/count" } });

            Assert.That(items[0].BadgeUrl, Is.EqualTo("api/crm/count"));
        }

        [Test]
        public async Task UpdateCurrentUserMenu_LinkNamingExistingTemplate_KeepsMenuTemplateId()
        {
            var template = new MenuTemplate { Name = "TemplateKeptTest-link", E2EId = "template-kept-link", DefaultLink = "/fictional" };
            DbContext.MenuTemplates.Add(template);
            await DbContext.SaveChangesAsync();
            try
            {
                var result = await _menuService.UpdateCurrentUserMenu(new List<NavigationMenuItemModel>
                {
                    LinkModel("template-kept-link", template.Id)
                });

                Assert.That(result.Success, Is.True);
                var saved = await DbContext.MenuItems.SingleAsync(x => x.E2EId == "template-kept-link");
                Assert.That(saved.MenuTemplateId, Is.EqualTo(template.Id));
            }
            finally
            {
                await RemoveSavedLinkAsync("template-kept-link");
                DbContext.MenuTemplates.Remove(template);
                await DbContext.SaveChangesAsync();
            }
        }

        [Test]
        public async Task UpdateCurrentUserMenu_LinkNamingMissingTemplate_LeavesMenuTemplateIdNull()
        {
            try
            {
                var result = await _menuService.UpdateCurrentUserMenu(new List<NavigationMenuItemModel>
                {
                    LinkModel("template-missing-link", 987654)
                });

                Assert.That(result.Success, Is.True);
                var saved = await DbContext.MenuItems.SingleAsync(x => x.E2EId == "template-missing-link");
                Assert.That(saved.MenuTemplateId, Is.Null);
            }
            finally
            {
                await RemoveSavedLinkAsync("template-missing-link");
            }
        }

        [Test]
        public async Task UpdateCurrentUserMenu_LinkNamingAnotherLinksTemplate_LeavesMenuTemplateIdNull()
        {
            var other = new MenuTemplate { Name = "TemplateKeptTest-other", E2EId = "template-other-link", DefaultLink = "/other" };
            DbContext.MenuTemplates.Add(other);
            await DbContext.SaveChangesAsync();
            try
            {
                var result = await _menuService.UpdateCurrentUserMenu(new List<NavigationMenuItemModel>
                {
                    LinkModel("template-foreign-link", other.Id)
                });

                Assert.That(result.Success, Is.True);
                var saved = await DbContext.MenuItems.SingleAsync(x => x.E2EId == "template-foreign-link");
                Assert.That(saved.MenuTemplateId, Is.Null);
            }
            finally
            {
                await RemoveSavedLinkAsync("template-foreign-link");
                DbContext.MenuTemplates.Remove(other);
                await DbContext.SaveChangesAsync();
            }
        }

        private async Task RemoveSavedLinkAsync(string e2eId)
        {
            var ids = DbContext.MenuItems.Where(x => x.E2EId == e2eId).Select(x => x.Id).ToList();
            DbContext.MenuItemTranslations.RemoveRange(DbContext.MenuItemTranslations.Where(x => ids.Contains(x.MenuItemId)));
            DbContext.MenuItems.RemoveRange(DbContext.MenuItems.Where(x => ids.Contains(x.Id)));
            await DbContext.SaveChangesAsync();
        }

        private static NavigationMenuItemModel LinkModel(string e2eId, int? templateId) => new()
        {
            E2EId = e2eId,
            Name = e2eId,
            Type = MenuItemTypeEnum.Link,
            Link = "/" + e2eId,
            RelatedTemplateItemId = templateId,
            Translations = new List<NavigationMenuTranslationModel>(),
            SecurityGroupsIds = new List<int>(),
            Children = new List<NavigationMenuItemModel>()
        };
    }
}
