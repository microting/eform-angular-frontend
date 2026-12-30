// Copyright (c) 2007 - 2026 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Security;
using eFormAPI.Web.Integration.Tests.Identity;
using eFormAPI.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microting.eFormApi.BasePn;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application.NavigationMenu;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services
{
    /// <summary>
    /// ResetCurrentUserMenu appends each enabled plugin's items after the highest top-level position.
    /// That maximum is read as nullable with a 0 fallback (issue #8248), the same as the plugin menu loaders.
    /// The default menu is always restored first, so an empty menu cannot be produced through this method;
    /// this pins the position base the nullable maximum must keep producing.
    /// </summary>
    [TestFixture]
    public class MenuServiceResetMenuTests : DbTestFixture
    {
        private IdentityTestHost _identityHost;
        private MenuService _menuService;
        private List<IEformPlugin> _originalPlugins;

        public override void DoSetup()
        {
            _identityHost = new IdentityTestHost(DbContext);
            _menuService = new MenuService(
                Substitute.For<ILogger<MenuService>>(),
                DbContext,
                Substitute.For<IClaimsService>(),
                Substitute.For<IUserService>(),
                Substitute.For<IServiceProvider>(),
                Substitute.For<ILocalizationService>(),
                _identityHost.UserManager);
            _originalPlugins = Program.EnabledPlugins;
        }

        // Runs before the base TearDown, which disposes DbContext.
        [TearDown]
        public async Task RestoreState()
        {
            Program.EnabledPlugins = _originalPlugins;
            if (_identityHost != null)
            {
                await _identityHost.DisposeAsync();
            }
        }

        [Test]
        public void ResetCurrentUserMenu_PluginItem_IsPlacedAfterTheHighestTopLevelPosition()
        {
            var e2eId = $"test-dropdown-{Guid.NewGuid():N}";
            var plugin = Substitute.For<IEformPlugin>();
            plugin.GetNavigationMenu(Arg.Any<IServiceProvider>()).Returns(new List<PluginMenuItemModel>
            {
                new()
                {
                    E2EId = e2eId,
                    Name = "Dropdown",
                    // Dropdown, so AddToDatabase needs no MenuTemplate row.
                    Type = MenuItemTypeEnum.Dropdown
                }
            });
            Program.EnabledPlugins = [plugin];

            // ResetCurrentUserMenu wipes and re-seeds MenuItems; roll it back for the other fixtures.
            DbContext.Database.CreateExecutionStrategy().Execute(() =>
            {
                using var transaction = DbContext.Database.BeginTransaction();
                try
                {
                    // The re-seeded default menu references security groups that this test DB may lack, and
                    // with checks off the delete does not cascade, so clear the child rows by hand.
                    DbContext.Database.ExecuteSqlRaw(
                        "SET FOREIGN_KEY_CHECKS = 0; DELETE FROM `MenuItemTranslations`; DELETE FROM `MenuItemSecurityGroups`;");
                    var result = _menuService.ResetCurrentUserMenu().GetAwaiter().GetResult();
                    Assert.That(result.Success, Is.True);

                    var topLevel = DbContext.MenuItems.AsNoTracking().Where(x => x.ParentId == null).ToList();
                    var added = topLevel.Single(x => x.E2EId == e2eId);
                    var highestOther = topLevel.Where(x => x.E2EId != e2eId).Max(x => x.Position);
                    Assert.That(added.Position, Is.EqualTo(highestOther + 1));
                }
                finally
                {
                    DbContext.Database.ExecuteSqlRaw("SET FOREIGN_KEY_CHECKS = 1;");
                    transaction.Rollback();
                }
            });
        }
    }
}
