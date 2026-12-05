import { describe, it, expect, beforeEach, vi } from 'vitest';
import {TestBed} from '@angular/core/testing';
import {Router} from '@angular/router';
import {MAT_DATE_LOCALE} from '@angular/material/core';
import {TranslateService} from '@ngx-translate/core';
import {provideMockStore} from '@ngrx/store/testing';
import {BehaviorSubject, of} from 'rxjs';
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
        {provide: UserSettingsService, useValue: {}},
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
        {provide: UserSettingsService, useValue: {getUserSettings: () => of({model: {locale: 'da', loginRedirectUrl: null}})}},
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

  it('only redirects once: a second logout() goes the normal way', () => {
    markCentralLoginOrigin();
    service.logout();
    service.logout();

    expect(assign).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/auth']);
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
    expect(dispatch.mock.calls.filter(([a]) => (a as {type: string}).type === logout().type).length).toBe(2);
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
