import {describe, it, expect, beforeEach, afterEach, vi} from 'vitest';
import {
  CENTRAL_LOGIN_PATH,
  CENTRAL_STATE_STORAGE_KEY,
  centralLoginUrl,
  storeCentralState,
  takeCentralState,
} from './central-state';
import {DELEGATED_STATE_STORAGE_KEY, PORTAL_BASE_URL, storeDelegatedState, takeDelegatedState} from './delegated-state';

describe('central-state', () => {
  beforeEach(() => sessionStorage.clear());
  afterEach(() => vi.restoreAllMocks());

  it('builds the portal login URL from the constant host and the /p/ login page', () => {
    expect(CENTRAL_STATE_STORAGE_KEY).toBe('centralSignInState');
    expect(centralLoginUrl('950', 'abc-_123')).toBe(
      'https://my.microting.com/p/my-microting-pn/central/login?customerNo=950&state=abc-_123');
    expect(`${PORTAL_BASE_URL}${CENTRAL_LOGIN_PATH}`).toBe('https://my.microting.com/p/my-microting-pn/central/login');
  });

  it('encodes both parameters, so a widened value can never add a parameter', () => {
    expect(centralLoginUrl('950', 'a&redirect_uri=https://evil.example'))
      .toBe(`${PORTAL_BASE_URL}${CENTRAL_LOGIN_PATH}?customerNo=950&state=a%26redirect_uri%3Dhttps%3A%2F%2Fevil.example`);
  });

  it('stores the state under its own key and reads it back', () => {
    expect(storeCentralState('nonce-1')).toBe(true);
    expect(sessionStorage.getItem(CENTRAL_STATE_STORAGE_KEY)).toBe('nonce-1');
  });

  it('take is one-shot: it returns the state once and clears it', () => {
    storeCentralState('nonce-1');
    expect(takeCentralState()).toBe('nonce-1');
    expect(sessionStorage.getItem(CENTRAL_STATE_STORAGE_KEY)).toBeNull();
    expect(takeCentralState()).toBeNull();
  });

  it('never spends a delegated state, and a delegated take never spends a central one', () => {
    storeDelegatedState('delegated-nonce');
    expect(takeCentralState()).toBeNull();
    expect(sessionStorage.getItem(DELEGATED_STATE_STORAGE_KEY)).toBe('delegated-nonce');

    storeCentralState('central-nonce');
    expect(takeDelegatedState()).toBe('delegated-nonce');
    expect(sessionStorage.getItem(CENTRAL_STATE_STORAGE_KEY)).toBe('central-nonce');
  });

  it('reports a blocked store instead of pretending the state is kept', () => {
    vi.spyOn(window.sessionStorage, 'setItem').mockImplementation(() => {
      throw new Error('storage blocked');
    });
    expect(storeCentralState('nonce-1')).toBe(false);
  });
});
