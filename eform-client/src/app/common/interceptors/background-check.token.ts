import {HttpContextToken} from '@angular/common/http';

/**
 * Set on a background question that must never end or change the session (e.g. api/account/central-logout at
 * session start, which can run with a stored token that has already expired). HttpErrorInterceptor passes its
 * errors straight to the caller: no logout or token refresh on 401/403, no retry. Kept in its own file so a
 * service can set it without importing the interceptor.
 */
export const BACKGROUND_CHECK = new HttpContextToken<boolean>(() => false);
