import {HttpClient, HttpContext} from '@angular/common/http';
import {Injectable, inject} from '@angular/core';
import {NavigationEnd, Router} from '@angular/router';
import {Observable, forkJoin, merge, of, timer} from 'rxjs';
import {catchError, defaultIfEmpty, filter, map, switchMap, throttleTime} from 'rxjs/operators';
import {SKIP_LOADER} from 'src/app/common/interceptors';
import {OperationDataResult} from 'src/app/common/models';

/** How often the badge counts are fetched again while the menu is shown. */
export const BADGE_REFRESH_MS = 5 * 60 * 1000;
/** Navigating refreshes the counts, but not more often than this. */
export const BADGE_NAVIGATION_THROTTLE_MS = 30 * 1000;

export interface BadgeMenuNode {
  badgeUrl?: string;
  guards?: string[];
  menuItems?: BadgeMenuNode[];
}

/**
 * The same-origin API path a menu item's badgeUrl names (a leading slash is optional), or null when it has none.
 * An absolute or protocol-relative URL is refused, so the bearer token is never sent to another host.
 */
export function badgePath(badgeUrl?: string): string | null {
  const url = badgeUrl?.trim();
  if (!url || url.includes('\\') || /^[a-z][a-z\d+.-]*:/i.test(url) || url.startsWith('//')) {
    return null;
  }
  return '/' + url.replace(/^\/+/, '');
}

/** Badge paths of the items the user can see; the children of a hidden dropdown are hidden too. */
export function visibleBadgePaths(menu: BadgeMenuNode[], canSee: (guards: string[]) => boolean): string[] {
  const paths = new Set<string>();
  const walk = (nodes: BadgeMenuNode[]) => {
    for (const node of nodes ?? []) {
      if (!canSee(node.guards ?? [])) {
        continue;
      }
      const path = badgePath(node.badgeUrl);
      if (path) {
        paths.add(path);
      }
      walk(node.menuItems);
    }
  };
  walk(menu);
  return [...paths].sort();
}

@Injectable({providedIn: 'root'})
export class MenuBadgeService {
  private http = inject(HttpClient);
  private router = inject(Router);

  /**
   * Counts by badge path for the given paths: fetched at once, every BADGE_REFRESH_MS and after navigation.
   * No request is made while there are no paths. A count of 0 and a failed call both leave the path out.
   */
  counts(paths$: Observable<string[]>): Observable<Record<string, number>> {
    return paths$.pipe(switchMap(paths => paths.length === 0 ? of({}) : this.poll(paths)));
  }

  private poll(paths: string[]): Observable<Record<string, number>> {
    return merge(
      timer(0, BADGE_REFRESH_MS),
      this.router.events.pipe(filter(event => event instanceof NavigationEnd)),
    ).pipe(
      // Trailing too, so a navigation just before a timer tick does not swallow that tick.
      throttleTime(BADGE_NAVIGATION_THROTTLE_MS, undefined, {leading: true, trailing: true}),
      switchMap(() => forkJoin(paths.map(path => this.fetchCount(path)))),
      map(counts => {
        const shown: Record<string, number> = {};
        paths.forEach((path, i) => {
          if (counts[i] > 0) {
            shown[path] = counts[i];
          }
        });
        return shown;
      }),
    );
  }

  private fetchCount(path: string): Observable<number> {
    return this.http.get<OperationDataResult<{count: number}>>(path, {context: new HttpContext().set(SKIP_LOADER, true)})
      .pipe(
        map(result => result?.success && typeof result.model?.count === 'number' ? result.model.count : 0),
        // The error interceptor ends some failed reads without a value, so an empty answer counts as none too.
        defaultIfEmpty(0),
        catchError(() => of(0)),
      );
  }
}
