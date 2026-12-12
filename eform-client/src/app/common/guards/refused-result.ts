import {ActivatedRouteSnapshot, Router, UrlTree} from '@angular/router';

/**
 * What a guard returns for a refused user: the UrlTree of the route's optional `data.redirectTo`, so the user is sent
 * there, or `false` (the navigation is only cancelled) when the route sets none.
 */
export function refusalResult(router: Router, route: ActivatedRouteSnapshot): false | UrlTree {
  const redirectTo = route.data['redirectTo'];
  return typeof redirectTo === 'string' ? router.parseUrl(redirectTo) : false;
}
