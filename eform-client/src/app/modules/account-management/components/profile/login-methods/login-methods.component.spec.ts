import {TestBed} from '@angular/core/testing';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {describe, expect, it} from 'vitest';
import {da} from 'src/assets/i18n/da';
import {centralProfileUrl} from 'src/app/modules/auth/central-state';
import {LOGIN_PROVIDERS, LoginMethodsComponent} from './login-methods.component';

describe('LoginMethodsComponent', () => {
  const ALL = LOGIN_PROVIDERS.map((p) => p.id);
  const setup = (methods: string[], enabledProviders: string[] = ALL) => {
    TestBed.configureTestingModule({imports: [TranslateModule.forRoot()]});
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('da', da);
    translate.use('da');
    const fixture = TestBed.createComponent(LoginMethodsComponent);
    fixture.componentRef.setInput('methods', methods);
    fixture.componentRef.setInput('enabledProviders', enabledProviders);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const buttons = Array.from(el.querySelectorAll('a.central-provider-btn')) as HTMLAnchorElement[];
    const rows = Array.from(el.querySelectorAll('.login-methods__row')) as HTMLElement[];
    return {el, buttons, rows};
  };

  it('noProviders_ShowsAllFourBrandedButtons_ThatOpenThePortalLoginMethods', () => {
    const {buttons, rows} = setup(['password']);
    expect(rows).toEqual([]);
    expect(buttons.map((b) => b.textContent!.trim())).toEqual([
      'Forbind med Apple', 'Forbind med Google', 'Forbind med Microsoft', 'Forbind med Facebook',
    ]);
    for (const [i, id] of ['apple', 'google', 'microsoft', 'facebook'].entries()) {
      expect(buttons[i].classList).toContain(`central-provider-btn--${id}`);
      expect(buttons[i].querySelector(`svg[data-logo="${id}"]`)).not.toBeNull();
      expect(buttons[i].getAttribute('href')).toBe(centralProfileUrl());
      expect(buttons[i].getAttribute('target')).toBe('_blank');
      expect(buttons[i].getAttribute('rel')).toBe('noopener');
    }
  });

  it('connectedProviders_AreRowsWithLogoNameAndCheck_TheOthersStayButtons', () => {
    const {el, buttons, rows} = setup(['password', 'google', 'Microsoft']);
    expect(rows.map((r) => r.getAttribute('data-method'))).toEqual(['google', 'microsoft']);
    for (const row of rows) {
      expect(row.querySelector('svg[data-logo]')).not.toBeNull();
      expect(row.querySelector('.login-methods__ok')!.textContent!.trim()).toBe('check');
    }
    expect(rows.map((r) => r.querySelector('.login-methods__name')!.textContent!.trim())).toEqual(['Google', 'Microsoft']);
    expect(buttons.map((b) => b.id)).toEqual(['connectProvider-apple', 'connectProvider-facebook']);
    expect(el.textContent).toContain('Forbind flere:');
  });

  it('allConnected_ShowsNoButtons', () => {
    const {buttons, rows} = setup(['apple', 'google', 'microsoft', 'facebook']);
    expect(rows.length).toBe(4);
    expect(buttons).toEqual([]);
  });

  it('onlyProvidersEnabledOnThePortal_GetAConnectButton', () => {
    const {buttons} = setup(['password'], ['apple']);
    expect(buttons.map((b) => b.id)).toEqual(['connectProvider-apple']);
  });

  it('enabledProviderNames_AreMatchedCaseInsensitively', () => {
    const {buttons} = setup(['password'], ['Apple', 'GOOGLE']);
    expect(buttons.map((b) => b.id)).toEqual(['connectProvider-apple', 'connectProvider-google']);
  });

  it('aConnectedProvider_StaysARow_EvenWhenNotEnabled', () => {
    const {buttons, rows} = setup(['password', 'google'], ['apple']);
    expect(rows.map((r) => r.getAttribute('data-method'))).toEqual(['google']);
    expect(buttons.map((b) => b.id)).toEqual(['connectProvider-apple']);
  });

  it('noneEnabled_NoneConnected_ShowsNoButtonsAndNoConnectText', () => {
    const {el, buttons, rows} = setup(['password'], []);
    expect(rows).toEqual([]);
    expect(buttons).toEqual([]);
    expect(el.textContent!.trim()).toBe('');
  });
});
