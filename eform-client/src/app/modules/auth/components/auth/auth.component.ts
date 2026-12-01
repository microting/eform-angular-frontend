import { Component, OnInit, inject } from '@angular/core';
import { EventType, NavigationEnd, Router, RouterOutlet, RouterLink } from '@angular/router';
import {LoginPageSettingsModel} from 'src/app/common/models';
import {AppSettingsService} from 'src/app/common/services';
import {GoogleAuthService} from 'src/app/common/services';
import {take} from 'rxjs';
import {filter} from 'rxjs/operators';
import { MatCard, MatCardHeader, MatCardContent } from '@angular/material/card';
import { NgIf } from '@angular/common';
import { TranslatePipe } from '@ngx-translate/core';

@Component({
    selector: 'app-auth',
    styleUrls: ['./auth.component.scss'],
    templateUrl: './auth.component.html',
    imports: [MatCard, MatCardHeader, NgIf, MatCardContent, RouterOutlet, RouterLink, TranslatePipe]
})
export class AuthComponent implements OnInit {
  private router = inject(Router);
  private googleAuthService = inject(GoogleAuthService);
  settingsService = inject(AppSettingsService);

  loginPageSettings: LoginPageSettingsModel = new LoginPageSettingsModel();
  loginImage: any;
  twoFactorForced = false;
  onForgotPasswordPage = false;

  constructor() {
    console.debug('AuthComponent - constructor');
  }

  ngOnInit() {
    console.debug('AuthComponent - ngOnInit');
    this.getInitialData();
    // Set the flag from the current URL on first load — NavigationEnd does not
    // fire for the initial navigation, so a direct hit on /auth/restore-password
    // would otherwise keep the login company header visible.
    this.updateForgotPasswordFlag();
    this.router.events
      .pipe(filter(x => x.type === EventType.NavigationEnd))
      .subscribe(() => this.updateForgotPasswordFlag());
  }

  private updateForgotPasswordFlag() {
    this.onForgotPasswordPage = this.router.url.includes('restore-password-confirmation') ||
      this.router.url.includes('restore-password');
  }

  getInitialData() {
    this.getSettings();
    this.getTwoFactorInfo();
  }

  /*checkConnectionString() {
    console.debug('checkConnectionString called');
    this.authService.isConnectionStringExistAsync.pipe(
      count((isConnectionStringExist, i) => {
        if (isConnectionStringExist === false && i < 1) {
        // if connection string not exist and trys < 2 -- try after 5 second.
          setTimeout(() => {
            this.isConnectionStringExist();
          }, 5000);
        } else if (isConnectionStringExist === false && i >= 1) {
        // if connection string not exist and trys >= 2 -- redirect to set connection string.
          this.router
            .navigate(['/application-settings/connection-string'])
            .then();
        } else { // else connection string exist
          this.getSettings();
          this.getTwoFactorInfo();
        }
        return true; // need for subs.
      })).subscribe();
    this.isConnectionStringExist();
  }

  isConnectionStringExist() {
    this.authService.isConnectionStringExist();
  }*/

  getSettings() {
    this.settingsService.getLoginPageSettings().pipe(take(1)).subscribe((data) => {
      if (data && data.success) {
        this.loginPageSettings = this.settingsService.loginPageSettingsModel =
          data.model;
        this.settingsService.loginPageSettingsLoaded$.next(data.model);
        if (
          this.loginPageSettings.imageLink &&
          this.loginPageSettings.imageLinkVisible
        ) {
          this.loginImage =
            'api/images/login-page-images?fileName=' +
            this.loginPageSettings.imageLink;
        } else if (!this.loginPageSettings.imageLink) {
          this.loginImage = '../../../assets/images/eform-phone.jpg';
        }
      }
    });
  }

  getTwoFactorInfo() {
    this.googleAuthService.twoFactorAuthInfo().pipe(take(1)).subscribe((data) => {
      this.twoFactorForced = data.model;
    });
  }
}
