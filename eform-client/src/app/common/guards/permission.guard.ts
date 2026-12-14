import {inject, Injectable} from '@angular/core';
import {
  ActivatedRouteSnapshot, CanActivateFn, Router,
  RouterStateSnapshot, UrlTree,
} from '@angular/router';
import {Observable, take} from 'rxjs';
import {map} from 'rxjs/operators';
import {
  selectCurrentUserClaims
} from 'src/app/state';
import {Store} from '@ngrx/store';
import {refusalResult} from './refused-result';

@Injectable()
export class PermissionGuard {
  private store = inject(Store);
  private router = inject(Router);

  private selectCurrentUserClaims$ = this.store.select(selectCurrentUserClaims);

  constructor() {
    console.debug('PermissionGuard - constructor');
  }

  canActivate(
    route: ActivatedRouteSnapshot,
    state: RouterStateSnapshot): Observable<boolean | UrlTree> {
    console.debug('PermissionGuard - canActivate');
    let requiredPermission = route.data['requiredPermission'];
    requiredPermission = requiredPermission.replace(/_([a-z])/g, function (g: string[]) {
      return g[1].toUpperCase();
    });
    return this.selectCurrentUserClaims$.pipe(
      take(1),
      map((currentUserClaims) => {
        const claim: unknown = currentUserClaims[requiredPermission];
        if (claim === 'True') {
          return true;
        }
        const refusal = refusalResult(this.router, route);
        // A claim without a value has always let the user in: the router only stops on false or a redirect, and this
        // guard used to return the missing value itself. Kept that way unless the route has a redirectTo.
        const hasNoValue = !claim && claim !== false;
        return hasNoValue && refusal === false ? true : refusal;
      })
    );
  }
}


export const IsPermissionGuard: CanActivateFn = (route: ActivatedRouteSnapshot, state: RouterStateSnapshot): Observable<boolean | UrlTree> => {
  console.debug('PermissionGuard - IsPermissionGuard');
  return inject(PermissionGuard).canActivate(route, state);
};
