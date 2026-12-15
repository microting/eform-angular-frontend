import {TestBed} from '@angular/core/testing';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {NoopAnimationsModule} from '@angular/platform-browser/animations';
import {Observable, of} from 'rxjs';
import {afterEach, describe, expect, it, vi} from 'vitest';
import {da} from 'src/assets/i18n/da';
import {ContactVerificationService} from 'src/app/common/services/account/contact-verification.service';
import {
  ContactVerificationComponent,
  contactRefusalText,
  formatPhone,
  toLoginPhone,
} from './contact-verification.component';

describe('ContactVerificationComponent', () => {
  afterEach(() => vi.useRealTimers());

  const setup = (opts: {
    channel: 'sms' | 'email';
    value?: string | null;
    isConfirmed?: boolean;
    pending?: boolean;
    send?: () => Observable<any>;
    confirm?: () => Observable<any>;
  }) => {
    const sendCode = vi.fn(opts.send ?? (() => of({success: true, model: {sent: true, resendInSeconds: 60}})));
    const confirm = vi.fn(opts.confirm ?? (() => of({success: true, model: {confirmed: true}})));
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot(), NoopAnimationsModule],
      providers: [{provide: ContactVerificationService, useValue: {sendCode, confirm}}],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('da', da);
    translate.use('da');
    const fixture = TestBed.createComponent(ContactVerificationComponent);
    fixture.componentRef.setInput('channel', opts.channel);
    fixture.componentRef.setInput('value', opts.value ?? null);
    fixture.componentRef.setInput('isConfirmed', opts.isConfirmed ?? false);
    fixture.componentRef.setInput('pending', opts.pending ?? false);
    const confirmed = vi.fn();
    fixture.componentInstance.confirmed.subscribe(confirmed);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const q = (sel: string) => el.querySelector(sel) as HTMLElement | null;
    // The visible label, without a mat-icon's ligature name.
    const text = (sel: string) => {
      const node = q(sel)?.cloneNode(true) as HTMLElement | undefined;
      node?.querySelectorAll('mat-icon').forEach((icon) => icon.remove());
      return node?.textContent?.replace(/\s+/g, ' ').trim() ?? null;
    };
    const type = (sel: string, value: string) => {
      const input = q(sel) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const click = (sel: string) => {
      q(sel)!.click();
      fixture.detectChanges();
    };
    return {fixture, el, q, text, type, click, sendCode, confirm, confirmed};
  };

  it('sms_Unconfirmed_ShowsIkkeBekraeftet_AndSendKode', async () => {
    const {fixture, text, q} = setup({channel: 'sms', value: '+4512345678'});
    await fixture.whenStable();
    expect(text('#contact-sms-unconfirmed')).toBe('Ikke bekræftet');
    expect(text('#contact-sms-send')).toBe('Send kode');
    expect((q('#contact-sms-target') as HTMLInputElement).value).toBe('+4512345678');
  });

  it('sms_Confirmed_LocallyStoredEightDigits_ShownAsDanishE164', () => {
    const {text} = setup({channel: 'sms', value: '12345678', isConfirmed: true});
    expect(text('#contact-sms-value')).toBe('+45 12 34 56 78');
  });

  it('sms_Send_ShowsCodeField_AndCountdown', async () => {
    vi.useFakeTimers();
    const {fixture, text, q, click, sendCode} = setup({channel: 'sms', value: '+4512345678'});
    click('#contact-sms-send');
    expect(sendCode).toHaveBeenCalledWith('sms', '+4512345678');
    expect(q('#contact-sms-code')).not.toBeNull();
    expect(text('mat-label')).toBe('Kode fra SMS');
    expect(text('#contact-sms-sent')).toBe('Koden er sendt til +45 12 34 56 78. Den gælder i 24 timer.');
    expect(text('#contact-sms-resend')).toBe('Send igen om 60 s');
    expect((q('#contact-sms-resend') as HTMLButtonElement).disabled).toBe(true);
    vi.advanceTimersByTime(12_000);
    fixture.detectChanges();
    expect(text('#contact-sms-resend')).toBe('Send igen om 48 s');
    vi.advanceTimersByTime(48_000);
    fixture.detectChanges();
    expect(text('#contact-sms-resend')).toBe('Send kode');
    expect((q('#contact-sms-resend') as HTMLButtonElement).disabled).toBe(false);
  });

  it('sms_SendsTheTypedNumber', () => {
    const {type, click, sendCode} = setup({channel: 'sms', value: null});
    type('#contact-sms-target', ' 12 34 56 78 ');
    click('#contact-sms-send');
    expect(sendCode).toHaveBeenCalledWith('sms', '+4512345678');
  });

  it('sms_TypedLocalNumber_IsSentAndConfirmedAsE164_AndMatchesTheReloadedStatus', () => {
    const {fixture, text, type, click, confirm} = setup({channel: 'sms', value: null});
    type('#contact-sms-target', '12 34 56 78');
    click('#contact-sms-send');
    expect(text('#contact-sms-sent')).toBe('Koden er sendt til +45 12 34 56 78. Den gælder i 24 timer.');
    type('#contact-sms-code', '482913');
    click('#contact-sms-confirm');
    expect(confirm).toHaveBeenCalledWith('sms', '+4512345678', '482913');
    expect(text('#contact-sms-value')).toBe('+45 12 34 56 78');
    // The page reloads the status; the portal mirrored the number back.
    fixture.componentRef.setInput('value', '+4512345678');
    fixture.componentRef.setInput('isConfirmed', true);
    fixture.detectChanges();
    expect(fixture.componentInstance.confirmedTarget).toBeNull();
    expect(text('#contact-sms-value')).toBe('+45 12 34 56 78');
    expect(text('#contact-sms-confirmed')).toBe('Bekræftet');
  });

  it('sms_NotANumber_ShowsInvalid_AndSendsNothing', () => {
    const {type, click, text, sendCode} = setup({channel: 'sms', value: null});
    type('#contact-sms-target', '1234');
    click('#contact-sms-send');
    expect(sendCode).not.toHaveBeenCalled();
    expect(text('#contact-sms-error')).toBe('Nummeret eller adressen er ikke gyldig.');
  });

  it('toLoginPhone_ReadsANumberAsThePortalDoes', () => {
    expect(toLoginPhone('12 34 56 78')).toBe('+4512345678');
    expect(toLoginPhone('12-34-56-78')).toBe('+4512345678');
    expect(toLoginPhone('+45 12 34 56 78')).toBe('+4512345678');
    expect(toLoginPhone('0046 70 123 45 67')).toBe('+46701234567');
    expect(toLoginPhone('+4512345678901234')).toBeNull(); // 17 characters
    expect(toLoginPhone('02345678')).toBeNull();
    expect(toLoginPhone('1234567')).toBeNull();
    expect(toLoginPhone('+0512345678')).toBeNull();
    expect(toLoginPhone('')).toBeNull();
    expect(formatPhone('+4512345678')).toBe('+45 12 34 56 78');
    expect(formatPhone('+46701234567')).toBe('+46701234567');
  });

  it('sms_EmptyNumber_SendIsDisabled_AndSendsNothing', () => {
    const {q, fixture, sendCode} = setup({channel: 'sms', value: null});
    expect((q('#contact-sms-send') as HTMLButtonElement).disabled).toBe(true);
    fixture.componentInstance.send();
    expect(sendCode).not.toHaveBeenCalled();
  });

  it('sms_Confirm_ShowsBekraeftet_AndAsksForAReload', () => {
    const {text, type, click, confirm, confirmed, q} = setup({channel: 'sms', value: '+4512345678'});
    click('#contact-sms-send');
    type('#contact-sms-code', '482913');
    click('#contact-sms-confirm');
    expect(confirm).toHaveBeenCalledWith('sms', '+4512345678', '482913');
    expect(confirmed).toHaveBeenCalledTimes(1);
    expect(text('#contact-sms-confirmed')).toBe('Bekræftet');
    expect(text('#contact-sms-value')).toBe('+45 12 34 56 78');
    expect(text('#contact-sms-change')).toBe('Skift nummer');
    expect(q('#contact-sms-code')).toBeNull();
  });

  it('sms_WrongCode_ShowsTriesLeft_AndKeepsTheCodeField', () => {
    const {text, type, click, confirmed, q} = setup({
      channel: 'sms',
      value: '+4512345678',
      confirm: () => of({success: false, message: 'ContactCodeWrong', model: {confirmed: false, triesLeft: 4}}),
    });
    click('#contact-sms-send');
    type('#contact-sms-code', '111111');
    click('#contact-sms-confirm');
    expect(text('#contact-sms-error')).toBe('Forkert kode. Du har 4 forsøg tilbage.');
    expect(q('#contact-sms-code')).not.toBeNull();
    expect(confirmed).not.toHaveBeenCalled();
  });

  it('sms_Confirmed_ChangeNumber_GoesBackToTheField', () => {
    const {q, click, text} = setup({channel: 'sms', value: '+4512345678', isConfirmed: true});
    expect(text('#contact-sms-confirmed')).toBe('Bekræftet');
    click('#contact-sms-change');
    expect(q('#contact-sms-target')).not.toBeNull();
    expect(text('#contact-sms-unconfirmed')).toBe('Ikke bekræftet');
    expect(text('#contact-sms-cancel')).toBe('Annuller');
  });

  it('sms_TooSoon_ShowsTheWait_AndCountsDown', () => {
    const {text, click, q} = setup({
      channel: 'sms',
      value: '+4512345678',
      send: () => of({success: false, message: 'ContactTooSoon', model: {sent: false, resendInSeconds: 42}}),
    });
    click('#contact-sms-send');
    expect(text('#contact-sms-error')).toBe('Vent 42 s, før du sender igen.');
    expect(text('#contact-sms-send')).toBe('Send igen om 42 s');
    expect((q('#contact-sms-send') as HTMLButtonElement).disabled).toBe(true);
  });

  it('email_Unconfirmed_ShowsSendBekraeftelse_AndSendsTheOwnAddress', () => {
    const {text, click, sendCode} = setup({channel: 'email', value: 'jane.doe@example.org'});
    expect(text('#contact-email-value')).toBe('jane.doe@example.org');
    expect(text('#contact-email-unconfirmed')).toBe('Ikke bekræftet');
    expect(text('#contact-email-send')).toBe('Send bekræftelse');
    click('#contact-email-send');
    expect(sendCode).toHaveBeenCalledWith('email', 'jane.doe@example.org');
    expect(text('mat-label')).toBe('Kode fra mail');
  });

  it('sms_Pending_ShowsCodeFieldAtOnce_AndSendIgen', () => {
    const {text, q} = setup({channel: 'sms', value: '+4512345678', pending: true});
    expect(q('#contact-sms-code')).not.toBeNull();
    expect(text('#contact-sms-confirm')).toBe('Bekræft');
    expect(text('#contact-sms-sent')).toBe('Koden er sendt til +45 12 34 56 78. Den gælder i 24 timer.');
    expect(text('#contact-sms-resend')).toBe('Send igen');
  });

  it('sms_NotPending_KeepsSendKode_AndNoCodeField', () => {
    const {text, q} = setup({channel: 'sms', value: '+4512345678', pending: false});
    expect(text('#contact-sms-send')).toBe('Send kode');
    expect(q('#contact-sms-code')).toBeNull();
  });

  it('sms_Pending_Confirm_UsesThePendingNumber', () => {
    const {type, click, confirm} = setup({channel: 'sms', value: '12345678', pending: true});
    type('#contact-sms-code', '482913');
    click('#contact-sms-confirm');
    expect(confirm).toHaveBeenCalledWith('sms', '+4512345678', '482913');
  });

  it('sms_Pending_Cancel_ShowsTheFieldWithSendIgen', () => {
    const {text, click, q} = setup({channel: 'sms', value: '+4512345678', pending: true});
    click('#contact-sms-cancel');
    expect(q('#contact-sms-code')).toBeNull();
    expect(text('#contact-sms-send')).toBe('Send igen');
  });

  it('email_Pending_ShowsCodeFieldAtOnce_AndSendIgen', () => {
    const {text, q} = setup({channel: 'email', value: 'jane.doe@example.org', pending: true});
    expect(q('#contact-email-code')).not.toBeNull();
    expect(text('#contact-email-sent')).toBe('Koden er sendt til jane.doe@example.org. Den gælder i 24 timer.');
    expect(text('#contact-email-resend')).toBe('Send igen');
  });

  it('email_Confirmed_ShowsTheCheck_AndNoSendButton', () => {
    const {text, q} = setup({channel: 'email', value: 'jane.doe@example.org', isConfirmed: true});
    expect(text('#contact-email-confirmed')).toBe('Bekræftet');
    expect(q('#contact-email-send')).toBeNull();
    expect(q('#contact-sms-change')).toBeNull();
  });

  it('refusals_AreTheDanishTexts', () => {
    setup({channel: 'sms'});
    const translate = TestBed.inject(TranslateService);
    const t = (r: ReturnType<typeof contactRefusalText>) => translate.instant(r.key, r.params);
    expect(t(contactRefusalText('ContactTooSoon', 30))).toBe('Vent 30 s, før du sender igen.');
    expect(t(contactRefusalText('ContactLimit'))).toBe('Du har bedt om for mange koder. Prøv igen i morgen.');
    expect(t(contactRefusalText('ContactCodeWrong', null, 2))).toBe('Forkert kode. Du har 2 forsøg tilbage.');
    expect(t(contactRefusalText('ContactCodeExpired'))).toBe('Koden er udløbet. Bed om en ny.');
    expect(t(contactRefusalText('ContactPhoneInUse'))).toBe('Nummeret er allerede bekræftet på en anden bruger');
    expect(t(contactRefusalText('ContactDisabled'))).toBe('Bekræftelse er ikke slået til endnu.');
    expect(t(contactRefusalText('ContactInvalidTarget'))).toBe('Nummeret eller adressen er ikke gyldig.');
    for (const other of ['ContactSendFailed', 'ContactNotLinked', null]) {
      expect(t(contactRefusalText(other))).toBe('Det lykkedes ikke. Prøv igen senere.');
    }
  });
});
