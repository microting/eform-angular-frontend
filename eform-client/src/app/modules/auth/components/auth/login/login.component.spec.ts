import {describe, it, expect, beforeEach, vi} from 'vitest';
import {TestBed} from '@angular/core/testing';
import {Router, provideRouter} from '@angular/router';
import {RouterTestingHarness} from '@angular/router/testing';
import {TranslateModule} from '@ngx-translate/core';
import {provideMockStore} from '@ngrx/store/testing';
import {ReplaySubject} from 'rxjs';
import {LoginComponent} from './login.component';
import {AppSettingsService, GoogleAuthService, TitleService} from 'src/app/common/services';
import {AuthStateService} from 'src/app/common/store';
import {LoginPageSettingsModel} from 'src/app/common/models';
import {selectAuthIsAuth} from 'src/app/state';

describe('LoginComponent (central login)', () => {
  let settings: {loginPageSettingsModel: Partial<LoginPageSettingsModel>; loginPageSettingsLoaded$: ReplaySubject<LoginPageSettingsModel>};

  /** The login page at `url`, after AuthComponent has loaded `model` from api/settings/login-page. */
  async function open(url: string, model: Partial<LoginPageSettingsModel>, isAuth = false,
                      hostname = '950.microting.com') {
    vi.spyOn(LoginComponent.prototype as unknown as {tenantHostname: () => string}, 'tenantHostname')
      .mockReturnValue(hostname);
    settings = {loginPageSettingsModel: model, loginPageSettingsLoaded$: new ReplaySubject(1)};
    settings.loginPageSettingsLoaded$.next(model as LoginPageSettingsModel);
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        provideRouter([{path: 'auth', component: LoginComponent}]),
        provideMockStore({selectors: [{selector: selectAuthIsAuth, value: isAuth}]}),
        {provide: AppSettingsService, useValue: settings},
        {provide: GoogleAuthService, useValue: {}},
        {provide: TitleService, useValue: {setTitle: vi.fn()}},
        {provide: AuthStateService, useValue: {updateUserLocale: vi.fn(), login: vi.fn()}},
      ],
    });
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    harness.detectChanges();
    return {navigate, element: harness.routeNativeElement as HTMLElement};
  }

  beforeEach(() => {
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  it('shows the my.microting.com button when the tenant is in Shadow or Central', async () => {
    const {element, navigate} = await open('/auth', {centralLogin: true, webRedirect: false});
    const button = element.querySelector('#centralLoginBtn');
    expect(button).not.toBeNull();
    expect(button!.getAttribute('href')).toBe('/auth/central/start');
    expect(element.querySelector('#loginBtn')).not.toBeNull();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('shows only the form in Local mode', async () => {
    const {element, navigate} = await open('/auth', {centralLogin: false, webRedirect: false});
    expect(element.querySelector('#centralLoginBtn')).toBeNull();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('WebRedirect sends the login page to /auth/central/start', async () => {
    const {navigate} = await open('/auth', {centralLogin: true, webRedirect: true});
    expect(navigate).toHaveBeenCalledWith(['/auth/central/start']);
  });

  it('?local=1 shows the plain form: no redirect and no button', async () => {
    const {element, navigate} = await open('/auth?local=1', {centralLogin: true, webRedirect: true});
    expect(navigate).not.toHaveBeenCalledWith(['/auth/central/start']);
    expect(element.querySelector('#centralLoginBtn')).toBeNull();
    expect(element.querySelector('#loginBtn')).not.toBeNull();
  });

  it('shows the forgot-password link in Central mode even without the tenant\'s SendGrid', async () => {
    const {element} = await open('/auth', {centralLogin: true, centralMode: true, webRedirect: false, isSendGridExists: false});
    expect(element.querySelector('.ds-login-submit__link')).not.toBeNull();
  });

  it.each([
    ['Local', false],
    ['Shadow', true],
  ])('keeps today\'s forgot-password condition in %s mode: hidden without SendGrid', async (_mode, centralLogin) => {
    const {element} = await open('/auth', {centralLogin, centralMode: false, webRedirect: false, isSendGridExists: false});
    expect(element.querySelector('.ds-login-submit__link')).toBeNull();
  });

  it('shows the forgot-password link with SendGrid in any mode', async () => {
    const {element} = await open('/auth', {centralLogin: false, centralMode: false, webRedirect: false, isSendGridExists: true});
    expect(element.querySelector('.ds-login-submit__link')).not.toBeNull();
  });

  it('on a custom domain (no customerNo in the hostname) hides the button and does not redirect', async () => {
    const {element, navigate} = await open('/auth', {centralLogin: true, webRedirect: true}, false, 'eform.example.org');
    expect(element.querySelector('#centralLoginBtn')).toBeNull();
    expect(element.querySelector('#loginBtn')).not.toBeNull();
    expect(navigate).not.toHaveBeenCalledWith(['/auth/central/start']);
  });

  it('does not redirect a browser that is already signed in', async () => {
    const {navigate} = await open('/auth', {centralLogin: true, webRedirect: true}, true);
    expect(navigate).not.toHaveBeenCalledWith(['/auth/central/start']);
  });
});
