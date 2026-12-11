import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import {Title} from '@angular/platform-browser';
import {AuthService, TitleService, UserSettingsService} from 'src/app/common/services';
import { Router, RouterOutlet } from '@angular/router';
import {Store} from '@ngrx/store';
import {take, zip, debounceTime} from 'rxjs';
import {
  selectAuthIsAuth,
  AuthSyncStorageService,
  updateUserInfo,
} from 'src/app/state';
import {loadCmsConfig} from 'src/app/state/cms';
import {AuthStateService} from 'src/app/common/store';
import {TranslateService} from '@ngx-translate/core';
import { SpinnerComponent } from './eform-spinner/spinner.component';
import {MatPaginatorShowAllService} from 'src/app/common/modules/eform-shared/components/eform-pagination/mat_paginator_show_all.service';

/** Pages a signed-out visitor may stay on: password restoration, and anonymous plugin pages under /p
 * (signup, invitation links). Anything else sends a signed-out visitor to /auth or /landing. */
export function staysOpenWhenSignedOut(url: string): boolean {
  const path = (url ?? '').split(/[?#]/)[0];
  return path.includes('restore-password') || path === '/p' || path.startsWith('/p/');
}

@Component({
    selector: 'app-root',
    templateUrl: './app.component.html',
    imports: [SpinnerComponent, RouterOutlet]
})
export class AppComponent implements OnInit, OnDestroy {
  private router = inject(Router);
  private authStore = inject(Store);
  private userSettings = inject(UserSettingsService);
  authStateService = inject(AuthStateService);
  private service = inject(AuthService);
  private translateService = inject(TranslateService);
  private ngTitle = inject(Title);
  private titleService = inject(TitleService);
  private authSyncStorageService = inject(AuthSyncStorageService);
  private paginatorShowAllService = inject(MatPaginatorShowAllService);

  public selectIsAuth$ = this.authStore.select(selectAuthIsAuth);

  ngOnInit(): void {
    this.authSyncStorageService.init();
    this.paginatorShowAllService.start();
    this.authStore.dispatch(loadCmsConfig());
    this.selectIsAuth$.pipe(debounceTime(1000), take(1)).subscribe((isAuth) => {
      if (isAuth) {
        zip(this.userSettings.getUserSettings(), this.service.obtainUserClaims())
          .pipe(take(1))
          .subscribe(([userSettings, userClaims]) => {
            if (userClaims === null) {
              this.authStateService.logout();
            } else {
              console.debug('AppComponent - ngOnInit - zip - userSettings', userSettings);
              console.debug('AppComponent - ngOnInit - zip - userClaims', userClaims);
              this.authStore.dispatch(updateUserInfo({userSettings: userSettings, userClaims: userClaims}))
              this.authStateService.setLocale();
              this.translateService.use(userSettings.model.locale);
            }
          });
      } else {
        if (!staysOpenWhenSignedOut(this.router.url)) {
          this.authStateService.logout();
        }
      }
    });
    this.subChangeTitle();
  }

  subChangeTitle() {
    console.debug('AppComponent - subChangeTitle');
    const defaultTitle = 'eForm Backend';
    this.titleService.title.subscribe(title => {
      if (title && title !== defaultTitle) {
        this.ngTitle.setTitle(`${title} - ${defaultTitle}`);
      } else {
        this.ngTitle.setTitle(defaultTitle);
      }
    });
  }

  ngOnDestroy(): void {
  }
}
