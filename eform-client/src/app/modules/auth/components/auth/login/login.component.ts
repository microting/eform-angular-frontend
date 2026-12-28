import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { AbstractControl, FormBuilder, FormControl, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import {ActivatedRoute, Router, RouterLink} from '@angular/router';
import {
  GoogleAuthenticatorModel,
  LoginRequestModel,
} from 'src/app/common/models';
import {AuthStateService} from 'src/app/common/store';
import {filter, finalize, withLatestFrom} from 'rxjs/operators';
import {AutoUnsubscribe} from 'ngx-auto-unsubscribe';
import {Subscription, take} from 'rxjs';
import {TitleService, GoogleAuthService, AppSettingsService} from 'src/app/common/services';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import {Store} from '@ngrx/store';
import {selectAuthIsAuth} from 'src/app/state';
import {applicationLanguages} from "src/app/common/const";
import { NgIf } from '@angular/common';
import { MatIcon } from '@angular/material/icon';
import {tenantCustomerNo} from '../../../delegated-state';
import {TwoFactorHandoverService} from '../../../two-factor-handover.service';

@AutoUnsubscribe()
@Component({
    selector: 'app-login',
    templateUrl: './login.component.html',
    imports: [ReactiveFormsModule, NgIf, RouterLink, TranslatePipe, MatIcon]
})
export class LoginComponent implements OnInit, OnDestroy {
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private googleAuthService = inject(GoogleAuthService);
  private authStateService = inject(AuthStateService);
  private titleService = inject(TitleService);
  private translateService = inject(TranslateService);
  private store = inject(Store);
  private fb = inject(FormBuilder);
  private settingsService = inject(AppSettingsService);
  private twoFactorHandover = inject(TwoFactorHandoverService);

  /** The tenant's SendGrid sends the reset mail; in Central mode my.microting.com does (linked users). */
  get showForgotPasswordLink(): boolean {
    const settings = this.settingsService.loginPageSettingsModel;
    return !!settings?.isSendGridExists || !!settings?.centralMode;
  }

  /**
   * The tenant is in Shadow or Central mode; `?local=1` (break-glass) shows the plain form.
   * Hidden on a custom domain too: without a customerNo in the hostname the portal round trip
   * cannot start (CentralStartComponent would only show its refusal).
   */
  get showCentralLogin(): boolean {
    return !this.localLogin && this.hasCustomerNo && !!this.settingsService.loginPageSettingsModel?.centralLogin;
  }

  /** This tenant's hostname carries a customerNo (`950.microting.com`), as the portal round trip needs. */
  private get hasCustomerNo(): boolean {
    return tenantCustomerNo(this.tenantHostname()) !== null;
  }

  /** Seam for tests. This tenant's own, server-controlled hostname. */
  protected tenantHostname(): string {
    return window.location.hostname;
  }

  formLogin: FormGroup;
  googleAuthenticatorModel: GoogleAuthenticatorModel = new GoogleAuthenticatorModel();

  showLoginForm = true;
  showAdminResetForm = false;
  error: string;
  isAuthAsyncSub$: Subscription;
  webRedirectSub$: Subscription;
  /** `?local=1`: the plain password form, never redirected (spec 8.7 break-glass). */
  localLogin = false;
  private isSubmitting = false;
  private selectIsAuth$ = this.store.select(selectAuthIsAuth);

  login() {
    this.authStateService.login(
      new LoginRequestModel(this.formLogin.getRawValue())
    );
  }

  submitLoginForm(): void {
    // Every request replaces a key that is being set up, so a second Enter must not send another.
    if (this.isSubmitting) {
      return;
    }
    this.isSubmitting = true;
    const loginRequestModel = new LoginRequestModel(
      this.formLogin.getRawValue()
    );
    this.googleAuthService
      .loginAndGetGoogleAuthKey(loginRequestModel)
      .pipe(finalize(() => this.isSubmitting = false))
      .subscribe((result) => {
        if (result.success) {
          // check if two factor is enabled
          if (result.model) {
            this.googleAuthenticatorModel = result.model;
            this.twoFactorHandover.put({
              loginData: loginRequestModel,
              googleAuthData: result.model,
            });
            this.router.navigate(['auth/google-authenticator']).then();
          } else {
            this.login();
          }
        }
      });
  }

  ngOnInit() {
    try {
      let userLocale: string = navigator.language || navigator.languages[0];
      this.authStateService.updateUserLocale(userLocale);
      if (userLocale.includes('-')) {
        userLocale = userLocale.split('-')[0];
      }
      const locale = applicationLanguages.find(x => x.locale.split('-')[0] === userLocale).locale;
      this.translateService.setDefaultLang(locale);
      this.translateService.use(locale);
    } catch (e) {
      console.error('Error in ngOnInit: ', e);
    }
    this.translateService.get('Login').pipe(take(1)).subscribe(translate => this.titleService.setTitle(translate));
    this.formLogin = this.fb.group({
      username: new FormControl('', Validators.required),
      password: new FormControl('', Validators.required),
    });
    this.isAuthAsyncSub$ = this.selectIsAuth$.pipe(filter((isAuth: boolean) => isAuth === true)).subscribe(() => {
      this.router.navigate(['/']).then();
    });
    this.localLogin = this.route.snapshot.queryParamMap.get('local') === '1';
    if (!this.localLogin && this.hasCustomerNo) {
      // WebRedirect: in Central mode the login page goes straight to my.microting.com.
      this.webRedirectSub$ = this.settingsService.loginPageSettingsLoaded$.pipe(
        take(1),
        withLatestFrom(this.selectIsAuth$),
        filter(([settings, isAuth]) => !!settings?.webRedirect && !isAuth),
      ).subscribe(() => {
        this.router.navigate(['/auth/central/start']).then();
      });
    }
  }

  ngOnDestroy(): void {
    this.webRedirectSub$?.unsubscribe();
  }
}
