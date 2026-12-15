import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import type { Mock } from 'vitest';
import {TestBed} from '@angular/core/testing';
import {
  HttpContext,
  HttpErrorResponse,
  HttpEvent,
  HttpHandler,
  HttpHeaders,
  HttpRequest,
  HttpResponse,
} from '@angular/common/http';
import {defer, Observable, of, throwError} from 'rxjs';
import {ToastrService} from 'ngx-toastr';
import {HttpErrorInterceptor, isLoginRateLimitedUrl, retryAfterSeconds} from './http-error.interceptor';
import {SKIP_LOADER} from './loader-interceptor.service';
import {BACKGROUND_CHECK} from './background-check.token';
import {TranslateService} from '@ngx-translate/core';
import {AuthStateService} from 'src/app/common/store';
import {LoaderService} from 'src/app/common/services';
import * as Sentry from '@sentry/angular';
import {environment} from 'src/environments/environment';

vi.mock('@sentry/angular', () => ({captureException: vi.fn()}));

/**
 * Hand-rolled HttpHandler: every call to handle() shifts one scripted outcome off the
 * queue, so a test can script "first attempt 403, retry 403" precisely.
 */
class ScriptedHandler implements HttpHandler {
  readonly requests: HttpRequest<any>[] = [];

  constructor(private outcomes: Array<() => Observable<HttpEvent<any>>>) {}

  // Like the real backend, every subscription is a request sent: retry() subscribes to the same observable again.
  handle(req: HttpRequest<any>): Observable<HttpEvent<any>> {
    return defer(() => {
      this.requests.push(req);
      const outcome = this.outcomes.shift();
      if (!outcome) {
        throw new Error(`Unexpected extra request to ${req.url}`);
      }
      return outcome();
    });
  }
}

const httpError = (status: number, url: string) =>
  throwError(() => new HttpErrorResponse({status, statusText: 'Error', url}));

const okResponse = (body: any = {ok: true}) =>
  of(new HttpResponse({status: 200, body}) as HttpEvent<any>);

describe('HttpErrorInterceptor', () => {
  let interceptor: HttpErrorInterceptor;
  let authStateService: {refreshToken: Mock; logout: Mock};
  let loaderService: {setLoading: Mock};
  let toastrService: {error: Mock; warning: Mock};
  let translateService: {instant: Mock};

  const url = '/api/templates/index';
  const request = new HttpRequest('GET', url, {
    headers: new HttpHeaders({Authorization: 'Bearer old-token'}),
  });

  // Sentry is off in the default (dev) environment; switch it on so the reporting rules run.
  // The environment file is bundled with the spec by the Angular test builder, so it cannot be
  // replaced with vi.mock; flip the flag on the shared object instead and restore it afterwards.
  const sentryWasEnabled = environment.enableSentry;
  afterEach(() => {
    environment.enableSentry = sentryWasEnabled;
  });

  beforeEach(() => {
    environment.enableSentry = true;
    (Sentry.captureException as Mock).mockClear();
    authStateService = {
      refreshToken: vi.fn(),
      logout: vi.fn(),
    };
    loaderService = {setLoading: vi.fn()};
    toastrService = {error: vi.fn(), warning: vi.fn()};
    // Echo the key with its parameters, so assertions see which text and which wait were asked for.
    translateService = {instant: vi.fn((key: string, params?: any) => (params ? `${key}|${JSON.stringify(params)}` : key))};

    TestBed.configureTestingModule({
      providers: [
        HttpErrorInterceptor,
        {provide: AuthStateService, useValue: authStateService},
        {provide: LoaderService, useValue: loaderService},
        {provide: ToastrService, useValue: toastrService},
        {provide: TranslateService, useValue: translateService},
      ],
    });

    interceptor = TestBed.inject(HttpErrorInterceptor);
  });

  it('keeps the session when the token refresh succeeds but the retried request is still 403', () => {
    authStateService.refreshToken.mockReturnValue(
      of({success: true, model: {accessToken: 'new-token'}})
    );
    const handler = new ScriptedHandler([
      () => httpError(403, url),
      () => httpError(403, url),
    ]);

    let receivedError: HttpErrorResponse | null = null;
    let completedWithoutError = false;
    interceptor.intercept(request, handler).subscribe({
      next: () => {},
      error: (error) => (receivedError = error),
      complete: () => (completedWithoutError = receivedError === null),
    });

    expect(handler.requests.length).toBe(2);
    expect(authStateService.logout).not.toHaveBeenCalled();
    expect(receivedError).toBeInstanceOf(HttpErrorResponse);
    expect(receivedError!.status).toBe(403);
    expect(completedWithoutError).toBe(false);
  });

  it('delivers the response when the retry succeeds after a token refresh', () => {
    authStateService.refreshToken.mockReturnValue(
      of({success: true, model: {accessToken: 'new-token'}})
    );
    const handler = new ScriptedHandler([
      () => httpError(403, url),
      () => okResponse({templates: []}),
    ]);

    let receivedEvent: HttpEvent<any> | null = null;
    let receivedError: any = null;
    interceptor.intercept(request, handler).subscribe({
      next: (event) => (receivedEvent = event),
      error: (error) => (receivedError = error),
    });

    expect(receivedError).toBeNull();
    expect(receivedEvent).toBeInstanceOf(HttpResponse);
    expect((receivedEvent as unknown as HttpResponse<any>).body).toEqual({templates: []});
    expect(authStateService.logout).not.toHaveBeenCalled();
    // the retry must carry the refreshed bearer token
    expect(handler.requests[1].headers.get('Authorization')).toBe('Bearer new-token');
  });

  it('logs out when the token refresh itself fails', () => {
    authStateService.refreshToken.mockReturnValue(
      throwError(() => new Error('refresh failed'))
    );
    const handler = new ScriptedHandler([() => httpError(403, url)]);

    interceptor.intercept(request, handler).subscribe({
      next: () => {},
      error: () => {},
    });

    expect(authStateService.logout).toHaveBeenCalledTimes(1);
    expect(handler.requests.length).toBe(1);
  });

  it('logs out when the token refresh returns an unsuccessful result', () => {
    authStateService.refreshToken.mockReturnValue(of({success: false, model: null}));
    const handler = new ScriptedHandler([() => httpError(403, url)]);

    interceptor.intercept(request, handler).subscribe({
      next: () => {},
      error: () => {},
    });

    expect(authStateService.logout).toHaveBeenCalledTimes(1);
    expect(handler.requests.length).toBe(1);
  });

  it('does not refresh or log out on a non-403 error', () => {
    const handler = new ScriptedHandler([
      () => httpError(500, url),
      () => okResponse(),
    ]);

    interceptor.intercept(request, handler).subscribe({
      next: () => {},
      error: () => {},
    });

    expect(authStateService.refreshToken).not.toHaveBeenCalled();
    expect(authStateService.logout).not.toHaveBeenCalled();
  });

  describe('Sentry reporting', () => {
    // Sentry is reported synchronously; unsubscribing stops a read retry from leaving a timer behind.
    const run = (handler: ScriptedHandler) =>
      interceptor.intercept(request, handler).subscribe({next: () => {}, error: () => {}}).unsubscribe();

    it.each([
      ['network failure / aborted request', 0],
      ['unauthorized', 401],
    ])('does not report a %s (%i)', (_name, status) => {
      run(new ScriptedHandler([() => httpError(status, url), () => okResponse()]));

      expect(Sentry.captureException).not.toHaveBeenCalled();
    });

    it('does not report a forbidden response (403)', () => {
      authStateService.refreshToken.mockReturnValue(
        of({success: true, model: {accessToken: 'new-token'}})
      );

      run(new ScriptedHandler([() => httpError(403, url), () => okResponse()]));

      expect(Sentry.captureException).not.toHaveBeenCalled();
    });

    it.each([400, 404, 500])('reports a %i response', (status) => {
      run(new ScriptedHandler([() => httpError(status, url), () => okResponse()]));

      expect(Sentry.captureException).toHaveBeenCalledTimes(1);
      const reported = (Sentry.captureException as Mock).mock.calls[0][0];
      expect(reported).toBeInstanceOf(HttpErrorResponse);
      expect(reported.status).toBe(status);
    });
  });

  it.each([401, 500])('passes a %i from the delegated sign-in through: no logout, no retry', (status) => {
    const delegatedUrl = '/api/auth/delegated';
    const handler = new ScriptedHandler([() => httpError(status, delegatedUrl), () => okResponse()]);
    let receivedError: HttpErrorResponse | null = null;
    interceptor.intercept(new HttpRequest('POST', delegatedUrl, {assertion: 'x'}), handler).subscribe({
      error: (error) => (receivedError = error),
    });

    expect(handler.requests.length).toBe(1);
    expect(authStateService.logout).not.toHaveBeenCalled();
    expect(receivedError!.status).toBe(status);
  });

  it.each([401, 500])('passes a %i from the central sign-in through: no logout, no retry', (status) => {
    const centralUrl = '/api/auth/central';
    const handler = new ScriptedHandler([() => httpError(status, centralUrl), () => okResponse()]);
    let receivedError: HttpErrorResponse | null = null;
    interceptor.intercept(new HttpRequest('POST', centralUrl, {assertion: 'x'}), handler).subscribe({
      error: (error) => (receivedError = error),
    });

    expect(handler.requests.length).toBe(1);
    expect(authStateService.logout).not.toHaveBeenCalled();
    expect(receivedError!.status).toBe(status);
  });

  it('does not bypass the interceptor for a sibling path such as api/auth/delegated-other', () => {
    const handler = new ScriptedHandler([() => httpError(401, '/api/auth/delegated-other')]);
    interceptor.intercept(new HttpRequest('POST', '/api/auth/delegated-other', {}), handler).subscribe({});
    expect(authStateService.logout).toHaveBeenCalled();
  });

  it('matches the delegated path with a leading slash or query string', () => {
    const handler = new ScriptedHandler([() => httpError(401, 'x')]);
    let err: HttpErrorResponse | null = null;
    interceptor.intercept(new HttpRequest('POST', 'https://t.example/api/auth/delegated?x=1', {}), handler)
      .subscribe({error: (e) => (err = e)});
    expect(err!.status).toBe(401);
    expect(authStateService.logout).not.toHaveBeenCalled();
  });

  it('treats an unparseable URL as not the delegated endpoint and handles the error as before', () => {
    const badUrl = 'http://[bad';
    const handler = new ScriptedHandler([() => httpError(401, 'x')]);
    expect(() => new URL(badUrl, 'http://localhost')).toThrow();
    expect(() =>
      interceptor.intercept(new HttpRequest('POST', badUrl, {}), handler).subscribe({})
    ).not.toThrow();
    expect(authStateService.logout).toHaveBeenCalled();
  });

  describe('background check (BACKGROUND_CHECK)', () => {
    // api/account/central-logout at session start, possibly still carrying an expired stored token.
    const checkUrl = '/api/account/central-logout';
    const check = new HttpRequest('GET', checkUrl, {
      headers: new HttpHeaders({Authorization: 'Bearer expired-token'}),
      context: new HttpContext().set(SKIP_LOADER, true).set(BACKGROUND_CHECK, true),
    });

    beforeEach(() => {
      vi.useFakeTimers();
    });

    afterEach(() => {
      vi.useRealTimers();
    });

    it.each([401, 403])('passes a %i through to the caller: no logout, no token refresh, no retry', (status) => {
      const handler = new ScriptedHandler([() => httpError(status, checkUrl), () => okResponse()]);
      let receivedError: HttpErrorResponse | null = null;
      interceptor.intercept(check, handler).subscribe({error: (error) => (receivedError = error)});
      vi.advanceTimersByTime(10 * 15000);

      expect(handler.requests).toHaveLength(1);
      expect(authStateService.logout).not.toHaveBeenCalled();
      expect(authStateService.refreshToken).not.toHaveBeenCalled();
      expect(loaderService.setLoading).not.toHaveBeenCalled();
      expect(receivedError!.status).toBe(status);
    });

    it.each([0, 502, 503, 504])('does not retry a %i and leaves the loader alone', (status) => {
      const handler = new ScriptedHandler([() => httpError(status, checkUrl), () => okResponse()]);
      let receivedError: HttpErrorResponse | null = null;
      const subscription = interceptor.intercept(check, handler).subscribe({error: (error) => (receivedError = error)});
      vi.advanceTimersByTime(10 * 15000);

      expect(handler.requests).toHaveLength(1);
      expect(receivedError!.status).toBe(status);
      expect(loaderService.setLoading).not.toHaveBeenCalled();
      expect(toastrService.error).not.toHaveBeenCalled();
      subscription.unsubscribe();
    });

    it('still logs out on a 401 from the same URL without the token (the flag, not the path, exempts it)', () => {
      const handler = new ScriptedHandler([() => httpError(401, checkUrl)]);
      interceptor.intercept(new HttpRequest('GET', checkUrl), handler).subscribe();

      expect(authStateService.logout).toHaveBeenCalledTimes(1);
    });
  });

  describe('failed writes and read retries', () => {
    const RETRY_DELAY_MS = 15000;
    const NO_ANSWER = 'The server did not answer. Check whether the change was saved before trying again.';
    const authHeaders = new HttpHeaders({Authorization: 'Bearer old-token'});
    const requestFor = (method: string) =>
      new HttpRequest<any>(method, url, ['POST', 'PUT', 'PATCH'].includes(method) ? {name: 'Example Org A/S'} : null, {
        headers: authHeaders,
      });

    /** Subscribes and records everything the caller would see. */
    const subscribe = (req: HttpRequest<any>, handler: ScriptedHandler) => {
      const seen = {events: [] as HttpEvent<any>[], errors: [] as any[], completed: false};
      const subscription = interceptor.intercept(req, handler).subscribe({
        next: (event) => seen.events.push(event),
        error: (error) => seen.errors.push(error),
        complete: () => (seen.completed = true),
      });
      return {seen, subscription};
    };

    beforeEach(() => {
      vi.useFakeTimers();
    });

    afterEach(() => {
      vi.useRealTimers();
    });

    describe.each(['POST', 'PUT', 'PATCH', 'DELETE'])('a %s', (method) => {
      it.each([0, 404, 500, 502, 503, 504])('failing with %i is sent once and the error reaches the caller', (status) => {
        // Spare successful outcomes: any replay would consume one and show up in handler.requests.
        const handler = new ScriptedHandler([
          () => httpError(status, url),
          ...Array.from({length: 6}, () => () => okResponse()),
        ]);

        const {seen, subscription} = subscribe(requestFor(method), handler);
        vi.advanceTimersByTime(10 * RETRY_DELAY_MS);

        expect(handler.requests).toHaveLength(1);
        expect(seen.events).toHaveLength(0);
        expect(seen.errors).toHaveLength(1);
        expect(seen.errors[0]).toBeInstanceOf(HttpErrorResponse);
        expect(seen.errors[0].status).toBe(status);
        // The loader is LoaderInterceptor's, which counts pending requests; this interceptor leaves it alone.
        expect(loaderService.setLoading).not.toHaveBeenCalled();
        expect(toastrService.error).toHaveBeenCalledTimes(1);
        expect(toastrService.error).toHaveBeenCalledWith(
          status === 0 ? NO_ANSWER : `${status} - Error`,
          'Error',
          {timeOut: 10000},
        );
        expect(authStateService.logout).not.toHaveBeenCalled();
        subscription.unsubscribe();
      });
    });

    it('retries a 403 POST exactly once with the refreshed token, and never again', () => {
      authStateService.refreshToken.mockReturnValue(of({success: true, model: {accessToken: 'new-token'}}));
      const handler = new ScriptedHandler([
        () => httpError(403, url),
        () => okResponse({id: 1}),
        () => okResponse({id: 2}),
      ]);

      const {seen, subscription} = subscribe(requestFor('POST'), handler);
      vi.advanceTimersByTime(10 * RETRY_DELAY_MS);

      expect(handler.requests).toHaveLength(2);
      expect(handler.requests[1].headers.get('Authorization')).toBe('Bearer new-token');
      expect((seen.events[0] as HttpResponse<any>).body).toEqual({id: 1});
      expect(seen.errors).toHaveLength(0);
      subscription.unsubscribe();
    });

    it('retries a GET that got 503 once, 15 seconds later, and delivers the answer', () => {
      const handler = new ScriptedHandler([
        () => httpError(503, url),
        () => okResponse({templates: []}),
      ]);

      const {seen, subscription} = subscribe(requestFor('GET'), handler);
      expect(handler.requests).toHaveLength(1);

      vi.advanceTimersByTime(RETRY_DELAY_MS - 1);
      expect(handler.requests).toHaveLength(1);
      expect(loaderService.setLoading).toHaveBeenCalledWith(true);

      vi.advanceTimersByTime(1);
      expect(handler.requests).toHaveLength(2);
      expect(seen.events).toHaveLength(1);
      expect((seen.events[0] as HttpResponse<any>).body).toEqual({templates: []});
      expect(seen.errors).toHaveLength(0);
      expect(seen.completed).toBe(true);
      expect(toastrService.error).not.toHaveBeenCalled();
      subscription.unsubscribe();
    });

    it.each(['HEAD', 'OPTIONS'])('retries a %s that got 502', (method) => {
      const handler = new ScriptedHandler([() => httpError(502, url), () => okResponse()]);

      const {seen, subscription} = subscribe(requestFor(method), handler);
      vi.advanceTimersByTime(RETRY_DELAY_MS);

      expect(handler.requests).toHaveLength(2);
      expect(seen.events).toHaveLength(1);
      subscription.unsubscribe();
    });

    it('sends a GET that keeps failing with 0 six times in all, then completes without a value', () => {
      const handler = new ScriptedHandler([
        ...Array.from({length: 6}, () => () => httpError(0, url)),
        () => okResponse(),
      ]);

      const {seen, subscription} = subscribe(requestFor('GET'), handler);
      for (let attempt = 2; attempt <= 6; attempt++) {
        vi.advanceTimersByTime(RETRY_DELAY_MS);
        expect(handler.requests).toHaveLength(attempt);
      }
      vi.advanceTimersByTime(10 * RETRY_DELAY_MS);

      expect(handler.requests).toHaveLength(6);
      expect(seen.events).toHaveLength(0);
      expect(seen.errors).toHaveLength(0);
      expect(seen.completed).toBe(true);
      expect(loaderService.setLoading).toHaveBeenCalledTimes(5);
      expect(loaderService.setLoading).not.toHaveBeenCalledWith(false);
      subscription.unsubscribe();
    });

    it('does not retry a background GET (SKIP_LOADER) and leaves the loader alone', () => {
      const handler = new ScriptedHandler([() => httpError(503, url), () => okResponse()]);
      const background = new HttpRequest('GET', url, {context: new HttpContext().set(SKIP_LOADER, true)});

      const {seen, subscription} = subscribe(background, handler);
      vi.advanceTimersByTime(10 * RETRY_DELAY_MS);

      expect(handler.requests).toHaveLength(1);
      expect(seen.errors).toHaveLength(1);
      expect(loaderService.setLoading).not.toHaveBeenCalled();
      subscription.unsubscribe();
    });

    it.each([404, 500])('does not retry a GET that got %i and completes empty', (status) => {
      const handler = new ScriptedHandler([() => httpError(status, url), () => okResponse()]);

      const {seen, subscription} = subscribe(requestFor('GET'), handler);
      vi.advanceTimersByTime(10 * RETRY_DELAY_MS);

      expect(handler.requests).toHaveLength(1);
      expect(seen.events).toHaveLength(0);
      expect(seen.errors).toHaveLength(0);
      expect(seen.completed).toBe(true);
      expect(loaderService.setLoading).not.toHaveBeenCalled();
      subscription.unsubscribe();
    });
  });

  describe('login rate limit (429)', () => {
    const rateLimited = (loginUrl: string, retryAfter?: string) =>
      throwError(() => new HttpErrorResponse({
        status: 429,
        statusText: 'Too Many Requests',
        url: loginUrl,
        headers: retryAfter ? new HttpHeaders({'Retry-After': retryAfter}) : new HttpHeaders(),
      }));

    it.each(['api/auth/token', '/api/auth/google-auth-key', 'api/auth/token/'])(
      'shows the wait from Retry-After and does not replay %s', (loginUrl) => {
        const handler = new ScriptedHandler([() => rateLimited(loginUrl, '42')]);
        const errors: any[] = [];

        interceptor.intercept(new HttpRequest('POST', loginUrl, {}), handler).subscribe({error: (e) => errors.push(e)});

        expect(handler.requests).toHaveLength(1);
        expect(errors).toHaveLength(1);
        expect(errors[0].status).toBe(429);
        expect(toastrService.error).toHaveBeenCalledWith(
          'Too many failed sign-in attempts. Try again in {{seconds}} seconds.|{"seconds":42}',
          'Too many failed sign-ins',
          {timeOut: 10000},
        );
        expect(loaderService.setLoading).toHaveBeenCalledWith(false);
        expect(authStateService.logout).not.toHaveBeenCalled();
        expect(Sentry.captureException).not.toHaveBeenCalled();
      });

    it('falls back to 60 seconds without Retry-After', () => {
      const handler = new ScriptedHandler([() => rateLimited('api/auth/token')]);
      interceptor.intercept(new HttpRequest('POST', 'api/auth/token', {}), handler).subscribe({error: () => {}});
      expect(toastrService.error.mock.calls[0][0]).toContain('{"seconds":60}');
    });

    it('matches only the login endpoints', () => {
      expect(isLoginRateLimitedUrl('api/auth/token')).toBe(true);
      expect(isLoginRateLimitedUrl('/API/Auth/Google-Auth-Key/')).toBe(true);
      expect(isLoginRateLimitedUrl('api/auth/token/refresh')).toBe(false);
      expect(isLoginRateLimitedUrl('api/templates/index')).toBe(false);
    });

    it('reads Retry-After as seconds or as an HTTP date', () => {
      expect(retryAfterSeconds('15')).toBe(15);
      expect(retryAfterSeconds('0')).toBe(1);
      const now = Date.parse('2026-11-01T12:00:00Z');
      expect(retryAfterSeconds('Sun, 01 Nov 2026 12:00:30 GMT', now)).toBe(30);
      expect(retryAfterSeconds('soon')).toBe(60);
      expect(retryAfterSeconds(null)).toBe(60);
    });
  });
});
