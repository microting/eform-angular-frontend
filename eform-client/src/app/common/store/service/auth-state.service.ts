import { Injectable, inject } from '@angular/core';
import {AppSettingsService, AuthService, LocaleService, UserSettingsService} from 'src/app/common/services';
import {AuthResponseModel, LoginRequestModel, OperationDataResult, UserClaimsModel, UserInfoModel,} from 'src/app/common/models';
import {BehaviorSubject, EMPTY, catchError, of, switchMap, take, zip} from 'rxjs';
import {ThemeMode} from 'src/app/common/services/theme-mode.service';
import {Router} from '@angular/router';
import {Locale} from 'date-fns';
import {applicationLanguages, customDaLocale} from 'src/app/common/const';
import {de, enUS, es, fr, it, nb, nl, pl, sv, uk, ptBR, pt, fi} from 'date-fns/locale';
import {MAT_DATE_LOCALE} from '@angular/material/core';
import {Store} from '@ngrx/store';
import {
  selectAuthIsAuth,
  selectConnectionStringExists, selectCurrentUserClaims,
  selectCurrentUserLocale
} from 'src/app/state/auth/auth.selector';
import {selectIsCmsEnabled} from 'src/app/state/cms';
import {TranslateService} from '@ngx-translate/core';
import {
  connectionStringExistCount,
  loadAuthFailure,
  loadAuthSuccess,
  logout, updateCurrentUserLocaleAndDarkTheme, updateDarkTheme, updateThemeMode,
  updateSideMenuOpened,
  updateUserInfo, updateUserLocale
} from 'src/app/state';
import {snakeToCamel} from 'src/app/common/helpers';
import {filter, tap} from 'rxjs/operators';
import {translates} from 'src/assets/i18n/translates';
import {Platform} from '@angular/cdk/platform';
import {
  centralSignedOutUrl,
  clearCentralLoginOrigin,
  markCentralLoginOrigin,
  takeCentralLoginOrigin,
} from 'src/app/modules/auth/central-state';

@Injectable({providedIn: 'root'})
export class AuthStateService {
  private platform = inject(Platform);
  private service = inject(AuthService);
  private translateService = inject(TranslateService);
  private localeService = inject(LocaleService);
  private router = inject(Router);
  private authStore = inject(Store);
  private userSettings = inject(UserSettingsService);
  settingsService = inject(AppSettingsService);
  private dateLocale = inject<BehaviorSubject<string | Locale | null>>(MAT_DATE_LOCALE);

  private isRefreshing = false;
  private leavingApp = false;
  // Locale code (LanguageCode), not the Languages DB id: ids are not stable across installs (#8141).
  private currentLocale = 'da';
  private claims: UserClaimsModel;
  private localeIsInited = false;
  private defaultLocale = applicationLanguages[1];
  platformInfo: string;

  constructor() {
    this.platformInfo = this.getPlatformInfo();
    this.selectCurrentUserLocale$.subscribe((locale) => this.currentLocale = locale);
    this.selectCurrentUserClaims$.subscribe((claims) => this.claims = claims);
    this.markCentralLogoutOnSessionStart();
  }

  isConnectionStringExistLoading = false;

  private selectIsAuth$ = this.authStore.select(selectAuthIsAuth);
  private selectConnectionStringExists$ = this.authStore.select(selectConnectionStringExists);
  private selectCurrentUserLocale$ = this.authStore.select(selectCurrentUserLocale);
  private selectCurrentUserClaims$ = this.authStore.select(selectCurrentUserClaims);

  login(loginInfo: LoginRequestModel) {
    this.service.login(loginInfo)
      .pipe(
        filter(x => !!x),
        tap((response) => this.completeLogin(response)),
        take(1),
      )
      .subscribe();
  }

  /**
   * Stores an issued token and finishes the sign-in (user settings, claims, redirect).
   * Shared by the password login and the delegated (portal-federated) sign-in.
   */
  completeLogin(response: AuthResponseModel) {
    // Any login starts unmarked; CentralComponent marks its own after this returns.
    clearCentralLoginOrigin();
    this.leavingApp = false;
    this.authStore.dispatch(loadAuthSuccess({
        token: {
          accessToken: response.accessToken,
          tokenType: response.tokenType,
          expiresIn: response.expiresIn,
          role: response.role
        },
        currentUser: {
          firstName: response.firstName,
          lastName: response.lastName,
          userName: response.userName,
          id: response.id,
          isFirstUser: response.isFirstUser,
          avatarUrl: response.avatarUrl,
        },
        count: 2
      })
    );
    this.authStore.dispatch(updateSideMenuOpened({sideMenuIsOpened: !this.isMobilePlatform()}));
    this.selectIsAuth$.pipe( // run after update auth info in store
      filter(x => x === true),
      take(1),
      tap(() => {
        zip(this.userSettings.getUserSettings(), this.service.obtainUserClaims())
          .pipe(
            take(1),
            tap(([userSettings, userClaims]) => {
              if (userClaims === null) {
                this.logout();
              } else {
                this.authStore.dispatch(updateUserInfo({userSettings: userSettings, userClaims: userClaims}));
                this.translateService.use(userSettings.model.locale);
                this.localeService.initCookies(userSettings.model.locale);
                if (userSettings.model.loginRedirectUrl != null) {
                  this.router
                    .navigate([
                      `/${userSettings.model.loginRedirectUrl}`,
                    ]).then();
                } else {
                  this.router
                    .navigate(['/']).then();
                }
              }
            }),
          )
          .subscribe();
      }),
    ).subscribe();
  }

  /**
   * Central tenant + a user with a my.microting.com account: mark the session so logout() ends on the portal,
   * however the user signed in. Asked once each time the session becomes authenticated: a login
   * (completeLogin's loadAuthSuccess, after it cleared any previous mark) and a reload with a stored token
   * (AuthSyncStorageService's loadAuthState) both flip isAuth to true; token refreshes and navigation do not.
   * A false answer or an error never clears a mark (a login through the portal button stays marked), and a
   * logout while the request is in flight cancels it, so a late answer cannot mark the signed-out browser.
   */
  private markCentralLogoutOnSessionStart() {
    // store.select already drops repeated values, so only a change of isAuth reaches switchMap.
    this.selectIsAuth$.pipe(
      switchMap((isAuth) => isAuth
        ? this.userSettings.getCentralLogout().pipe(catchError(() => EMPTY))
        : EMPTY),
    ).subscribe((result) => {
      if (result?.success && result.model === true) {
        markCentralLoginOrigin();
      }
    });
  }

  initLocale() {
    if (!this.localeIsInited) {
      this.localeIsInited = true;
      const arrayTranslate = Object.keys(translates);
      this.translateService.addLangs(arrayTranslate);
      arrayTranslate.forEach(translateName => {
        this.translateService.setTranslation(translateName, translates[translateName], true);
      })
      this.translateService.setDefaultLang(this.defaultLocale.locale);
      const enLocale = applicationLanguages[1].locale;
      this.updateUserLocale(enLocale);
      this.translateService.use(enLocale);
      this.selectCurrentUserLocale$
        .pipe(filter(x => !!x))
        .subscribe(x => {
          this.translateService.use(x);
          this.setLocale();
          //this.updateCookies(x);
        });
    }
  }

  refreshToken() {
    return this.service.refreshToken().pipe(
      tap((auth: OperationDataResult<AuthResponseModel>) => (this.authStore.dispatch(loadAuthSuccess({
        token: {
          accessToken: auth.model.accessToken,
          tokenType: auth.model.tokenType,
          role: auth.model.role,
          expiresIn: auth.model.expiresIn,
        },
        currentUser: {
          id: auth.model.id,
          userName: auth.model.userName,
          firstName: auth.model.firstName,
          lastName: auth.model.lastName,
          isFirstUser: auth.model.isFirstUser,
          avatarUrl: auth.model.avatarUrl,
        },
        count: 2,
      })))),
      switchMap((response) => {
        if (response && response.success && response.model) {
          zip(this.userSettings.getUserSettings(), this.service.obtainUserClaims())
            .pipe(take(1))
            .subscribe(([userSettings, userClaims]) => {
              this.authStore.dispatch(updateUserInfo({userSettings: userSettings, userClaims: userClaims}));
              this.isRefreshing = false;
            });
          return of(response);
        } else {
          this.logout();
          this.isRefreshing = false;
          return of(null);
        }
      }),
      catchError((error: any) => {
        this.logout();
        this.isRefreshing = false;
        return of(loadAuthFailure(error));
      }),
    );
  }

  /**
   * Returns true when the browser is leaving for the portal; later calls still clear the store but
   * neither navigate inside the app nor redirect again, so nothing cancels the page load.
   */
  logout(): boolean {
    if (this.leavingApp) {
      // Still clear the session in case the page stays; no navigation, no second redirect.
      this.authStore.dispatch(logout());
      return true;
    }
    // Read and cleared first, so a second logout() (or another tab) cannot redirect again.
    const fromCentralLogin = takeCentralLoginOrigin();
    this.authStore.dispatch(logout());
    let userLocale: string = this.defaultLocale.locale;
    try {
      userLocale = navigator.language || navigator.languages[0];
    } catch (e) {
      // console.error('Error in logout: ', e);
    }
    this.updateCurrentUserLocaleAndDarkTheme(userLocale, false); // update locale to default locale and theme
    this.updateThemeMode('system'); // the sign-in page follows the OS, not the previous user
    if (fromCentralLogin) {
      // Full page load to the portal, which ends its own session too (another origin, so not the Router).
      this.leavingApp = true;
      this.assignLocation(centralSignedOutUrl());
      return true;
    }
    this.authStore.select(selectIsCmsEnabled).pipe(take(1)).subscribe(isCmsEnabled => {
      this.router.navigate([isCmsEnabled ? '/landing' : '/auth']).then();
    });
    return false;
  }

  /** Seam for tests. */
  protected assignLocation(url: string): void {
    window.location.assign(url);
  }

  isConnectionStringExist() {
    console.debug('isConnectionStringExist called');
    if (!this.isConnectionStringExistLoading) {
      this.isConnectionStringExistLoading = true;
      this.settingsService.connectionStringExist().pipe(take(1)).subscribe(
        (result) => {
          if (!result || (result && !result.success)) {
            this.authStore.dispatch(connectionStringExistCount({count: 2, isConnectionStringExist: false}));
            this.isConnectionStringExistLoading = false;
          } else if (result && result.success) {
            this.authStore.dispatch(connectionStringExistCount({count: 2, isConnectionStringExist: true}));
            this.isConnectionStringExistLoading = false;
          }
        }
      );
    }
  }

  updateUserLocale(locale: string) {
    try {
      if (locale.includes('-')) {
        locale = locale.split('-')[0];
      }
      const languageId = applicationLanguages.find(x => x.locale.split('-')[0] === locale).id;
      this.authStore.dispatch(updateUserLocale({locale: locale, languageId: languageId}));
    } catch (e) {
      // console.error('Error in updateUserLocale: ', e);
      const languageId = applicationLanguages.find(x => x.locale === 'en-US').id;
      this.authStore.dispatch(updateUserLocale({locale: locale, languageId: languageId}));
    }
  }

  updateCurrentUserLocaleAndDarkTheme(locale: string, darkTheme: boolean) {
    try {
      if (locale.includes('-')) {
        locale = locale.split('-')[0];
      }
      const languageId = applicationLanguages.find(x => x.locale.split('-')[0] === locale).id;
      this.authStore.dispatch(updateCurrentUserLocaleAndDarkTheme({locale: locale, languageId: languageId, darkTheme: darkTheme}));
    } catch (e) {
      // console.error('Error in updateUserLocale: ', e);
      const languageId = applicationLanguages.find(x => x.locale === 'en-US').id;
      this.authStore.dispatch(updateCurrentUserLocaleAndDarkTheme({locale: locale, languageId: languageId, darkTheme: darkTheme}));
    }
  }

  updateDarkTheme(darkTheme: boolean) {
    this.authStore.dispatch(updateDarkTheme(darkTheme));
  }

  updateThemeMode(mode: ThemeMode) {
    this.authStore.dispatch(updateThemeMode(mode));
  }

  updateSideMenuOpened(opened: boolean) {
    this.authStore.dispatch(updateSideMenuOpened({sideMenuIsOpened: opened}));
  }

  checkClaim(claimName: string): boolean {
    const userClaims = this.claims;
    const normalizedClaimName = snakeToCamel(claimName);
    return (
      userClaims.hasOwnProperty(normalizedClaimName) &&
      userClaims[normalizedClaimName] === 'True'
    );
  }

  public setLocale() {
    this.dateLocale.next(this.dateFnsLocale);
  }

  // The store holds either the full code from user settings ('de-DE') or the
  // region-less one set by updateUserLocale ('de'); resolve both to an application locale,
  // falling back to the language prefix for regional codes we do not ship ('de-AT').
  private get applicationLocale(): string {
    const locale = this.currentLocale;
    if (!locale || applicationLanguages.some(x => x.locale === locale)) {
      return locale;
    }
    const language = locale.split('-')[0];
    return applicationLanguages.find(x => x.locale.split('-')[0] === language)?.locale ?? locale;
  }

  get dateFnsLocale(): Locale {
    switch (this.applicationLocale) {
      case 'da': {
        return customDaLocale;
      }
      case 'en-US': {
        return enUS;
      }
      case 'de-DE': {
        return de;
      }
      case 'uk-UA': {
        return uk;
      }
      case 'pl-PL': {
        return pl;
      }
      case 'no-NO': {
        return nb; // it's (Bokmål) maybe need nn (Nynorsk)
      }
      case 'sv-SE': {
        return sv;
      }
      case 'es-ES': {
        return es;
      }
      case 'fr-FR': {
        return fr;
      }
      case 'it-IT': {
        return it;
      }
      case 'nl-NL': {
        return nl;
      }
      case 'pt-BR': {
        return ptBR;
      }
      case 'pt-PT': {
        return pt;
      }
      case 'fi-FI': {
        return fi;
      }
      default: {
        return enUS;
      }
    }
  }

  getPlatformInfo(): string {
    if (this.platform.ANDROID) {
      return 'Android';
    } else if (this.platform.IOS) {
      return 'iOS';
    } else if (this.platform.isBrowser) {
      return this.getDesktopPlatform();
    } else {
      return 'Unknown platform';
    }
  }

  private getDesktopPlatform(): string {
    const userAgent = window.navigator.userAgent;
    if (userAgent.includes('Win')) {
      return 'Windows';
    } else if (userAgent.includes('Mac')) {
      return 'macOS';
    } else if (userAgent.includes('Linux')) {
      return 'Linux';
    } else {
      return 'Unknown desktop platform';
    }
  }

  private isMobilePlatform(): boolean {
    return this.platform.ANDROID || this.platform.IOS;
  }
}
