/**
 * The tenant's half of the central (my.microting.com) web login handshake — the twin of
 * delegated-state.ts, with its own storage key so a delegated round trip and a central one
 * can never spend each other's state. Same login-CSRF reasoning: `/auth/central/start` keeps
 * a fresh state on this origin, the portal echoes it into the assertion, and `/auth/central`
 * compares the two before posting anything. State generation, the hostname's customerNo and
 * reading the echoed state are shared with delegated-state.ts.
 */
import {PORTAL_BASE_URL, storeSignInState, takeSignInState} from './delegated-state';

/** Where the state lives between the two hops. sessionStorage, so a closed tab forgets it. */
export const CENTRAL_STATE_STORAGE_KEY = 'centralSignInState';

/**
 * The portal's login page. Under /p/ because the portal host only lets a signed-out visitor
 * stay on /p/... pages. The path and its two parameter names are a wire contract with the
 * portal repository, which reads `customerNo` and `state` off this URL.
 */
export const CENTRAL_LOGIN_PATH = '/p/my-microting-pn/central/login';

export function storeCentralState(state: string): boolean {
  return storeSignInState(CENTRAL_STATE_STORAGE_KEY, state);
}

/** One-shot read: returns the stored state and always clears it. */
export function takeCentralState(): string | null {
  return takeSignInState(CENTRAL_STATE_STORAGE_KEY);
}

/** The portal URL the start route sends the browser to. Host is a constant; see delegated-state.ts. */
export function centralLoginUrl(customerNo: string, state: string): string {
  return `${PORTAL_BASE_URL}${CENTRAL_LOGIN_PATH}`
    + `?customerNo=${encodeURIComponent(customerNo)}&state=${encodeURIComponent(state)}`;
}

/**
 * The portal's "Login-metoder" page (the profile route of the my-microting plugin's central area). It uses the
 * central account session of the portal, not this tenant's, so no state or customer number travels with it.
 */
export const CENTRAL_PROFILE_PATH = '/p/my-microting-pn/central/profile';

export function centralProfileUrl(): string {
  return `${PORTAL_BASE_URL}${CENTRAL_PROFILE_PATH}`;
}

/**
 * The portal page that ends the portal's own session and then shows its login page. Wire contract
 * with the portal repository; no parameters.
 */
export const CENTRAL_SIGNED_OUT_PATH = '/p/my-microting-pn/central/signed-out';

export function centralSignedOutUrl(): string {
  return `${PORTAL_BASE_URL}${CENTRAL_SIGNED_OUT_PATH}`;
}

/**
 * Marks this browser's tenant session as one that came from a my.microting.com login, so logout
 * can end the portal session too. localStorage, so every tab of the session agrees. Unlike the
 * sign-in state it must outlive a tab.
 */
export const CENTRAL_LOGIN_ORIGIN_STORAGE_KEY = 'centralLoginOrigin';

export function markCentralLoginOrigin(): void {
  try {
    localStorage.setItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY, '1');
  } catch {
    // Storage blocked: logout then behaves as for a local login.
  }
}

export function clearCentralLoginOrigin(): void {
  try {
    localStorage.removeItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY);
  } catch {
    // Nothing to clear if storage is unavailable.
  }
}

/** One-shot read: returns whether the mark was set and always clears it. */
export function takeCentralLoginOrigin(): boolean {
  try {
    const marked = localStorage.getItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY) !== null;
    localStorage.removeItem(CENTRAL_LOGIN_ORIGIN_STORAGE_KEY);
    return marked;
  } catch {
    return false;
  }
}
