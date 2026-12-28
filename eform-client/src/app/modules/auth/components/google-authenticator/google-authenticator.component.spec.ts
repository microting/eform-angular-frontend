import {describe, it, expect, beforeEach, vi} from 'vitest';
import {ComponentFixture, TestBed} from '@angular/core/testing';
import {provideRouter, Router} from '@angular/router';
import {TranslateModule} from '@ngx-translate/core';
import * as QRCode from 'qrcode';
import {GoogleAuthenticatorModel, LoginRequestModel} from 'src/app/common/models/auth';
import {AuthStateService} from 'src/app/common/store';
import {TwoFactorHandoverService} from '../../two-factor-handover.service';
import {GoogleAuthenticatorComponent} from './google-authenticator.component';

const PSK = 'GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ';
const OTPAUTH = `otpauth://totp/jane.doe%2B2fa%40example.com?secret=${PSK}&issuer=EformApplication`;

describe('GoogleAuthenticatorComponent', () => {
  let login: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.fn>;

  function configure() {
    login = vi.fn();
    TestBed.configureTestingModule({
      imports: [GoogleAuthenticatorComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        {provide: AuthStateService, useValue: {login}},
      ],
    });
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  }

  function show() {
    const fixture = TestBed.createComponent(GoogleAuthenticatorComponent);
    fixture.detectChanges();
    return fixture;
  }

  /** The page as the login form opens it. */
  function create(googleAuthData: Partial<GoogleAuthenticatorModel>) {
    configure();
    TestBed.inject(TwoFactorHandoverService).put({
      loginData: new LoginRequestModel({username: 'jane.doe+2fa@example.com', password: 'p'}),
      googleAuthData: googleAuthData as GoogleAuthenticatorModel,
    });
    return show();
  }

  const root = (fixture: ComponentFixture<unknown>) => fixture.nativeElement as HTMLElement;
  const image = (fixture: ComponentFixture<unknown>) => root(fixture).querySelector('img');

  const drawnQrCode = (fixture: ComponentFixture<unknown>) => vi.waitFor(() => {
    fixture.detectChanges();
    const src = image(fixture)?.src;
    expect(src).toMatch(/^data:image\/png;base64,/);
    return src;
  });

  /** The API sends the otpauth URL percent-encoded once. */
  const enrolment = {psk: PSK, barcodeUrl: encodeURIComponent(OTPAUTH)};

  beforeEach(() => TestBed.resetTestingModule());

  it('draws the QR code in the browser, so the secret is never sent to another site', async () => {
    const fixture = create(enrolment);

    await drawnQrCode(fixture);

    const resources = Array.from(root(fixture).querySelectorAll('[src]')).map(x => x.getAttribute('src'));
    expect(resources.filter(x => /^(https?:)?\/\//.test(x ?? ''))).toEqual([]);
  });

  it('encodes the decoded otpauth URL, which is what the authenticator app reads', async () => {
    const expected = await QRCode.toDataURL(OTPAUTH);
    const fixture = create(enrolment);

    expect(await drawnQrCode(fixture)).toBe(expected);
  });

  it('shows the illustration and no key when the user is already set up', () => {
    const fixture = create({});

    expect(image(fixture)?.getAttribute('src')).toContain('google-auth-image.jpg');
    expect(root(fixture).textContent).not.toContain('Your PSK');
  });

  it('logs in with the code the user types', () => {
    const fixture = create({});
    const button = root(fixture).querySelector('button') as HTMLButtonElement;
    const input = root(fixture).querySelector<HTMLInputElement>('input#code');
    expect(input).not.toBeNull();
    expect(button.disabled).toBe(true);

    input!.value = '123456';
    input!.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(button.disabled).toBe(false);
    button.click();

    expect(navigate).not.toHaveBeenCalled();
    expect(login).toHaveBeenCalledTimes(1);
    expect(login.mock.calls[0][0]).toMatchObject({username: 'jane.doe+2fa@example.com', password: 'p', code: '123456'});
  });

  it('goes back to the login page when it is reloaded or opened directly', () => {
    configure();
    show();

    // Replaces the entry, or Back would land here and be sent forward again.
    expect(navigate).toHaveBeenCalledWith(['/auth'], {replaceUrl: true});
  });

  it('forgets the login once the page has it', () => {
    create({});

    expect(TestBed.inject(TwoFactorHandoverService).take()).toBeNull();
  });
});
