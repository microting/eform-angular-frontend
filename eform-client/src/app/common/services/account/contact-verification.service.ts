import {Injectable, inject} from '@angular/core';
import {Observable} from 'rxjs';
import {OperationDataResult} from 'src/app/common/models';
import {ApiBaseService} from 'src/app/common/services/apiBase.service';

/** `sms` confirms the phone number, `email` the user's own e-mail. */
export type ContactChannel = 'sms' | 'email';

/** GET api/account/contact/status. `available` false: no my.microting.com account, or Local mode. */
export interface ContactStatusModel {
  available: boolean;
  phone: string | null;
  phoneConfirmed: boolean;
  email: string | null;
  emailConfirmed: boolean;
  /** An unconfirmed number with a code still open (the portal sent it when the value was saved). */
  smsPending?: boolean;
  emailPending?: boolean;
  /** The account's login methods, lower case: `password`, `google`, `microsoft`, `facebook`, `apple`. */
  methods: string[];
  /** The providers switched on at my.microting.com; empty when unknown or the tenant is not in Central mode yet. */
  enabledProviders: string[];
}

export interface ContactSendResultModel {
  sent: boolean;
  resendInSeconds?: number | null;
}

export interface ContactConfirmResultModel {
  confirmed: boolean;
  triesLeft?: number | null;
}

export const ContactVerificationMethods = {
  Status: 'api/account/contact/status',
  SendCode: 'api/account/contact/send-code',
  Confirm: 'api/account/contact/confirm',
};

/**
 * The signed-in user's own phone and e-mail confirmation (through my.microting.com). A refusal comes back as
 * `success: false` with the portal's reason as `message`; no toast, the page shows it next to the field.
 */
@Injectable({providedIn: 'root'})
export class ContactVerificationService {
  private apiBaseService = inject(ApiBaseService);

  getStatus(): Observable<OperationDataResult<ContactStatusModel>> {
    return this.apiBaseService.getNoToast<ContactStatusModel>(ContactVerificationMethods.Status);
  }

  sendCode(channel: ContactChannel, target: string): Observable<OperationDataResult<ContactSendResultModel>> {
    return this.apiBaseService.postNoToast(ContactVerificationMethods.SendCode, {channel, target});
  }

  confirm(channel: ContactChannel, target: string, code: string)
    : Observable<OperationDataResult<ContactConfirmResultModel>> {
    return this.apiBaseService.postNoToast(ContactVerificationMethods.Confirm, {channel, target, code});
  }
}
