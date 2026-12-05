import {ChangeDetectorRef, Component, EventEmitter, Input, OnChanges, OnDestroy, Output, inject} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {MatFormField, MatLabel} from '@angular/material/form-field';
import {MatInput} from '@angular/material/input';
import {MatIcon} from '@angular/material/icon';
import {TranslatePipe} from '@ngx-translate/core';
import {Subscription, interval} from 'rxjs';
import {
  ContactChannel,
  ContactVerificationService,
} from 'src/app/common/services/account/contact-verification.service';

/** A refusal reason from the contact endpoints as a translation key with its parameters. */
export interface ContactRefusalText {
  key: string;
  params?: Record<string, unknown>;
}

/** Fallback wait when a send answers without a resend time: the portal's 1 send per 60 s per target. */
const DEFAULT_RESEND_SECONDS = 60;

export function contactRefusalText(
  reason: string | null | undefined,
  resendInSeconds?: number | null,
  triesLeft?: number | null,
): ContactRefusalText {
  switch (reason) {
    case 'ContactTooSoon':
      return {key: 'Wait {{seconds}} s before you send again.', params: {seconds: resendInSeconds ?? DEFAULT_RESEND_SECONDS}};
    case 'ContactLimit':
      return {key: 'You have asked for too many codes. Try again tomorrow.'};
    case 'ContactCodeWrong':
      return {key: 'Wrong code. You have {{tries}} tries left.', params: {tries: triesLeft ?? 0}};
    case 'ContactCodeExpired':
      return {key: 'The code has expired. Ask for a new one.'};
    case 'ContactPhoneInUse':
      return {key: 'The number is already confirmed on another user'};
    case 'ContactDisabled':
      return {key: 'SMS confirmation is not switched on yet.'};
    case 'ContactInvalidTarget':
      return {key: 'The number or address is not valid.'};
    default:
      return {key: 'That did not work. Try again later.'};
  }
}

/**
 * One contact confirmation, used twice on Profile settings: `sms` (the phone number, editable) and `email`
 * (the user's own e-mail, read only). Send a code → type it → Bekræftet. Sending never changes the stored
 * value; my.microting.com stores the number on a successful confirm and mirrors it back, so the page
 * reloads the status on `confirmed`.
 */
@Component({
  selector: 'app-contact-verification',
  templateUrl: './contact-verification.component.html',
  host: {class: 'contact-verification'},
  imports: [FormsModule, MatFormField, MatLabel, MatInput, MatIcon, TranslatePipe],
})
export class ContactVerificationComponent implements OnChanges, OnDestroy {
  private contactService = inject(ContactVerificationService);
  private cdr = inject(ChangeDetectorRef);

  @Input({required: true}) channel!: ContactChannel;
  /** The tenant's current value (phone or e-mail). */
  @Input() value: string | null = null;
  @Input() isConfirmed = false;
  @Output() confirmed = new EventEmitter<void>();

  /** The phone field (sms only). */
  target = '';
  code = '';
  /** Where the open code went; null while no code is sent. */
  sentTo: string | null = null;
  /** Set on a successful confirm, so the state holds until the reloaded status mirrors it. */
  confirmedTarget: string | null = null;
  editing = false;
  busy = false;
  resendIn = 0;
  error: ContactRefusalText | null = null;

  /** Translation keys with parameters; a `{{` inside a template literal would end the interpolation. */
  readonly keys = {
    resend: 'Resend in {{seconds}} s',
    sentTo: 'The code was sent to {{target}}. It is valid for 10 minutes.',
  };

  private countdown?: Subscription;

  get isSms(): boolean {
    return this.channel === 'sms';
  }

  get showConfirmed(): boolean {
    return !this.editing && this.sentTo === null && (this.confirmedTarget !== null || this.isConfirmed);
  }

  get shownValue(): string | null {
    return this.confirmedTarget ?? this.value;
  }

  ngOnChanges(): void {
    if (this.sentTo === null && !this.editing) {
      this.target = this.value ?? '';
    }
    if (this.isConfirmed && this.confirmedTarget === this.value) {
      this.confirmedTarget = null;
    }
  }

  ngOnDestroy(): void {
    this.countdown?.unsubscribe();
  }

  send(): void {
    const target = this.isSms ? this.target.trim() : this.value ?? '';
    if (!target || this.busy || this.resendIn > 0) {
      return;
    }
    this.busy = true;
    this.error = null;
    this.contactService.sendCode(this.channel, target).subscribe({
      next: (result) => {
        this.busy = false;
        if (result?.success) {
          this.sentTo = target;
          this.code = '';
          this.startCountdown(result.model?.resendInSeconds ?? DEFAULT_RESEND_SECONDS);
          return;
        }
        this.error = contactRefusalText(result?.message, result?.model?.resendInSeconds);
        if (result?.message === 'ContactTooSoon') {
          this.startCountdown(result.model?.resendInSeconds ?? DEFAULT_RESEND_SECONDS);
        }
      },
      error: () => {
        this.busy = false;
        this.error = contactRefusalText(null);
      },
    });
  }

  confirm(): void {
    const code = this.code.trim();
    if (this.sentTo === null || !code || this.busy) {
      return;
    }
    const target = this.sentTo;
    this.busy = true;
    this.error = null;
    this.contactService.confirm(this.channel, target, code).subscribe({
      next: (result) => {
        this.busy = false;
        if (result?.success) {
          this.confirmedTarget = target;
          this.reset();
          this.stopCountdown();
          this.confirmed.emit();
          return;
        }
        this.error = contactRefusalText(result?.message, null, result?.model?.triesLeft);
      },
      error: () => {
        this.busy = false;
        this.error = contactRefusalText(null);
      },
    });
  }

  cancel(): void {
    this.reset();
    this.target = this.value ?? '';
  }

  changeNumber(): void {
    this.confirmedTarget = null;
    this.editing = true;
    this.error = null;
  }

  /** Back to the idle row. A running resend countdown keeps going: the portal's wait does too. */
  private reset(): void {
    this.sentTo = null;
    this.code = '';
    this.editing = false;
    this.error = null;
  }

  private startCountdown(seconds: number): void {
    this.stopCountdown();
    this.resendIn = Math.max(0, Math.ceil(seconds));
    if (this.resendIn === 0) {
      return;
    }
    this.countdown = interval(1000).subscribe(() => {
      this.resendIn = Math.max(0, this.resendIn - 1);
      if (this.resendIn === 0) {
        this.stopCountdown();
      }
      this.cdr.markForCheck();
    });
  }

  private stopCountdown(): void {
    this.countdown?.unsubscribe();
    this.countdown = undefined;
    this.resendIn = 0;
  }
}
