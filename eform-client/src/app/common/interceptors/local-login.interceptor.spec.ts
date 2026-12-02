import {describe, it, expect} from 'vitest';
import {HttpHandler, HttpRequest, HttpResponse} from '@angular/common/http';
import {of} from 'rxjs';
import {LOCAL_LOGIN_HEADER, LocalLoginInterceptor} from './local-login.interceptor';

class Switched extends LocalLoginInterceptor {
  constructor(private on: boolean) {
    super();
  }

  protected override openedWithLocalSwitch(): boolean {
    return this.on;
  }
}

function run(interceptor: LocalLoginInterceptor, url: string): HttpRequest<unknown> {
  let seen!: HttpRequest<unknown>;
  const handler: HttpHandler = {
    handle: (request) => {
      seen = request;
      return of(new HttpResponse());
    },
  };
  interceptor.intercept(new HttpRequest('POST', url, {}), handler).subscribe();
  return seen;
}

describe('LocalLoginInterceptor', () => {
  it('marks the password endpoints while the page was opened with ?local=1', () => {
    expect(run(new Switched(true), '/api/auth/token').headers.get(LOCAL_LOGIN_HEADER)).toBe('1');
    expect(run(new Switched(true), '/api/auth/google-auth-key').headers.get(LOCAL_LOGIN_HEADER)).toBe('1');
  });

  it('leaves them alone without the switch', () => {
    expect(run(new Switched(false), '/api/auth/token').headers.has(LOCAL_LOGIN_HEADER)).toBe(false);
  });

  it('never marks other requests', () => {
    expect(run(new Switched(true), '/api/account/user-info').headers.has(LOCAL_LOGIN_HEADER)).toBe(false);
    expect(run(new Switched(true), '/api/auth/token/refresh').headers.has(LOCAL_LOGIN_HEADER)).toBe(false);
  });
});
