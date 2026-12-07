import { Component, ElementRef, OnInit, QueryList, ViewChildren, inject } from '@angular/core';
import { FormBuilder, FormGroup, FormControl, ReactiveFormsModule } from '@angular/forms';
import { GoogleAuthInfoModel } from 'src/app/common/models/auth';
import { UserSettingsModel } from 'src/app/common/models/settings';
import {
  GoogleAuthService,
  LocaleService,
  UserSettingsService,
} from 'src/app/common/services/auth';
import { TimezonesModel } from 'src/app/common/models/common/timezones.model';
import { countries } from 'src/app/common/const/application-countries.const';
import { AuthStateService } from 'src/app/common/store';
import {tap} from 'rxjs/operators';
import {Subscription} from 'rxjs';
import {AppSettingsStateService} from 'src/app/modules/application-settings/components/store';
import {LanguagesModel} from 'src/app/common/models';
import {Store} from '@ngrx/store';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import {
  loadAppMenu,
  selectBearerToken,
  selectCurrentUserIsAdmin,
  updateCurrentUserLocaleAndDarkTheme,
  updateThemeMode
} from 'src/app/state';
import { ThemeMode } from 'src/app/common/services/theme-mode.service';
import { FileItem, FileUploader, FileUploaderOptions, FileUploadModule } from 'ng2-file-upload';
import {v4 as uuid} from 'uuid';
import * as R from 'ramda';
import { EformNewSubheaderComponent } from '../../../../../common/modules/eform-shared/components/eform-new-subheader/eform-new-subheader.component';
import { MatCard } from '@angular/material/card';
import { NgIf, NgFor, AsyncPipe } from '@angular/common';
import { MatIcon } from '@angular/material/icon';
import { MatTooltip } from '@angular/material/tooltip';
import { MatFormField, MatLabel } from '@angular/material/form-field';
import { MtxSelect } from '@ng-matero/extensions/select';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatButton } from '@angular/material/button';
import { AuthImagePipe } from 'src/app/common/pipes';
import {
  ContactStatusModel,
  ContactVerificationService,
} from 'src/app/common/services/account/contact-verification.service';
import { ContactVerificationComponent } from '../contact-verification/contact-verification.component';
import { LoginMethodsComponent, hasLoginMethodRows } from '../login-methods/login-methods.component';

@Component({
    selector: 'app-profile-settings',
    templateUrl: './profile-settings.component.html',
    styleUrls: ['./profile-settings.component.scss'],
    imports: [
      EformNewSubheaderComponent, ReactiveFormsModule, MatCard, NgIf, NgFor, MatIcon, FileUploadModule, MatTooltip,
      MatFormField, MatLabel, MtxSelect, MatCheckbox, MatButton, AsyncPipe, AuthImagePipe, TranslatePipe,
      ContactVerificationComponent, LoginMethodsComponent,
    ]
})
export class ProfileSettingsComponent implements OnInit {
  private fb = inject(FormBuilder);
  authStateService = inject(AuthStateService);
  private authStore = inject(Store);
  private googleAuthService = inject(GoogleAuthService);
  private localeService = inject(LocaleService);
  private translateService = inject(TranslateService);
  private userSettingsService = inject(UserSettingsService);
  private store = inject(Store);
  private userSettings = inject(UserSettingsService);
  private appSettingsStateService = inject(AppSettingsStateService);
  private contactVerificationService = inject(ContactVerificationService);

  profilePictureUploader: FileUploader = new FileUploader({
    url: '/api/account/profile-picture-upload',
  });

  userSettingsModel: UserSettingsModel = new UserSettingsModel();
  /** Phone, e-mail and Login-metoder; the sections stay hidden unless `available` (a my.microting.com account). */
  contactStatus: ContactStatusModel | null = null;
  /** Login-metoder shows only with a connected provider or one switched on at my.microting.com. */
  get showLoginMethods(): boolean {
    return !!this.contactStatus && hasLoginMethodRows(this.contactStatus.methods, this.contactStatus.enabledProviders);
  }
  googleAuthInfoModel: GoogleAuthInfoModel = new GoogleAuthInfoModel();
  timeZones: TimezonesModel = new TimezonesModel();
  getLanguagesSub$: Subscription;
  appLanguages: LanguagesModel = new LanguagesModel();
  activeLanguages: Array<any> = [];
  public selectCurrentUserIsAdmin$ = this.authStore.select(selectCurrentUserIsAdmin);
  private selectBearerToken$ = this.authStore.select(selectBearerToken);

  readonly themeModes: {id: string; value: ThemeMode; label: string}[] = [
    {id: 'themeModeSystem', value: 'system', label: 'Follow system'},
    {id: 'themeModeLight', value: 'light', label: 'Light'},
    {id: 'themeModeDark', value: 'dark', label: 'Dark'},
  ];
  @ViewChildren('themeOption') themeOptions?: QueryList<ElementRef<HTMLButtonElement>>;

  profileForm: FormGroup = this.fb.group({
    locale: new FormControl(''),
    formats: new FormControl(''),
    timeZone: new FormControl(''),
    themeMode: new FormControl('system'),
    isTwoFactorEnabled: new FormControl(false),
  });

  onThemeModeChange(mode: ThemeMode): void {
    const control = this.profileForm.get('themeMode');
    if (!control || control.value === mode) {
      return;
    }
    control.setValue(mode);
    control.markAsDirty();
  }

  /** Radiogroup keys: Right/Down next, Left/Up previous (wrapping), Home/End first/last; focus follows. */
  onThemeModeKeydown(event: KeyboardEvent, index: number): void {
    const count = this.themeModes.length;
    let next: number;
    switch (event.key) {
      case 'ArrowRight':
      case 'ArrowDown':
        next = (index + 1) % count;
        break;
      case 'ArrowLeft':
      case 'ArrowUp':
        next = (index - 1 + count) % count;
        break;
      case 'Home':
        next = 0;
        break;
      case 'End':
        next = count - 1;
        break;
      default:
        return;
    }
    event.preventDefault();
    this.onThemeModeChange(this.themeModes[next].value);
    this.themeOptions?.get(next)?.nativeElement.focus();
  }

  ngOnInit() {
    this.getEnabledLanguages();
    this.loadContactStatus();
    this.initializeUploaders();
    let token = '';
    this.selectBearerToken$.subscribe((bearerToken) => (token = bearerToken));
    const uploadOptionsLogin: FileUploaderOptions = {
      headers: [
        {
          name: 'Authorization',
          value: 'Bearer ' + token,
        }
      ],
      url: '/api/account/profile-picture-upload',
    };
    this.profilePictureUploader.setOptions(uploadOptionsLogin);
  }

  /**
   * Also after a confirm: my.microting.com stores the confirmed number and mirrors it back. A failed reload keeps
   * what is shown (nothing, on the first load).
   */
  loadContactStatus() {
    this.contactVerificationService.getStatus().subscribe({
      next: (result) => {
        if (result?.success) {
          this.contactStatus = result.model?.available ? result.model : null;
        }
      },
      // The HTTP error interceptor already reports it; the sections just stay as they are.
      error: () => undefined,
    });
  }

  getGoogleAuthenticatorInfo() {
    this.googleAuthService.getGoogleAuthenticatorInfo().subscribe((data) => {
      if (data && data.model) {
        this.googleAuthInfoModel = data.model;
      }
    });
  }

  getTimeZones() {
    this.googleAuthService.allTimeZones().subscribe((data) => {
      if (data && data.model) {
        this.timeZones = data.model;
      }
    });
  }

  getUserSettings() {
    this.userSettingsService.getUserSettings().subscribe((data) => {
      this.userSettingsModel = data.model;
    });
  }

  // isTwoFactorEnabledCheckBoxChanged(e) {
  //   if (e.target) {
  //     this.googleAuthInfoModel.isTwoFactorEnabled = e.target.checked;
  //   } else {
  //     return;
  //   }
  //   this.googleAuthService
  //     .updateGoogleAuthenticatorInfo(this.googleAuthInfoModel)
  //     .subscribe((data) => {
  //       if (data.success) {
  //         this.authStateService.logout();
  //       }
  //     });
  // }

  toggleTwoFactor(): void {
    const isEnabled = this.profileForm.get('isTwoFactorEnabled')?.value;
    this.googleAuthInfoModel.isTwoFactorEnabled = isEnabled;

    this.googleAuthService
      .updateGoogleAuthenticatorInfo(this.googleAuthInfoModel)
      .subscribe((data) => {
        if (data.success) {
          this.authStateService.logout();
        }
      });
  }

  deleteGoogleAuthenticatorInfo() {
    this.googleAuthService.deleteGoogleAuthenticatorInfo().subscribe((data) => {
      if (data && data.success) {
        this.googleAuthInfoModel.psk = null;
      }
    });
  }

  // deleteGoogleAuthenticatorInfo() {
  //   this.googleAuthService.deleteGoogleAuthenticatorInfo().subscribe((data) => {
  //     if (data && data.success) {
  //       this.googleAuthInfoModel.psk = null;
  //     }
  //   });
  // }

  // updateUserProfileSettings() {
  //
  //   if (this.profilePictureUploader.queue.length > 0) {
  //     this.profilePictureUploader.queue[0].upload();
  //   }
  //   this.userSettingsService
  //     .updateUserSettings(this.userSettingsModel)
  //     .subscribe((data) => {
  //       this.userSettings.getUserSettings().subscribe((data) => {
  //         this.userSettingsModel = data.model;
  //         this.store.dispatch(updateCurrentUserLocaleAndDarkTheme({
  //           darkTheme: this.userSettingsModel.darkTheme,
  //           locale: this.userSettingsModel.locale,
  //           languageId: this.userSettingsModel.languageId
  //         }));
  //         this.getUserSettings();
  //       });
  //       this.store.dispatch(loadAppMenu());
  //     });
  // }

  updateUserProfileSettings() {
    const formValue = this.profileForm.value;

    this.userSettingsModel.locale = formValue.locale;
    this.userSettingsModel.formats = formValue.formats;
    this.userSettingsModel.timeZone = formValue.timeZone;
    this.userSettingsModel.themeMode = formValue.themeMode;

    if (this.profilePictureUploader.queue.length > 0) {
      this.profilePictureUploader.queue[0].upload();
    }

    this.userSettingsService.updateUserSettings(this.userSettingsModel).subscribe((data) => {
      this.userSettings.getUserSettings().subscribe((data) => {
        this.userSettingsModel = data.model;
        this.store.dispatch(
          updateCurrentUserLocaleAndDarkTheme({
            darkTheme: this.userSettingsModel.darkTheme,
            locale: this.userSettingsModel.locale,
            languageId: this.userSettingsModel.languageId,
          })
        );
        this.store.dispatch(updateThemeMode((this.userSettingsModel.themeMode ?? 'system') as ThemeMode));
        this.getUserSettings();
      });
      this.store.dispatch(loadAppMenu());
    });
  }

  // getEnabledLanguages() {
  //   this.getLanguagesSub$ = this.appSettingsStateService.getLanguages()
  //     .pipe(tap(data => {
  //       if (data && data.success && data.model) {
  //         this.appLanguages = data.model;
  //         this.activeLanguages = this.appLanguages.languages.filter((x) => x.isActive);
  //         this.getTimeZones();
  //         this.getGoogleAuthenticatorInfo();
  //         this.getUserSettings();
  //       }
  //     }))
  //     .subscribe();
  // }

  getEnabledLanguages() {
    this.getLanguagesSub$ = this.appSettingsStateService.getLanguages()
      .pipe(
        tap((data) => {
          if (data && data.success && data.model) {
            this.appLanguages = data.model;
            this.activeLanguages = this.appLanguages.languages.filter((x) => x.isActive);
            this.getTimeZones();
            this.getGoogleAuthenticatorInfo();

            // Fetch user settings after languages are available
            this.userSettingsService.getUserSettings().subscribe((data) => {
              this.userSettingsModel = data.model;

              this.profileForm.patchValue({
                locale: this.userSettingsModel.locale,
                formats: this.userSettingsModel.formats,
                timeZone: this.userSettingsModel.timeZone,
                themeMode: this.userSettingsModel.themeMode ?? 'system',
                isTwoFactorEnabled: this.googleAuthInfoModel.isTwoFactorEnabled,
              });
            });
          }
        })
      )
      .subscribe();
  }


  get languages() {
    return this.appLanguages.languages.filter((x) => x.isActive);
  }

  get countries() {
    return countries;
  }

  initializeUploaders() {
    this.profilePictureUploader.onAfterAddingFile = (_) => {
      if (this.profilePictureUploader.queue.length > 1) {
        // save only last file
        this.profilePictureUploader.removeFromQueue(this.profilePictureUploader.queue[0]);
      }
    };
    this.profilePictureUploader.onAfterAddingAll = (files: FileItem[]) => {
      files.forEach((fileItem) => {
        fileItem.file.name = `${uuid()}.${R.last(fileItem.file.name.split('.'))}`; // uuid + file extension
        //this.adminSettingsModel.loginPageSettingsModel.imageLink = fileItem.file.name;
      });
    };
  }

  resetProfilePicture() {
    this.userSettingsService
      .deleteProfilePicture()
      .subscribe((data) => {
        this.userSettings.getUserSettings().subscribe((data) => {
          this.userSettingsModel = data.model;
          this.store.dispatch(updateCurrentUserLocaleAndDarkTheme({
            darkTheme: this.userSettingsModel.darkTheme,
            locale: this.userSettingsModel.locale,
            languageId: this.userSettingsModel.languageId
          }));
          this.getUserSettings();
        });
        this.store.dispatch(loadAppMenu());
      });
  }
}
