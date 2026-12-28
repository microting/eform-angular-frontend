import {Injectable} from '@angular/core';
import {GoogleAuthenticatorModel, LoginRequestModel} from 'src/app/common/models/auth';

export interface TwoFactorHandover {
  loginData: LoginRequestModel;
  googleAuthData: GoogleAuthenticatorModel;
}

/**
 * Carries a login from the login form to the two-factor page. It holds the password, so it lives in
 * memory only: never in the address, the router state or browser storage, which all outlast the login.
 */
@Injectable({providedIn: 'root'})
export class TwoFactorHandoverService {
  private pending: TwoFactorHandover | null = null;

  put(handover: TwoFactorHandover): void {
    this.pending = handover;
  }

  /** The waiting login, once. Null when the page was reloaded or opened directly. */
  take(): TwoFactorHandover | null {
    const handover = this.pending;
    this.pending = null;
    return handover;
  }
}
