import { describe, it, expect, beforeEach, vi } from 'vitest';
import {TestBed} from '@angular/core/testing';
import {Router} from '@angular/router';
import {MAT_DATE_LOCALE} from '@angular/material/core';
import {TranslateService} from '@ngx-translate/core';
import {MockStore, provideMockStore} from '@ngrx/store/testing';
import {BehaviorSubject, Observable, Subject, of, throwError} from 'rxjs';
import {de, enUS, pt} from 'date-fns/locale';
import {AuthStateService} from './auth-state.service';
import {AppSettingsService, AuthService, LocaleService, UserSettingsService} from 'src/app/common/services';
import {customDaLocale} from 'src/app/common/const';
import {
  selectAuthIsAuth,
  selectConnectionStringExists,
  selectCurrentUserClaims,
  selectCurrentUserLanguageId,
  selectCurrentUserLocale,
} from 'src/app/state/auth/auth.selector';
import {Store} from '@ngrx/store';
import {logout} from 'src/app/state/auth/auth.actions';
import {selectIsCmsEnabled} from 'src/app/state/cms';
import {CENTRAL_LOGIN_ORIGIN_STORAGE_KEY, markCentralLoginOrigin} from 'src/app/modules/auth/central-state';

/**
 * Issue #8141: Languages ids are AUTO_INCREMENT-seeded, so on a Galera tenant Dansk=3,
 * English=6, Deutsch=9. The date-picker locale must follow the user's language, not
 * whatever positional language happens to share its DB id.
 */
describe('AuthStateService.dateFnsLocale (shifted Languages ids, #8141)', () => {
  function serviceFor(user: {locale: string; languageId: number}): AuthStateService {
    TestBed.configureTestingModule({
      providers: [
        AuthStateService,
        provideMockStore({
          selectors: [
            {selector: selectAuthIsAuth, value: true},
            {selector: selectConnectionStringExists, value: true},
            {selector: selectCurrentUserClaims, value: {}},
            {selector: selectCurrentUserLocale, value: user.locale},
            {selector: selectCurrentUserLanguageId, value: user.languageId},
          ],
        }),
        {provide: AuthService, useValue: {}},
        {provide: TranslateService, useValue: {}},
        {provide: LocaleService, useValue: {}},
        {provide: Router, useValue: {}},
        {provide: UserSettingsService, useValue: {getCentralLogout: () => of({success: true, model: false})}},
        {provide: AppSettingsService, useValue: {}},
        {provide: MAT_DATE_LOCALE, useValue: new BehaviorSubject(null)},
      ],
    });
    return TestBed.inject(AuthStateService);
  }

  it('uses the Danish date locale for a Danish user whose language row has id 3', () => {
    expect(serviceFor({locale: 'da', languageId: 3}).dateFnsLocale).toBe(customDaLocale);
  });

  it('uses the English date locale for an English user whose language row has id 6', () => {
    expect(serviceFor({locale: 'en-US', languageId: 6}).dateFnsLocale).toBe(enUS);
  });

  it('uses the German date locale for a German user whose language row has id 9', () => {
    expect(serviceFor({locale: 'de-DE', languageId: 9}).dateFnsLocale).toBe(de);
  });

  // updateUserLocale / updateCurrentUserLocaleAndDarkTheme store the region-less code.
  it('uses the German date locale when the stored locale is the shortened "de"', () => {
    expect(serviceFor({locale: 'de', languageId: 3}).dateFnsLocale).toBe(de);
  });

  it('uses the English date locale when the stored locale is the shortened "en"', () => {
    expect(serviceFor({locale: 'en', languageId: 2}).dateFnsLocale).toBe(enUS);
  });

  it('falls back to the language prefix for a regional code that is not an application locale', () => {
    expect(serviceFor({locale: 'de-AT', languageId: 9}).dateFnsLocale).toBe(de);
  });

  it('keeps a full regional code such as "pt-PT" as is', () => {
    expect(serviceFor({locale: 'pt-PT', languageId: 13}).dateFnsLocale).toBe(pt);
  });
});

describe('AuthStateService central login mark', () => {
  let navigate: ReturnType<typeof vi.fn>;
  let service: AuthStateService;
  let assign: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    localStorage.clear();
    navigate = vi.fn().mockResolvedValue(true);
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        AuthStateService,
        provideMockStore({
          selectors: [
            {selector: selectAuthIsAuth, value: true},
            {selector: selectConnectionStringExists, value: true},
            {selector: selectCurrentUserClaims, value: {}},
            {selector: selectCurrentUserLocale, value: 'da'},
            {selector: selectCurrentUserLanguageId, value: 3},
            {selector: selectIsCmsEnabled, value: false},
          ],
        }),
        {provide: AuthService, useValue: {obtainUserClaims: () => of({})}},
        {provide: TranslateService, useValue: {use: () => undefined}},
        {provide: LocaleService, useValue: {initCookies: () => undefined}},
        {provide: Router, useValue: {navigate}},
        {
          provide: UserSettingsService,
          useValue: {
            getUserSettings: () => of({model: {locale: 'da', loginRedirectUrl: null}}),
            getCentralLogout: () => of({success: true, model: false}),
          },
        },
        {provide: AppSettingsService, useValue: {}},
        {provide: MAT_DATE_LOCALE, useValue: new BehaviorSubject(null)},
      ],
    });
    service = TestBed.inject(AuthStateService);
    assign = vi.spyOn(service as unknown as {assignLocation: (url: string) => void}, 'assignLocation')
      .mockImplementation(() => undefined) as unknown as ReturnType<typeof vi.fn>;
  });

  it('sends a marked user to the portal signed-out page with a full page load, and clears the mark', () => {
    markCentralLoginOrigin();
    service.logout();

    expect(assign).toHaveBeenCalledTimes(1);
    expect(assign).toHaveBeenCalledWith('https://my.microting.com/p/my-microting-pn/central/signed-out');
    expect(navigate).not.toHaveBeenCalled();
    expect(localStorage.getItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY)).toBeNull();
  });

  it('after the portal redirect, a second logout() still clears the store but neither navigates nor redirects', () => {
    const dispatch = vi.spyOn(TestBed.inject(Store), 'dispatch');
    markCentralLoginOrigin();
    expect(service.logout()).toBe(true);
    // Even a mark set again (another tab) must not trigger a second redirect or any navigation.
    markCentralLoginOrigin();
    expect(service.logout()).toBe(true);

    expect(assign).toHaveBeenCalledTimes(1);
    expect(navigate).not.toHaveBeenCalled();
    expect(dispatch.mock.calls.filter(([a]) => (a as unknown as {type: string}).type === logout().type).length).toBe(2);
  });

  it('a new login resets the flag: a later unmarked logout() navigates to /auth again', () => {
    markCentralLoginOrigin();
    service.logout();
    service.completeLogin({accessToken: 't', tokenType: 'bearer', expiresIn: 1, role: 'admin'} as never);
    navigate.mockClear();
    service.logout();

    expect(assign).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/auth']);
  });

  it('keeps the normal /auth navigation when there is no mark', () => {
    service.logout();

    expect(assign).not.toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/auth']);
  });

  it('clears a stale mark on any other successful login (local password, delegated)', () => {
    markCentralLoginOrigin();
    service.completeLogin({accessToken: 't', tokenType: 'bearer', expiresIn: 1, role: 'admin'} as never);

    expect(localStorage.getItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY)).toBeNull();
    service.logout();
    expect(assign).not.toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/auth']);
  });
});

/**
 * Central mode: a user with a my.microting.com account is sent to the portal on logout however they
 * signed in. The service asks api/account/central-logout once when the session becomes authenticated.
 */
describe('AuthStateService central logout check', () => {
  let getCentralLogout: ReturnType<typeof vi.fn>;
  let store: MockStore;
  let assign: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.fn>;

  function setup(isAuth: boolean, answer: () => Observable<unknown>): AuthStateService {
    localStorage.removeItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY);
    getCentralLogout = vi.fn(answer);
    navigate = vi.fn().mockResolvedValue(true);
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        AuthStateService,
        provideMockStore({
          selectors: [
            {selector: selectAuthIsAuth, value: isAuth},
            {selector: selectConnectionStringExists, value: true},
            {selector: selectCurrentUserClaims, value: {}},
            {selector: selectCurrentUserLocale, value: 'da'},
            {selector: selectCurrentUserLanguageId, value: 3},
            {selector: selectIsCmsEnabled, value: false},
          ],
        }),
        {provide: AuthService, useValue: {obtainUserClaims: () => of({})}},
        {provide: TranslateService, useValue: {use: () => undefined}},
        {provide: LocaleService, useValue: {initCookies: () => undefined}},
        {provide: Router, useValue: {navigate}},
        {
          provide: UserSettingsService,
          useValue: {getCentralLogout, getUserSettings: () => of({model: {locale: 'da', loginRedirectUrl: null}})},
        },
        {provide: AppSettingsService, useValue: {}},
        {provide: MAT_DATE_LOCALE, useValue: new BehaviorSubject(null)},
      ],
    });
    store = TestBed.inject(MockStore);
    const service = TestBed.inject(AuthStateService);
    assign = vi.spyOn(service as unknown as {assignLocation: (url: string) => void}, 'assignLocation')
      .mockImplementation(() => undefined) as unknown as ReturnType<typeof vi.fn>;
    return service;
  }

  function setAuth(isAuth: boolean) {
    store.overrideSelector(selectAuthIsAuth, isAuth);
    store.refreshState();
  }

  const marked = () => localStorage.getItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY) !== null;

  it('marks the session when the endpoint answers true', () => {
    setup(true, () => of({success: true, model: true}));

    expect(getCentralLogout).toHaveBeenCalledTimes(1);
    expect(marked()).toBe(true);
  });

  it('does not mark the session when the endpoint answers false', () => {
    setup(true, () => of({success: true, model: false}));

    expect(marked()).toBe(false);
  });

  it('does not mark the session when the endpoint fails, and logout() then goes to /auth as today', () => {
    const service = setup(true, () => throwError(() => new Error('500')));

    expect(marked()).toBe(false);
    service.logout();
    expect(assign).not.toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/auth']);
  });

  it('does not mark on an unsuccessful result even if its model is true', () => {
    setup(true, () => of({success: false, model: true}));

    expect(marked()).toBe(false);
  });

  it('keeps an existing mark when the endpoint answers false (a login through the portal button)', () => {
    const answer = new Subject<unknown>();
    setup(false, () => answer);
    markCentralLoginOrigin();
    setAuth(true);
    answer.next({success: true, model: false});

    expect(marked()).toBe(true);
  });

  it('does not ask while the browser is not authenticated', () => {
    setup(false, () => of({success: true, model: true}));

    expect(getCentralLogout).not.toHaveBeenCalled();
    expect(marked()).toBe(false);
  });

  it('asks once per authenticated session, not on every store change, and again after a new login', () => {
    setup(true, () => of({success: true, model: false}));
    store.refreshState();
    setAuth(true);
    expect(getCentralLogout).toHaveBeenCalledTimes(1);

    setAuth(false);
    setAuth(true);
    expect(getCentralLogout).toHaveBeenCalledTimes(2);
  });

  it('sends a linked Central user to the portal signed-out page on logout', () => {
    const service = setup(true, () => of({success: true, model: true}));

    service.logout();

    expect(assign).toHaveBeenCalledWith('https://my.microting.com/p/my-microting-pn/central/signed-out');
    expect(navigate).not.toHaveBeenCalled();
    expect(marked()).toBe(false);
  });

  it('ignores an answer that arrives after the session ended', () => {
    const answer = new Subject<unknown>();
    setup(true, () => answer);
    setAuth(false);
    answer.next({success: true, model: true});

    expect(marked()).toBe(false);
  });

  it('an unlinked user signing in after a linked user\'s session does not inherit the mark', () => {
    let model = true;
    const service = setup(true, () => of({success: true, model}));
    expect(marked()).toBe(true);
    // The linked user's tab is closed without logging out; the mark stays in localStorage. The next user
    // signs in locally: completeLogin clears the mark before the session turns authenticated again.
    setAuth(false);
    model = false;
    service.completeLogin({accessToken: 't', tokenType: 'bearer', expiresIn: 1, role: 'admin'} as never);
    setAuth(true);

    expect(getCentralLogout).toHaveBeenCalledTimes(2);
    expect(marked()).toBe(false);
  });
});
