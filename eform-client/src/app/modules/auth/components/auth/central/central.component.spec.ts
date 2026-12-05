import {describe, it, expect, beforeEach, vi} from 'vitest';
import {TestBed} from '@angular/core/testing';
import {HttpErrorResponse} from '@angular/common/http';
import {provideRouter} from '@angular/router';
import {TranslateModule} from '@ngx-translate/core';
import {of, throwError} from 'rxjs';
import {provideMockStore} from '@ngrx/store/testing';
import {Store} from '@ngrx/store';
import {CentralComponent} from './central.component';
import {AuthService} from 'src/app/common/services';
import {AuthStateService} from 'src/app/common/store';
import {logout} from 'src/app/state/auth/auth.actions';
import {captureDelegatedAssertion, resetDelegatedAssertion} from '../../../delegated-assertion';
import {CENTRAL_LOGIN_ORIGIN_STORAGE_KEY, CENTRAL_STATE_STORAGE_KEY} from '../../../central-state';
import {DELEGATED_STATE_STORAGE_KEY} from '../../../delegated-state';
import {assertionWithState} from '../../../assertion.spec-util';

describe('CentralComponent', () => {
  const token = {accessToken: 'tok', tokenType: 'bearer', role: 'admin'};
  let authService: {loginCentral: ReturnType<typeof vi.fn>; loginDelegated: ReturnType<typeof vi.fn>};
  let authState: {completeLogin: ReturnType<typeof vi.fn>};
  let events: string[];

  /** Mirrors main.ts: the fragment is captured before the app (and Sentry) start. */
  function create(url: string) {
    window.history.replaceState(null, '', url);
    captureDelegatedAssertion();
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [CentralComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        provideMockStore(),
        {provide: AuthService, useValue: authService},
        {provide: AuthStateService, useValue: authState},
      ],
    });
    vi.spyOn(TestBed.inject(Store), 'dispatch').mockImplementation(((action: {type: string}) => {
      events.push(`dispatch:${action.type}`);
    }) as never);
    const fixture = TestBed.createComponent(CentralComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    resetDelegatedAssertion();
    sessionStorage.clear();
    localStorage.clear();
    authService = {loginCentral: vi.fn().mockReturnValue(of(token)), loginDelegated: vi.fn()};
    events = [];
    authState = {completeLogin: vi.fn().mockImplementation(() => events.push('completeLogin'))};
  });

  it('posts the assertion to api/auth/central when the state matches, and stores the session', () => {
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    const assertion = assertionWithState('nonce-1');
    const fixture = create(`/auth/central#assertion=${assertion}`);

    expect(authService.loginCentral).toHaveBeenCalledWith(assertion);
    expect(authService.loginDelegated).not.toHaveBeenCalled();
    expect(events).toEqual([`dispatch:${logout().type}`, 'completeLogin']);
    expect(fixture.componentInstance.refused).toBe(false);
    expect(window.location.hash).toBe('');
  });

  it('marks the session as a central login only after completeLogin has cleared any old mark', () => {
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    authState.completeLogin.mockImplementation(() => {
      events.push('completeLogin');
      // What the real completeLogin does first.
      localStorage.removeItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY);
    });
    create(`/auth/central#assertion=${assertionWithState('nonce-1')}`);

    expect(localStorage.getItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY)).not.toBeNull();
  });

  it('does not mark the session when the server refuses or the state mismatches', () => {
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    authService.loginCentral.mockReturnValue(throwError(() => new HttpErrorResponse({status: 401})));
    create(`/auth/central#assertion=${assertionWithState('nonce-1')}`);
    expect(localStorage.getItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY)).toBeNull();

    resetDelegatedAssertion();
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    create(`/auth/central#assertion=${assertionWithState('nonce-attacker')}`);
    expect(localStorage.getItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY)).toBeNull();
  });

  it('refuses a mismatched state without posting, and offers retry and password login', () => {
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    const fixture = create(`/auth/central#assertion=${assertionWithState('nonce-attacker')}`);
    const element = fixture.nativeElement as HTMLElement;

    expect(authService.loginCentral).not.toHaveBeenCalled();
    expect(authState.completeLogin).not.toHaveBeenCalled();
    expect(fixture.componentInstance.refused).toBe(true);
    expect(element.querySelector('#centralError')?.textContent).toContain('Central sign-in refused');
    expect(element.querySelector('#centralRetry')).not.toBeNull();
    expect(element.querySelector('#centralPasswordLogin')).not.toBeNull();
  });

  it('refuses when this browser never started a central login (login CSRF)', () => {
    const fixture = create(`/auth/central#assertion=${assertionWithState('nonce-attacker')}`);
    expect(authService.loginCentral).not.toHaveBeenCalled();
    expect(fixture.componentInstance.refused).toBe(true);
  });

  it('does not accept a state left by a delegated sign-in', () => {
    sessionStorage.setItem(DELEGATED_STATE_STORAGE_KEY, 'nonce-1');
    const fixture = create(`/auth/central#assertion=${assertionWithState('nonce-1')}`);
    expect(authService.loginCentral).not.toHaveBeenCalled();
    expect(fixture.componentInstance.refused).toBe(true);
  });

  it('refuses with no assertion, and ignores one in the query string', () => {
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    const fixture = create('/auth/central?assertion=from-query');
    expect(authService.loginCentral).not.toHaveBeenCalled();
    expect(fixture.componentInstance.refused).toBe(true);
  });

  it('shows the refusal and keeps the existing session when the server refuses', () => {
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    authService.loginCentral.mockReturnValue(
      throwError(() => new HttpErrorResponse({status: 401, error: {message: 'CentralSignInRefused'}})));
    const fixture = create(`/auth/central#assertion=${assertionWithState('nonce-1')}`);

    expect(authService.loginCentral).toHaveBeenCalledTimes(1);
    expect(events).toEqual([]);
    expect(fixture.componentInstance.refused).toBe(true);
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('CentralSignInRefused');
  });

  it('spends the state on every attempt, refused or not', () => {
    sessionStorage.setItem(CENTRAL_STATE_STORAGE_KEY, 'nonce-1');
    create(`/auth/central#assertion=${assertionWithState('nonce-attacker')}`);
    expect(sessionStorage.getItem(CENTRAL_STATE_STORAGE_KEY)).toBeNull();

    resetDelegatedAssertion();
    const second = create(`/auth/central#assertion=${assertionWithState('nonce-1')}`);
    expect(authService.loginCentral).not.toHaveBeenCalled();
    expect(second.componentInstance.refused).toBe(true);
  });
});
