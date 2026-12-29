import { Component, EventEmitter, OnDestroy, OnInit, Output, inject } from '@angular/core';
import {AutoUnsubscribe} from 'ngx-auto-unsubscribe';
import {Observable, Subscription, combineLatest, of} from 'rxjs';
import { MatTreeNestedDataSource, MatTree, MatTreeNodeDef, MatTreeNode, MatTreeNodePadding, MatNestedTreeNode, MatTreeNodeToggle, MatTreeNodeOutlet } from '@angular/material/tree';
import {NestedTreeControl} from '@angular/cdk/tree';
import { ActivatedRouteSnapshot, IsActiveMatchOptions, NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import {distinctUntilChanged, filter, map, startWith} from 'rxjs/operators';
import {toSignal} from '@angular/core/rxjs-interop';
import {Store} from '@ngrx/store';
import {selectAuthIsAuth, selectCurrentUserClaims, leftAppMenus, loadAppMenu} from 'src/app/state';
import {linkPath, snakeToCamel} from 'src/app/common/helpers';
import {UserClaimsModel} from 'src/app/common/models';
import { NgIf, AsyncPipe } from '@angular/common';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatAccordion, MatExpansionPanel, MatExpansionPanelHeader } from '@angular/material/expansion';
import {MatBadge} from '@angular/material/badge';
import {MenuBadgeService, badgePath, visibleBadgePaths} from './menu-badge.service';

interface MenuNode {
  name: string;
  menuItems?: MenuNode[];
  link: string;
  e2EId: string;
  position: number;
  isInternalLink: boolean;
  guards: Array<string>;
  icon?: string;
  badgeUrl?: string;
}

// The home path is a prefix of every path, so the home link must match the whole path.
const HOME_MATCH: IsActiveMatchOptions = {paths: 'exact', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored'};
const PREFIX_MATCH = {exact: false};

/** The deepest route's `data.menuLink`, or null when the page sets none. */
function deepestMenuLink(route: ActivatedRouteSnapshot): string | null {
  while (route.firstChild) {
    route = route.firstChild;
  }
  return route.data['menuLink'] || null;
}

@AutoUnsubscribe()
@Component({
    selector: 'app-navigation',
    templateUrl: './navigation.component.html',
    styleUrls: ['./navigation.component.scss'],
    imports: [NgIf, MatTree, MatTreeNodeDef, MatTreeNode, MatTreeNodePadding, MatButton, RouterLink, RouterLinkActive, MatIcon, MatNestedTreeNode, MatAccordion, MatExpansionPanel, MatExpansionPanelHeader, MatTreeNodeToggle, MatTreeNodeOutlet, AsyncPipe, MatBadge]
})
export class NavigationComponent implements OnInit, OnDestroy {
  router = inject(Router);
  private authStore = inject(Store);

  @Output() clickOnLink: EventEmitter<void> = new EventEmitter<void>();

  treeControl = new NestedTreeControl<MenuNode>(node => node.menuItems);

  hasChild = (_: number, node: MenuNode) => !!node.menuItems && node.menuItems.length > 0;

  menu = new MatTreeNestedDataSource<MenuNode>();

  getAppMenuSub$: Subscription;
  public allAppMenus$ = this.authStore.select(leftAppMenus);
  private selectAuthIsAuth$ = this.authStore.select(selectAuthIsAuth);
  private selectCurrentUserClaims$ = this.authStore.select(selectCurrentUserClaims);
  private menuBadgeService = inject(MenuBadgeService);

  /** Badge counts by path for the items the user can see; a path is absent when it shows no badge. */
  badgeCounts = toSignal(this.menuBadgeService.counts(
    combineLatest([this.allAppMenus$, this.selectCurrentUserClaims$]).pipe(
      map(([menu, claims]) => visibleBadgePaths(menu, guards => NavigationComponent.passesGuards(claims, guards))),
      distinctUntilChanged((a, b) => a.join() === b.join()),
    ),
  ), {initialValue: {} as Record<string, number>});

  /**
   * The menu link the current page asks to be marked by, from its route's `data.menuLink`: for a page whose address is
   * under no menu item, such as a detail page beside its list. Null on every page that does not set it.
   */
  private routeMenuLink = toSignal(this.router.events.pipe(
    filter(event => event instanceof NavigationEnd),
    startWith(null),
    map(() => deepestMenuLink(this.router.routerState.snapshot.root)),
  ), {initialValue: null});

  ngOnDestroy() {
  }

  ngOnInit() {
    this.selectAuthIsAuth$.pipe(filter(isAuth => isAuth === true)).subscribe(() => {
      this.authStore.dispatch(loadAppMenu());
      this.getAppMenuSub$ = this.allAppMenus$.subscribe(x => {
        if (x.length > 0) {
          this.menu.data = [...x];
          this.restoreOpenedMenu();
        }
      });
    });
  }

  /** An item is visible when it has no guard or the user holds one of its claims. */
  private static passesGuards(claims: UserClaimsModel, guards: string[]): boolean {
    return guards.length === 0 || guards.some(guard => !!claims?.[snakeToCamel(guard)]);
  }

  checkGuards(guards: string[]): Observable<boolean> {
    if (guards.length === 0) {
      return of(true);
    }
    return this.selectCurrentUserClaims$.pipe(map(x => NavigationComponent.passesGuards(x, guards)));
  }

  /** The node's badge count, or null when it shows none. */
  badgeCount(node: MenuNode): number | null {
    const path = badgePath(node.badgeUrl);
    if (!path) {
      return null;
    }
    return this.badgeCounts()[path] ?? null;
  }

  activeMatch(node: MenuNode): IsActiveMatchOptions | {exact: boolean} {
    return linkPath(node.link) ? PREFIX_MATCH : HOME_MATCH;
  }

  /** Whether the current page's route marks this node (see routeMenuLink). */
  markedByRoute(node: MenuNode): boolean {
    const marked = this.routeMenuLink();
    return !!marked && linkPath(node.link) === linkPath(marked);
  }

  onClickOnNode() {
    this.clickOnLink.emit();
  }

  private restoreOpenedMenu() {
    const marked = this.routeMenuLink();
    let nodes = this.getNodesByUrl(this.router.url);
    if (nodes.length === 0 && marked) {
      nodes = this.getNodesByUrl('/' + linkPath(marked));
    }
    if(nodes.length > 0) {
      nodes.forEach(node => this.expandNode(node));
    }
  }

  private getNodesByUrl(href: string): MenuNode[] {
    if (this.menu.data && this.menu.data.length > 0) {
      // if link no have required first symbol - it's add this symbol
      if (href.charAt(0) !== '/') {
        href = '/' + href;
      }
      return this.searchNodes(href, this.menu.data);
    }
  }

  private searchNodes(href: string, menuItems: MenuNode[]): MenuNode[] {
    for (const menuItem of menuItems) {
      let menuItemLink = menuItem.link || '';
      if (menuItemLink !== '') {
        // if link no have required first symbol - it's add this symbol
        if (menuItemLink.charAt(0) !== '/') {
            menuItemLink = `/${menuItemLink}`;
        }
        // if link eq searched link - return node
        if (menuItemLink === href) {
          return [menuItem];
        }
      }
      if (menuItem.menuItems.length > 0) {
        const nodes = this.searchNodes(href, menuItem.menuItems);
        if (nodes.length > 0) {
          //this.expandNode(menuItem); // expand father node(nested node - it's searched node). works only if menu no deep
          return [...nodes, menuItem]; // add father node for deep menu
        }
      }
    }
    return []; // current link is not found. Maybe user in right menu or etc.
  }

  private expandNode(node: MenuNode) {
    this.treeControl.expand(node);
  }
}
