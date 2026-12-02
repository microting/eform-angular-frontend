import {afterEach, beforeEach, describe, expect, it, vi} from 'vitest';
import {TestBed} from '@angular/core/testing';
import {HttpInterceptorFn, provideHttpClient, withInterceptors} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {Router, provideRouter} from '@angular/router';
import {BehaviorSubject, EMPTY, Subscription} from 'rxjs';
import {SKIP_LOADER} from 'src/app/common/interceptors';
import {BADGE_NAVIGATION_THROTTLE_MS, BADGE_REFRESH_MS, MenuBadgeService, badgePath, visibleBadgePaths} from './menu-badge.service';

describe('badgePath', () => {
  it.each([
    ['api/crm/leads/count', '/api/crm/leads/count'],
    ['/api/crm/leads/count', '/api/crm/leads/count'],
    [' api/x ', '/api/x'],
  ])('turns "%s" into the API path "%s"', (url, expected) => {
    expect(badgePath(url)).toBe(expected);
  });

  it.each([undefined, null, '', '  ', 'https://example.com/count', '//example.com/count', 'javascript:alert(1)', '/\\example.com'])(
    'gives no path for "%s"', url => {
      expect(badgePath(url as string)).toBeNull();
    });
});

describe('visibleBadgePaths', () => {
  const holding = (...claims: string[]) => (guards: string[]) => guards.length === 0 || guards.some(g => claims.includes(g));

  it('takes the paths of visible items and their visible children, once each', () => {
    const menu = [
      {badgeUrl: 'api/a', guards: [], menuItems: [{badgeUrl: 'api/b', guards: ['b']}, {badgeUrl: 'api/c', guards: ['c']}]},
      {badgeUrl: '/api/a', guards: []},
      {guards: []},
    ];
    expect(visibleBadgePaths(menu, holding('c'))).toEqual(['/api/a', '/api/c']);
  });

  it('skips the children of a dropdown the user cannot see', () => {
    const menu = [{guards: ['crm'], menuItems: [{badgeUrl: 'api/leads', guards: []}]}];
    expect(visibleBadgePaths(menu, holding())).toEqual([]);
  });
});

describe('MenuBadgeService', () => {
  let http: HttpTestingController;
  let service: MenuBadgeService;
  let paths$: BehaviorSubject<string[]>;
  let latest: Record<string, number> | undefined;
  let sub: Subscription;

  // Like HttpErrorInterceptor after some failures: the call ends without a value.
  const endsEmpty: HttpInterceptorFn = (req, next) => req.url === '/api/empty' ? EMPTY : next(req);

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([endsEmpty])), provideHttpClientTesting(), provideRouter([{path: '**', children: []}])],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(MenuBadgeService);
    paths$ = new BehaviorSubject<string[]>([]);
    latest = undefined;
  });

  afterEach(() => {
    sub?.unsubscribe();
    vi.useRealTimers();
  });

  const start = (paths: string[]) => {
    paths$.next(paths);
    sub = service.counts(paths$).subscribe(counts => latest = counts);
    vi.advanceTimersByTime(0);
  };

  it('sends no request when no item has a badge', () => {
    start([]);
    vi.advanceTimersByTime(BADGE_REFRESH_MS * 2);
    http.expectNone(() => true);
    expect(latest).toEqual({});
  });

  it('keeps counts above zero and fetches without the page loader', () => {
    start(['/api/a', '/api/b']);
    const a = http.expectOne('/api/a');
    expect(a.request.context.get(SKIP_LOADER)).toBe(true);
    a.flush({success: true, model: {count: 3}});
    http.expectOne('/api/b').flush({success: true, model: {count: 0}});
    expect(latest).toEqual({'/api/a': 3});
  });

  it('shows no badge for a failed call or an unsuccessful answer', () => {
    start(['/api/a', '/api/b']);
    http.expectOne('/api/a').flush('boom', {status: 500, statusText: 'Server Error'});
    http.expectOne('/api/b').flush({success: false, message: 'no'});
    expect(latest).toEqual({});
  });

  it('fetches again after the refresh interval', () => {
    start(['/api/a']);
    http.expectOne('/api/a').flush({success: true, model: {count: 1}});
    vi.advanceTimersByTime(BADGE_REFRESH_MS);
    http.expectOne('/api/a').flush({success: true, model: {count: 2}});
    expect(latest).toEqual({'/api/a': 2});
  });

  it('still shows the other counts when a call ends without a value', () => {
    start(['/api/a', '/api/empty']);
    http.expectOne('/api/a').flush({success: true, model: {count: 2}});
    expect(latest).toEqual({'/api/a': 2});
  });

  it('fetches again after navigation, but not more often than the throttle allows', async () => {
    start(['/api/a']);
    http.expectOne('/api/a').flush({success: true, model: {count: 1}});
    vi.advanceTimersByTime(BADGE_NAVIGATION_THROTTLE_MS);
    http.expectNone('/api/a');

    await TestBed.inject(Router).navigateByUrl('/leads');
    http.expectOne('/api/a').flush({success: true, model: {count: 5}});
    expect(latest).toEqual({'/api/a': 5});

    await TestBed.inject(Router).navigateByUrl('/other');
    http.expectNone('/api/a');
  });
});
