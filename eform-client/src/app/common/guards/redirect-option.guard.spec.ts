import { describe, it, expect, vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { Store } from '@ngrx/store';
import { firstValueFrom, Observable, of } from 'rxjs';
import { selectAuthIsAdmin, selectAuthIsAuth, selectCurrentUserClaims } from 'src/app/state';
import { AuthStateService } from 'src/app/common/store';
import { PermissionGuard } from './permission.guard';
import { AdminGuard } from './admin.guard';

type StoreValues = { claims?: Record<string, unknown>; isAuth?: boolean; isAdmin?: boolean };
type Guard = { canActivate(route: ActivatedRouteSnapshot, state: RouterStateSnapshot): Observable<boolean | UrlTree> };

/** Configures the two guards on a store answering the selectors they read; returns the logout spy. */
function setup(values: StoreValues) {
  const logout = vi.fn();
  const store = {
    select: (selector: unknown) => {
      if (selector === selectCurrentUserClaims) return of(values.claims ?? {});
      if (selector === selectAuthIsAuth) return of(values.isAuth ?? true);
      if (selector === selectAuthIsAdmin) return of(values.isAdmin ?? false);
      throw new Error('unexpected selector');
    },
  };
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      PermissionGuard,
      AdminGuard,
      { provide: Store, useValue: store },
      { provide: AuthStateService, useValue: { logout } },
    ],
  });
  return logout;
}

/** Runs `guard` on a route with `data`; a UrlTree comes back serialized. */
async function run(guard: Guard, data: Record<string, unknown>): Promise<boolean | string> {
  const value = await firstValueFrom(guard.canActivate({ data } as unknown as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
  return value instanceof UrlTree ? TestBed.inject(Router).serializeUrl(value) : value;
}

describe('PermissionGuard', () => {
  it('lets a user with the claim through', async () => {
    setup({ claims: { myPluginAccess: 'True' } });
    expect(await run(TestBed.inject(PermissionGuard), { requiredPermission: 'my_plugin_access', redirectTo: '/' })).toBe(true);
  });

  it('cancels the navigation when the claim is refused and no redirectTo is set', async () => {
    setup({ claims: { myPluginAccess: 'False' } });
    expect(await run(TestBed.inject(PermissionGuard), { requiredPermission: 'my_plugin_access' })).toBe(false);
  });

  // Through the real router: what it does with the guard's answer is what matters here.
  it.each([
    ['opens the page when the claim is missing and no redirectTo is set', {}, undefined, '/page'],
    ['opens the page when the claim is granted', { myPluginAccess: 'True' }, undefined, '/page'],
    ['opens the page when the claim is null', { myPluginAccess: null }, undefined, '/page'],
    ['opens the page when the claim is empty', { myPluginAccess: '' }, undefined, '/page'],
    ['stays away from the page when the claim is refused', { myPluginAccess: 'False' }, undefined, '/'],
    ['stays away from the page when the claim is false', { myPluginAccess: false }, undefined, '/'],
    ['goes to redirectTo when the claim is missing', {}, '/elsewhere', '/elsewhere'],
    ['goes to redirectTo when the claim is refused', { myPluginAccess: 'False' }, '/elsewhere', '/elsewhere'],
  ])('%s', async (_name, claims: Record<string, unknown>, redirectTo: string | undefined, expectedUrl: string) => {
    setup({ claims });
    const router = TestBed.inject(Router);
    router.resetConfig([
      { path: 'page', canActivate: [PermissionGuard], data: { requiredPermission: 'my_plugin_access', redirectTo }, children: [] },
      { path: 'elsewhere', children: [] },
    ]);
    await router.navigateByUrl('/page');
    expect(router.url).toBe(expectedUrl);
  });

  it('sends a user without the claim to data.redirectTo', async () => {
    setup({ claims: { myPluginAccess: 'False' } });
    expect(await run(TestBed.inject(PermissionGuard), { requiredPermission: 'my_plugin_access', redirectTo: '/somewhere' }))
      .toBe('/somewhere');
  });
});

describe('AdminGuard', () => {
  it('lets an admin through', async () => {
    setup({ isAdmin: true });
    expect(await run(TestBed.inject(AdminGuard), { redirectTo: '/account-management/settings' })).toBe(true);
  });

  it('cancels the navigation for a non-admin when no redirectTo is set (unchanged behaviour)', async () => {
    setup({ isAdmin: false });
    expect(await run(TestBed.inject(AdminGuard), {})).toBe(false);
  });

  it('sends a signed-in non-admin to data.redirectTo', async () => {
    setup({ isAdmin: false });
    expect(await run(TestBed.inject(AdminGuard), { redirectTo: '/account-management/settings' }))
      .toBe('/account-management/settings');
  });

  it('logs a signed-out user out and refuses without redirecting, even with redirectTo', async () => {
    const logout = setup({ isAuth: false, isAdmin: false });
    expect(await run(TestBed.inject(AdminGuard), { redirectTo: '/account-management/settings' })).toBe(false);
    expect(logout).toHaveBeenCalledOnce();
  });
});
