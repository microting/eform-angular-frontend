import {Injectable} from '@angular/core';
import {HttpEvent, HttpHandler, HttpInterceptor, HttpRequest} from '@angular/common/http';
import {Observable} from 'rxjs';
import {isLoginRateLimitedUrl} from './http-error.interceptor';

/** Read by the server's sign-in check to audit the break-glass login (central-login spec 8.7). */
export const LOCAL_LOGIN_HEADER = 'X-Local-Login';

/**
 * `/auth?local=1` is the plain password form of a Shadow or Central tenant. The switch lives in the
 * browser only, so the password endpoints get this header while the page was opened that way: the
 * server then logs the use (user id only). The header grants nothing and changes no decision.
 */
@Injectable()
export class LocalLoginInterceptor implements HttpInterceptor {
  intercept(request: HttpRequest<any>, next: HttpHandler): Observable<HttpEvent<any>> {
    if (isLoginRateLimitedUrl(request.url) && this.openedWithLocalSwitch()) {
      return next.handle(request.clone({setHeaders: {[LOCAL_LOGIN_HEADER]: '1'}}));
    }
    return next.handle(request);
  }

  /** Seam for tests. */
  protected openedWithLocalSwitch(): boolean {
    return new URLSearchParams(window.location.search).get('local') === '1';
  }
}
