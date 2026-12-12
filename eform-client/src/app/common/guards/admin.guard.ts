import {inject, Injectable} from '@angular/core';
import {ActivatedRouteSnapshot, CanActivateFn, Router, RouterStateSnapshot, UrlTree} from '@angular/router';
import {Observable, of, take} from 'rxjs';
import {map, switchMap, tap} from 'rxjs/operators';
import {Store} from '@ngrx/store';
import {selectAuthIsAdmin, selectAuthIsAuth} from 'src/app/state';
import {AuthStateService} from 'src/app/common/store';
import {refusalResult} from './refused-result';

@Injectable()
export class AdminGuard {
  private router = inject(Router);
  private store = inject(Store);
  private authStateService = inject(AuthStateService);

  constructor() {
    console.debug('AdminGuard - constructor');
  }

  canActivate(
    route: ActivatedRouteSnapshot,
    state: RouterStateSnapshot
  ): Observable<boolean | UrlTree> {
    console.debug('AdminGuard - canActivate');
    return this.store.select(selectAuthIsAuth).pipe(
      take(1), // Ensure the subscription is automatically unsubscribed after the first emission
      tap((isAuth) => {
        if (!isAuth) {
          console.debug(`Let's kick the user out admin.guard`);
          this.authStateService.logout();
        }
      }),
      // A signed-out user is being logged out above: refuse without a second navigation.
      switchMap((isAuth) => isAuth
        ? this.store.select(selectAuthIsAdmin).pipe(
          take(1), // Ensure the subscription is automatically unsubscribed after the first emission
          map((isAdmin) => isAdmin || refusalResult(this.router, route)))
        : of(false))
    );
  }
}

export const IsAdminGuard: CanActivateFn = (route: ActivatedRouteSnapshot, state: RouterStateSnapshot): Observable<boolean | UrlTree> => {
  return inject(AdminGuard).canActivate(route, state);
}
