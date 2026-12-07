import {TestBed} from '@angular/core/testing';
import {NO_ERRORS_SCHEMA} from '@angular/core';
import {Store} from '@ngrx/store';
import {TranslateModule} from '@ngx-translate/core';
import {of} from 'rxjs';
import {describe, expect, it, vi} from 'vitest';
import {updateThemeMode} from 'src/app/state';
import {AuthStateService} from 'src/app/common/store';
import {GoogleAuthService, LocaleService, UserSettingsService} from 'src/app/common/services/auth';
import {AppSettingsStateService} from 'src/app/modules/application-settings/components/store';
import {EformNewSubheaderComponent} from 'src/app/common/modules/eform-shared/components/eform-new-subheader/eform-new-subheader.component';
import {ContactVerificationService} from 'src/app/common/services/account/contact-verification.service';
import {ProfileSettingsComponent} from './profile-settings.component';

const contactStatus = (overrides: Record<string, unknown> = {}) => ({
  available: true,
  phone: '+4512345678',
  phoneConfirmed: false,
  email: 'jane.doe@example.org',
  emailConfirmed: false,
  methods: ['password'],
  enabledProviders: ['apple'],
  ...overrides,
});

describe('ProfileSettingsComponent', () => {
  const setup = (themeMode: string | undefined, status: any = {success: true, model: {available: false, methods: []}}) => {
    const getStatus = vi.fn(() => of(status));
    const dispatch = vi.fn();
    const model = {locale: 'en-US', formats: 'en-US', timeZone: 'UTC', darkTheme: true, themeMode, languageId: 1};
    const updateUserSettings = vi.fn((m: any) => {
      sent = m;
      return of({success: true});
    });
    let sent: any;
    const getUserSettings = vi.fn(() => of({model: {...model, ...(sent ? {themeMode: sent.themeMode} : {})}}));
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        {provide: Store, useValue: {select: () => of(true), dispatch}},
        {provide: AuthStateService, useValue: {}},
        {provide: GoogleAuthService, useValue: {getGoogleAuthenticatorInformation: () => of({model: {}})}},
        {provide: LocaleService, useValue: {}},
        {provide: ContactVerificationService, useValue: {getStatus, sendCode: vi.fn(), confirm: vi.fn()}},
        {provide: UserSettingsService, useValue: {getUserSettings, updateUserSettings}},
        {
          provide: AppSettingsStateService,
          useValue: {getLanguages: () => of({success: true, model: {languages: []}})},
        },
      ],
    }).overrideComponent(ProfileSettingsComponent, {
      remove: {imports: [EformNewSubheaderComponent]},
      add: {schemas: [NO_ERRORS_SCHEMA]},
    });
    const fixture = TestBed.createComponent(ProfileSettingsComponent);
    const component = fixture.componentInstance;
    vi.spyOn(component as any, 'getTimeZones').mockImplementation(() => {});
    vi.spyOn(component as any, 'getGoogleAuthenticatorInfo').mockImplementation(() => {});
    fixture.detectChanges();
    return {fixture, component, updateUserSettings, dispatch, getStatus};
  };

  it('patches_TheControl_FromTheLoadedSettings', () => {
    const {component} = setup('light');
    expect(component.profileForm.value.themeMode).toBe('light');
  });

  it('save_SendsTheSelectedMode', () => {
    const {component, updateUserSettings} = setup('system');
    component.profileForm.patchValue({themeMode: 'dark'});
    component.updateUserProfileSettings();
    expect((updateUserSettings.mock.calls[0] as any[])[0].themeMode).toBe('dark');
  });

  it('save_DoesNotSendDarkTheme', () => {
    const {component, updateUserSettings} = setup('dark');
    // the loaded darkTheme (true) must reach the server untouched, not recomputed from the form
    component.profileForm.patchValue({themeMode: 'light'});
    component.updateUserProfileSettings();
    expect((updateUserSettings.mock.calls[0] as any[])[0].darkTheme).toBe(true);
  });

  it('shows_ThreeOptions_InOrder_AsSegmentedRadiogroup', () => {
    const {fixture} = setup('system');
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('mat-button-toggle-group')).toBeNull();
    expect(root.querySelector('.segmented[role="radiogroup"]')).not.toBeNull();
    const options = Array.from(root.querySelectorAll('.segmented-option[role="radio"]'));
    expect(options.map((o) => o.id)).toEqual(['themeModeSystem', 'themeModeLight', 'themeModeDark']);
    expect(options.map((o) => o.textContent!.trim())).toEqual(['Follow system', 'Light', 'Dark']);
    expect(options.map((o) => o.getAttribute('aria-checked'))).toEqual(['true', 'false', 'false']);
    expect(options.map((o) => o.getAttribute('tabindex'))).toEqual(['0', '-1', '-1']);
  });

  it('clickingAnOption_SetsTheFormValue', () => {
    const {fixture, component} = setup('system');
    const root = fixture.nativeElement as HTMLElement;
    (root.querySelector('#themeModeDark') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(component.profileForm.value.themeMode).toBe('dark');
    expect(component.profileForm.get('themeMode')!.dirty).toBe(true);
    expect(root.querySelector('#themeModeDark')!.classList.contains('active')).toBe(true);
  });

  it('clickingTheSelectedOption_DoesNotMarkTheFormDirty', () => {
    const {fixture, component} = setup('system');
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('#themeModeSystem')!.click();
    fixture.detectChanges();
    expect(component.profileForm.get('themeMode')!.dirty).toBe(false);
  });

  it('arrowKeys_MoveTheSelection', () => {
    const {fixture, component} = setup('system');
    const root = fixture.nativeElement as HTMLElement;
    const key = (id: string, k: string) => {
      root.querySelector(id)!.dispatchEvent(new KeyboardEvent('keydown', {key: k, bubbles: true}));
      fixture.detectChanges();
    };
    key('#themeModeSystem', 'ArrowRight');
    expect(component.profileForm.value.themeMode).toBe('light');
    key('#themeModeLight', 'End');
    expect(component.profileForm.value.themeMode).toBe('dark');
    key('#themeModeDark', 'ArrowRight');
    expect(component.profileForm.value.themeMode).toBe('system');
    key('#themeModeSystem', 'ArrowLeft');
    expect(component.profileForm.value.themeMode).toBe('dark');
  });

  it('save_DispatchesTheSavedMode', () => {
    const {component, dispatch} = setup('system');
    component.profileForm.patchValue({themeMode: 'dark'});
    component.updateUserProfileSettings();
    expect(dispatch).toHaveBeenCalledWith(updateThemeMode('dark'));
  });

  it('changingTheControl_WithoutSaving_DispatchesNoThemeMode', () => {
    const {fixture, component, dispatch} = setup('system');
    const toggle = (fixture.nativeElement as HTMLElement).querySelector(
      '#themeModeDark'
    ) as HTMLButtonElement;
    toggle.click();
    component.profileForm.patchValue({themeMode: 'light'});
    fixture.detectChanges();
    expect(component.profileForm.value.themeMode).toBe('light');
    const themeCalls = dispatch.mock.calls.filter(
      (c: any[]) => c[0]?.type === updateThemeMode('system').type
    );
    expect(themeCalls).toEqual([]);
  });

  it('absentThemeMode_FromAnOlderHost_SelectsFollowSystem', () => {
    const {component} = setup(undefined);
    expect(component.profileForm.value.themeMode).toBe('system');
  });

  describe('contact sections', () => {
    const sections = ['#contactPhoneSection', '#contactEmailSection', '#loginMethodsSection'];
    const present = (fixture: any) =>
      sections.filter((sel) => (fixture.nativeElement as HTMLElement).querySelector(sel) !== null);

    it('hidden_WhenNotAvailable', () => {
      const {fixture, getStatus} = setup('system');
      fixture.detectChanges();
      expect(getStatus).toHaveBeenCalledTimes(1);
      expect(present(fixture)).toEqual([]);
    });

    it('hidden_WhenTheStatusFails', () => {
      const {fixture} = setup('system', {success: false, message: 'CentralStatusUnavailable', model: {available: false}});
      fixture.detectChanges();
      expect(present(fixture)).toEqual([]);
    });

    it('shown_WhenAvailable', () => {
      const {fixture} = setup('system', {success: true, model: contactStatus()});
      fixture.detectChanges();
      expect(present(fixture)).toEqual(sections);
    });

    it('loginMethods_Hidden_WhenNoProviderIsEnabledOrConnected', () => {
      const {fixture} = setup('system', {success: true, model: contactStatus({enabledProviders: []})});
      fixture.detectChanges();
      expect(present(fixture)).toEqual(['#contactPhoneSection', '#contactEmailSection']);
    });

    it('loginMethods_Shown_ForAConnectedProvider_EvenWhenNoneIsEnabled', () => {
      const {fixture} = setup('system', {success: true, model: contactStatus({enabledProviders: [], methods: ['password', 'google']})});
      fixture.detectChanges();
      expect(present(fixture)).toEqual(sections);
    });

    it('confirm_ReloadsTheStatus', () => {
      const {fixture, component, getStatus} = setup('system', {success: true, model: contactStatus()});
      fixture.detectChanges();
      getStatus.mockReturnValue(of({success: true, model: contactStatus({phoneConfirmed: true})}));
      component.loadContactStatus();
      expect(getStatus).toHaveBeenCalledTimes(2);
      expect(component.contactStatus!.phoneConfirmed).toBe(true);
    });

    it('aFailedReload_KeepsTheSections', () => {
      const {fixture, component, getStatus} = setup('system', {success: true, model: contactStatus()});
      fixture.detectChanges();
      getStatus.mockReturnValue(of({success: false, message: 'CentralStatusUnavailable', model: {available: false}}));
      component.loadContactStatus();
      fixture.detectChanges();
      expect(present(fixture)).toEqual(sections);
    });

    it('unconfirmedEmail_DoesNotBlockSave', () => {
      const {fixture, updateUserSettings} = setup('system', {success: true, model: contactStatus({emailConfirmed: false})});
      fixture.detectChanges();
      const save = (fixture.nativeElement as HTMLElement).querySelector('#ProfileSettingsSaveBtn') as HTMLButtonElement;
      expect(save.disabled).toBe(false);
      save.click();
      expect(updateUserSettings).toHaveBeenCalledTimes(1);
    });
  });
});
