import {describe, it, expect, beforeEach, afterEach, vi} from 'vitest';
import {TestBed} from '@angular/core/testing';
import {provideRouter} from '@angular/router';
import {TranslateModule} from '@ngx-translate/core';
import {CentralStartComponent} from './central-start.component';
import {CENTRAL_LOGIN_PATH, CENTRAL_STATE_STORAGE_KEY} from '../../../central-state';
import {DELEGATED_STATE_STORAGE_KEY, PORTAL_BASE_URL} from '../../../delegated-state';

describe('CentralStartComponent', () => {
  function create(hostname: string, url = '/auth/central/start') {
    window.history.replaceState(null, '', url);
    TestBed.configureTestingModule({
      imports: [CentralStartComponent, TranslateModule.forRoot()],
      providers: [provideRouter([])],
    });
    const fixture = TestBed.createComponent(CentralStartComponent);
    const component = fixture.componentInstance as unknown as {
      tenantHostname: () => string;
      assignLocation: (url: string) => void;
    };
    vi.spyOn(component, 'tenantHostname').mockReturnValue(hostname);
    const assign = vi.spyOn(component, 'assignLocation').mockImplementation(() => undefined);
    fixture.detectChanges();
    return {fixture, assign};
  }

  beforeEach(() => sessionStorage.clear());
  afterEach(() => vi.restoreAllMocks());

  it('stores a fresh state under the central key and sends the browser to the portal login page', () => {
    const {fixture, assign} = create('950.microting.com');

    const stored = sessionStorage.getItem(CENTRAL_STATE_STORAGE_KEY);
    expect(stored).toMatch(/^[A-Za-z0-9\-_]{32}$/);
    expect(sessionStorage.getItem(DELEGATED_STATE_STORAGE_KEY)).toBeNull();
    expect(assign).toHaveBeenCalledTimes(1);
    expect(assign).toHaveBeenCalledWith(
      `${PORTAL_BASE_URL}${CENTRAL_LOGIN_PATH}?customerNo=950&state=${stored}`);
    expect(fixture.componentInstance.refused).toBe(false);
  });

  it('takes nothing about the destination from the query string', () => {
    const {assign} = create(
      '950.microting.com',
      '/auth/central/start?customerNo=1043&state=attacker-state&redirect_uri=https://evil.example');

    const url = assign.mock.calls[0][0] as string;
    expect(url).toContain('customerNo=950');
    expect(url).not.toContain('evil.example');
    expect(url).not.toContain('1043');
    expect(url).not.toContain('attacker-state');
  });

  it('refuses when the hostname is not a customer tenant\'s', () => {
    const {fixture, assign} = create('my.microting.com');

    expect(assign).not.toHaveBeenCalled();
    expect(sessionStorage.getItem(CENTRAL_STATE_STORAGE_KEY)).toBeNull();
    expect(fixture.componentInstance.refused).toBe(true);
    expect((fixture.nativeElement as HTMLElement).querySelector('#centralStartError')?.textContent).toContain('Central sign-in refused');
    expect((fixture.nativeElement as HTMLElement).querySelector('#centralPasswordLogin')).not.toBeNull();
  });

  it('refuses rather than leave without a state it can check on the way back', () => {
    vi.spyOn(window.sessionStorage, 'setItem').mockImplementation(() => {
      throw new Error('storage blocked');
    });

    const {fixture, assign} = create('950.microting.com');

    expect(assign).not.toHaveBeenCalled();
    expect(fixture.componentInstance.refused).toBe(true);
    expect((fixture.nativeElement as HTMLElement).querySelector('#centralStartError')?.textContent).toContain('Central sign-in refused');
  });
});
