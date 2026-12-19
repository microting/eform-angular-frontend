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

using Sentry;

namespace eFormAPI.Web.Services;

using Hosting.Enums;
using NavigationMenu;
using NavigationMenu.Builder;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Consts;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using Abstractions;
using eFormAPI.Web.Abstractions.Security;
using Microsoft.Extensions.Logging;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using eFormAPI.Web.Hosting.Security;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.EformAngularFrontendBase.Infrastructure.Data.Entities.Menu;
using MenuItemModel = eFormAPI.Web.Infrastructure.Models.Menu.MenuItemModel;
using MenuModel = eFormAPI.Web.Infrastructure.Models.Menu.MenuModel;

public class MenuService(
    ILogger<MenuService> logger,
    BaseDbContext dbContext,
    IClaimsService claimsService,
    IUserService userService,
    IServiceProvider serviceProvider,
    ILocalizationService localizationService,
    UserManager<EformUser> userManager)
    : IMenuService
{
    public async Task<OperationDataResult<NavigationMenuModel>> UpdateCurrentUserMenu(
        List<NavigationMenuItemModel> menuItemModels)
    {
        // Step 1. Firstly remove all menu items from database
        var actualMenu = await dbContext.MenuItems.ToListAsync();

        dbContext.MenuItems.RemoveRange(actualMenu);
        await dbContext.SaveChangesAsync();

        // Step 2. Traversal collection and add to database depend on menu item type
        for (var i = 0; i < menuItemModels.Count; i++)
        {
            var menuItemBuilder = new MenuItemBuilder(dbContext, menuItemModels[i], i);

            menuItemBuilder.Build();
        }

        return new OperationDataResult<NavigationMenuModel>(true,
            localizationService.GetString("NavigationMenuUpdate"));
    }

    public async Task<OperationDataResult<NavigationMenuModel>> GetCurrentNavigationMenu()
    {
        try
        {
            var menuItems = await dbContext.MenuItems
                .Include(x => x.MenuTemplate)
                .ThenInclude(x => x.EformPlugin)
                .ToListAsync();

            var userClaims = await claimsService.GetUserClaimsNames(userService.UserId);

            if (!userService.IsInRole(EformRole.Admin))
            {
                menuItems = FilterMenuForUser(menuItems, userClaims);
            }

            //var user = await _userService.GetCurrentUserAsync();

            var menuTemplates = new List<NavigationMenuTemplateModel>()
            {
                new NavigationMenuTemplateModel
                {
                    Id = 1,
                    Name = "Main application",
                    Items = dbContext.MenuTemplates
                        .Where(x => x.EformPluginId == null && !string.IsNullOrEmpty(x.DefaultLink))
                        .Select(p => new NavigationMenuTemplateItemModel
                        {
                            Id = p.Id,
                            Name = p.Name,
                            E2EId = p.E2EId,
                            Link = p.DefaultLink,
                            Translations = dbContext.MenuTemplateTranslations
                                .Where(x => x.MenuTemplateId == p.Id)
                                .Select(e => new NavigationMenuTranslationModel
                                {
                                    Id = e.Id,
                                    Name = e.Name,
                                    LocaleName = e.LocaleName,
                                    Language = e.Language

                                })
                                .ToList(),
                            RelatedTemplateItemId = p.Id
                        })
                        .ToList()
                }
            };

            var enablePlugins = await dbContext.EformPlugins
                .Where(x => x.Status == (int)PluginStatus.Enabled)
                .ToListAsync();

            if (enablePlugins.Any())
            {
                var loadedPluginIds = Program.EnabledPlugins.Select(p => p.PluginId).ToHashSet();
                menuTemplates.AddRange(enablePlugins
                    .Where(x => loadedPluginIds.Contains(x.PluginId))
                    .Select(x => new NavigationMenuTemplateModel()
                {
                    Id = x.Id,
                    Name = Program.EnabledPlugins.First(p => p.PluginId == x.PluginId).Name,
                    Items = dbContext.MenuTemplates
                        .Where(p => p.EformPluginId == x.Id && !string.IsNullOrEmpty(p.DefaultLink))
                        .Select(p => new NavigationMenuTemplateItemModel
                        {
                            Id = p.Id,
                            Name = p.Name,
                            E2EId = p.E2EId,
                            Link = p.DefaultLink,
                            Translations = dbContext.MenuTemplateTranslations
                                .Where(y => y.MenuTemplateId == p.Id)
                                .Select(e => new NavigationMenuTranslationModel
                                {
                                    Id = e.Id,
                                    Name = e.Name,
                                    LocaleName = e.LocaleName,
                                    Language = e.Language
                                })
                                .ToList(),
                            RelatedTemplateItemId = p.Id
                        })
                        .ToList()
                }));
            }

            var securityGroupsIds = await dbContext.MenuItemSecurityGroups
                .ToListAsync();

            var actualMenu = menuItems
                .Where(x => x.ParentId == null)
                .OrderBy(x => x.Position)
                .Select(x => new NavigationMenuItemModel
                {
                    Id = x.Id,
                    E2EId = x.E2EId,
                    Name = x.Name,
                    Type = x.Type,
                    Link = x.Link,
                    RelatedTemplateItemId = x.MenuTemplateId,
                    ParentId = x.ParentId,
                    Position = x.Position,
                    IsInternalLink = x.IsInternalLink,
                    Icon = x.IconName,
                    Translations = dbContext.MenuItemTranslations
                        .Where(p => p.MenuItemId == x.Id)
                        .Select(p => new NavigationMenuTranslationModel
                        {
                            Id = p.Id,
                            Name = p.Name,
                            LocaleName = p.LocaleName,
                            Language = p.Language
                        })
                        .ToList(),
                    SecurityGroupsIds = securityGroupsIds
                        .Where(p => p.MenuItemId == x.Id).Select(j => j.SecurityGroupId)
                        .ToList(),
                    Children = menuItems.Where(p => p.ParentId == x.Id)
                        .OrderBy(p => p.Position)
                        .Select(p => new NavigationMenuItemModel
                        {
                            Id = p.Id,
                            E2EId = x.E2EId,
                            Name = p.Name,
                            Type = p.Type,
                            Link = p.Link,
                            RelatedTemplateItemId = p.MenuTemplateId,
                            ParentId = p.ParentId,
                            Position = p.Position,
                            Icon = p.IconName,
                            Translations = dbContext.MenuItemTranslations
                                .Where(k => k.MenuItemId == p.Id)
                                .Select(k => new NavigationMenuTranslationModel
                                {
                                    Id = k.Id,
                                    Name = k.Name,
                                    LocaleName = k.LocaleName,
                                    Language = k.Language
                                })
                                .ToList(),
                            SecurityGroupsIds = dbContext.MenuItemSecurityGroups
                                .Where(k => k.MenuItemId == p.Id)
                                .Select(k => k.SecurityGroupId)
                                .ToList(),
                            IsInternalLink = p.IsInternalLink
                        })
                        .ToList()
                })
                .ToList();

            var result = new NavigationMenuModel()
            {
                MenuTemplates = menuTemplates,
                ActualMenu = actualMenu
            };

            return new OperationDataResult<NavigationMenuModel>(true, result);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<NavigationMenuModel>(false,
                localizationService.GetString("ErrorWhileObtainingUserMenu"));
        }
    }

    public async Task<OperationDataResult<MenuModel>> GetCurrentUserMenu()
    {
        try
        {

            // Get all user claims and filter menu for user
            var userClaims = await claimsService.GetUserClaimsNames(userService.UserId);
            var menuItemsForFilter = await dbContext.MenuItems
                .Include(x => x.MenuTemplate)
                .ThenInclude(x => x.EformPlugin)
                .ToListAsync();

            var locale = await userService.GetCurrentUserLocale();

            var currentLocale = string.IsNullOrEmpty(locale)
                ? LocaleNames.English
                : locale;


            if (!userService.IsInRole(EformRole.Admin))
            {
                menuItemsForFilter = FilterMenuForUser(menuItemsForFilter, userClaims);
            }

            // Plugin-only accounts (a role, but neither admin nor user, e.g. the kanban plugin's "kanban" role) see only plugin pages.
            var pluginOnly = IsPluginOnly(userService);
            if (pluginOnly)
            {
                menuItemsForFilter = KeepPluginItemsOnly(menuItemsForFilter);
            }

            var menuItems = menuItemsForFilter
                .Where(x => x.ParentId == null)
                .OrderBy(x => x.Position)
                .Select(x => new MenuItemModel
                {
                    Name = dbContext.MenuItemTranslations.First(d => d.MenuItemId == x.Id && d.LocaleName == currentLocale).Name,
                    LocaleName = currentLocale,
                    E2EId = x.E2EId,
                    Link = x.Link,
                    Icon = x.IconName,
                    Guards = dbContext.MenuTemplatePermissions
                        .Include(y => y.Permission)
                        .Where(d => d.MenuTemplateId == x.MenuTemplateId)
                        .Select(y => y.Permission.ClaimName)
                        .ToList(),
                    // Guards = x.Type == MenuItemTypeEnum.Link
                    //     ? _dbContext.MenuTemplatePermissions
                    //             .Include(y => y.Permission)
                    //             .Where(d => d.MenuTemplateId == x.MenuTemplateId)
                    //             .Select(y => y.Permission.ClaimName)
                    //             .ToList()
                    //     : new List<string>(),
                    Position = x.Position,
                    IsInternalLink = x.IsInternalLink,
                    MenuItems = dbContext.MenuItems
                        .Include(p => p.MenuTemplate)
                        .Where(p => p.ParentId == x.Id)
                        // Children are re-read here, so a kept dropdown must drop its main-app links for plugin-only users too.
                        .Where(p => !pluginOnly || p.MenuTemplate.EformPluginId != null)
                        .OrderBy(p => p.Position)
                        .Select(p => new MenuItemModel
                        {
                            Name = dbContext.MenuItemTranslations.First(d => d.MenuItemId == p.Id && d.LocaleName == currentLocale).Name,
                            //LocaleName = _dbContext.MenuItemTranslations.First(d => d.MenuItemId == p.Id && d.LocaleName == currentLocale).LocaleName,
                            LocaleName = currentLocale,
                            E2EId = p.E2EId,
                            Link = p.Link,
                            Icon = p.IconName,
                            Guards = dbContext.MenuTemplatePermissions
                                .Include(y => y.Permission)
                                .Where(d => d.MenuTemplateId == p.MenuTemplateId)
                                .Select(y => y.Permission.ClaimName)
                                .ToList(),
                            // Guards = p.Type == MenuItemTypeEnum.Link
                            // ? _dbContext.MenuTemplatePermissions
                            //         .Include(y => y.Permission)
                            //         .Where(d => d.MenuTemplateId == p.MenuTemplateId)
                            //         .Select(y => y.Permission.ClaimName)
                            //         .ToList()
                            // : new List<string>(),
                            Position = p.Position,
                            IsInternalLink = p.IsInternalLink
                        })
                        .ToList()
                })
                .ToList();

            foreach (var item in menuItems.Where(x => x.Guards.Count == 0 && x.MenuItems.Count > 0))
            {
                item.Guards = DropdownGuards(item.MenuItems);
            }

            ApplyBadgeUrls(menuItems, PluginNavigationMenus());

            var orderedRightMenu = RightMenuStorage.GetRightMenu().Select(x => new MenuItemModel
            {
                Name = x.Translations.FirstOrDefault(y => y.LocaleName == currentLocale)?.Name ?? x.Name,
                LocaleName = currentLocale,
                E2EId = x.E2EId,
                Link = x.Link,
                //Guards = x.MenuTemplate.Permissions.Select(y => y.ClaimName).ToList(),
                Guards = x.Type == MenuItemTypeEnum.Link
                    ? x.MenuTemplate.Permissions.Select(y => y.ClaimName).ToList()
                    : new List<string>(),
                Position = x.Position,
                MenuItems = x.ChildItems.Select(d => new MenuItemModel
                    {
                        Name = d.Translations.Any(y => y.LocaleName == currentLocale)
                            ? d.Translations.First(y => y.LocaleName == currentLocale).Name
                            : d.Translations.First(y => y.LocaleName == "en-US").Name,
                        LocaleName = currentLocale,
                        E2EId = d.E2EId,
                        Link = d.Link,
                        Guards = d.MenuTemplate.Permissions.Select(y => y.ClaimName).ToList(),
                        // Guards = d.Type == MenuItemTypeEnum.Link
                        //     ? d.MenuTemplate.Permissions.Select(y => y.ClaimName).ToList()
                        //     : new List<string>(),
                        Position = d.Position,
                        IsInternalLink = true
                    })
                    .ToList(),
                IsInternalLink = true
            }).ToList();

            // Add user first and last name
            var rightMenuItem = orderedRightMenu.First(x => x.Name == "user");
            rightMenuItem.Name = await userService.GetCurrentUserFullName();

            // A delegated principal has no password and takes its preferences from the
            // portal, so these two entries cannot work for it. Keyed on E2EId (stable),
            // not Name (localised). The parent node stays: it is looked up above and
            // the footer iterates its children. UpdateUserSettings and ChangePassword
            // refuse server-side too; this only removes the doors.
            var currentUser = await userService.GetCurrentUserAsync();
            if (currentUser != null && await userManager.IsDelegatedPrincipalAsync(currentUser))
            {
                rightMenuItem.MenuItems.RemoveAll(x => x.E2EId == "settings" || x.E2EId == "change-password");
            }

            // Create result
            var result = new MenuModel
            {
                LeftMenu = menuItems,
                RightMenu = orderedRightMenu
            };

            // Add menu from plugins
            foreach (var pluginMenu in Program.EnabledPlugins.Select(plugin => plugin.HeaderMenu(serviceProvider)))
            {
                //result.LeftMenu.AddRange(pluginMenu.LeftMenu);
                result.RightMenu.AddRange(ConvertToLocalMenuItemModel(pluginMenu.RightMenu));
            }

            return new OperationDataResult<MenuModel>(true, result);
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return new OperationDataResult<MenuModel>(false,
                localizationService.GetString("ErrorWhileObtainingUserMenu"));
        }
    }

    private List<MenuItemModel> ConvertToLocalMenuItemModel(List<Microting.eFormApi.BasePn.Infrastructure.Models.Application.MenuItemModel> externalModels)
    {
        return externalModels.Select(x => new MenuItemModel
        {
            Name = x.Name,
            LocaleName = x.LocaleName,
            E2EId = x.E2EId,
            Link = x.Link,
            Position = x.Position,
            IsInternalLink = x.IsInternalLink,
            Guards = x.Guards,
            MenuItems = ConvertToLocalMenuItemModel(x.MenuItems)
        }).ToList();
    }

    public async Task<OperationResult> ResetCurrentUserMenu()
    {
        // Step 1. Firstly remove all menu items from database
        var actualMenu = await dbContext.MenuItems.ToListAsync();

        dbContext.MenuItems.RemoveRange(actualMenu);
        await dbContext.SaveChangesAsync();

        var defaultMenu = DefaultMenuStorage.GetDefaultMenu();

        dbContext.MenuItems.AddRange(defaultMenu);
        await dbContext.SaveChangesAsync();

        foreach (var plugin in Program.EnabledPlugins)
        {
            var pluginMenu = plugin.GetNavigationMenu(serviceProvider).OrderBy(x => x.Position).ToList();

            var currentPosition = (dbContext.MenuItems.Where(x => x.ParentId == null).Max(x => (int?)x.Position) ?? 0) + 1;
            foreach (var pluginMenuItem in pluginMenu)
            {
                AddToDatabase(pluginMenuItem, null, currentPosition);
                currentPosition++;
            }
        }

        return new OperationResult(true);
    }

    private void AddToDatabase(PluginMenuItemModel pluginMenuItem, int? parentId, int currentPosition)
    {
        if (pluginMenuItem.Type == MenuItemTypeEnum.Link)
        {
            var newMenuItem = new MenuItem()
            {
                E2EId = pluginMenuItem.E2EId,
                Name = pluginMenuItem.Name,
                Link = pluginMenuItem.Link,
                Type = pluginMenuItem.Type,
                Position = currentPosition,
                MenuTemplateId = dbContext.MenuTemplates.First(x => x.E2EId == pluginMenuItem.E2EId).Id,
                ParentId = parentId
            };

            dbContext.MenuItems.Add(newMenuItem);
            dbContext.SaveChanges();

            foreach (var translation in pluginMenuItem.Translations.Select(menuItemTranslation =>
                         new MenuItemTranslation
                         {
                             Language = menuItemTranslation.Language,
                             LocaleName = menuItemTranslation.LocaleName,
                             Name = menuItemTranslation.Name,
                             MenuItemId = newMenuItem.Id
                         }))
            {
                dbContext.MenuItemTranslations.Add(translation);
                dbContext.SaveChanges();
            }
        }
        else
        {
            var newMenuItem = new MenuItem()
            {
                E2EId = pluginMenuItem.E2EId,
                Name = pluginMenuItem.Type == MenuItemTypeEnum.Dropdown ? "Dropdown" : pluginMenuItem.Name,
                Link = pluginMenuItem.Link,
                Type = pluginMenuItem.Type,
                Position = currentPosition,
                MenuTemplateId = null,
                ParentId = parentId
            };

            dbContext.MenuItems.Add(newMenuItem);
            dbContext.SaveChanges();

            foreach (var translation in pluginMenuItem.Translations.Select(menuItemTranslation =>
                         new MenuItemTranslation
                         {
                             Language = menuItemTranslation.Language,
                             LocaleName = menuItemTranslation.LocaleName,
                             Name = menuItemTranslation.Name,
                             MenuItemId = newMenuItem.Id
                         }))
            {
                dbContext.MenuItemTranslations.Add(translation);
                dbContext.SaveChanges();
            }

            if (pluginMenuItem.ChildItems.Any())
            {
                var childPosition = 0;
                foreach (var childMenuItem in pluginMenuItem.ChildItems)
                {
                    AddToDatabase(childMenuItem, newMenuItem.Id, childPosition);
                    childPosition++;
                }
            }
        }

    }

    /// <summary>The enabled plugins' own menu declarations; a plugin that fails to give one is skipped.</summary>
    private IEnumerable<PluginMenuItemModel> PluginNavigationMenus()
    {
        foreach (var plugin in Program.EnabledPlugins)
        {
            List<PluginMenuItemModel> pluginMenu;
            try
            {
                pluginMenu = plugin.GetNavigationMenu(serviceProvider);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Could not read the navigation menu of plugin {PluginId}", plugin.PluginId);
                continue;
            }

            foreach (var item in pluginMenu ?? [])
            {
                yield return item;
            }
        }
    }

    /// <summary>Sets BadgeUrl on menu items and their children whose E2EId matches a plugin menu item that declares one.</summary>
    public static void ApplyBadgeUrls(IEnumerable<MenuItemModel> items, IEnumerable<PluginMenuItemModel> pluginMenu)
    {
        var badgeUrls = new Dictionary<string, string>();
        void Collect(IEnumerable<PluginMenuItemModel> nodes)
        {
            foreach (var node in nodes)
            {
                if (node.E2EId != null && !string.IsNullOrWhiteSpace(node.BadgeUrl))
                {
                    badgeUrls.TryAdd(node.E2EId, node.BadgeUrl);
                }
                Collect(node.ChildItems ?? []);
            }
        }
        Collect(pluginMenu);

        foreach (var item in items.SelectMany(x => x.MenuItems.Prepend(x)))
        {
            if (item.E2EId != null && badgeUrls.TryGetValue(item.E2EId, out var badgeUrl))
            {
                item.BadgeUrl = badgeUrl;
            }
        }
    }

    /// <summary>
    /// A dropdown is visible when any child is, so its guards are the distinct union of its children's guards.
    /// One unguarded child keeps it always visible, so the result is empty then (empty means no guard).
    /// </summary>
    public static List<string> DropdownGuards(IEnumerable<MenuItemModel> children)
    {
        var childGuards = children.Select(c => c.Guards ?? []).ToList();
        return childGuards.Any(g => g.Count == 0) ? [] : childGuards.SelectMany(g => g).Distinct().ToList();
    }

    /// <summary>A plugin-only account has at least one role and neither the admin nor the user role.
    /// A user without any role keeps the full (claim-filtered) menu, exactly as before.</summary>
    public static bool IsPluginOnly(IUserService user) =>
        !string.IsNullOrEmpty(user.Role) && !user.IsInRole(EformRole.Admin) && !user.IsInRole(EformRole.User);

    /// <summary>Plugin menu items, plus the top-level dropdowns that hold one; everything of the main application is dropped.</summary>
    public static List<MenuItem> KeepPluginItemsOnly(List<MenuItem> items)
    {
        var pluginIds = items.Where(x => x.MenuTemplate?.EformPluginId != null).Select(x => x.Id).ToHashSet();
        return items.Where(x => pluginIds.Contains(x.Id)
                                || (x.ParentId == null && items.Any(c => c.ParentId == x.Id && pluginIds.Contains(c.Id))))
            .ToList();
    }

    private List<MenuItem> FilterMenuForUser(IEnumerable<MenuItem> items, ICollection<string> claims)
    {
        var newList = new List<MenuItem>();

        var currentUser = userService.GetCurrentUserAsync().GetAwaiter().GetResult();

        foreach (var menuItem in items)
        {
            // if (menuItem.Type == MenuItemTypeEnum.Dropdown || menuItem.Type == MenuItemTypeEnum.CustomLink)
            // {
            //     var menuItemSecurityGroups = _dbContext.MenuItemSecurityGroups
            //         .Where(x => x.MenuItemId == menuItem.Id)
            //         .Select(x => x.SecurityGroupId)
            //         .ToList();
            //
            //     if (menuItemSecurityGroups.Any())
            //     {
            //         foreach (var securityGroupId in menuItemSecurityGroups)
            //         {
            //             if (_dbContext.SecurityGroupUsers.Any(x => x.SecurityGroupId == securityGroupId && x.EformUserId == currentUser.Id))
            //             {
            //                 newList.Add(menuItem);
            //                 break;
            //             }
            //         }
            //     }
            // }
            // else
            // {
            var menuItemEnglishName = menuItem.Translations
                .FirstOrDefault(x => x.LocaleName == LocaleNames.English && x.MenuItemId == menuItem.Id)?.Name;

            switch (menuItemEnglishName)
            {
                case "Device Users":
                    if (claims.Contains(AuthConsts.EformClaims.DeviceUsersClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Sites":
                    if (claims.Contains(AuthConsts.EformClaims.SitesClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Workers":
                    if (claims.Contains(AuthConsts.EformClaims.WorkersClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Units":
                    if (claims.Contains(AuthConsts.EformClaims.UnitsClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Searchable list":
                    if (claims.Contains(AuthConsts.EformClaims.EntitySearchClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Selectable list":
                    if (claims.Contains(AuthConsts.EformClaims.EntitySelectClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "User Management":
                    if (claims.Contains(AuthConsts.EformClaims.UserManagementClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Plugins":
                    if (userService.IsAdmin())
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Folders":
                    if (claims.Contains(AuthConsts.EformClaims.SitesClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Email recipients":
                    if (claims.Contains(AuthConsts.EformClaims.EmailRecipientsClaims.Read))
                    {
                        newList.Add(menuItem);
                    }

                    break;
                case "Security":
                    break;
                case "Application settings":
                    break;
                default:
                    var menuItemSecurityGroups = dbContext.MenuItemSecurityGroups
                        .Where(x => x.MenuItemId == menuItem.Id)
                        .Select(x => x.SecurityGroupId)
                        .ToList();

                    if (menuItemSecurityGroups.Any())
                    {
                        foreach (var securityGroupId in menuItemSecurityGroups)
                        {
                            if (dbContext.SecurityGroupUsers.Any(x =>
                                    x.SecurityGroupId == securityGroupId && x.EformUserId == currentUser.Id))
                            {
                                newList.Add(menuItem);
                                break;
                            }
                        }
                    }
                    else
                    {
                        newList.Add(menuItem);
                    }

                    //newList.Add(menuItem);
                    break;
            }
            //}
        }

        return newList;
    }
}