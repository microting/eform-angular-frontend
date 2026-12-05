import {TestBed} from '@angular/core/testing';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {NoopAnimationsModule} from '@angular/platform-browser/animations';
import {MatDialog} from '@angular/material/dialog';
import {Overlay} from '@angular/cdk/overlay';
import {Store} from '@ngrx/store';
import {of} from 'rxjs';
import {describe, expect, it, vi} from 'vitest';
import {da} from 'src/assets/i18n/da';
import {
  AdminService,
  AppSettingsService,
  GoogleAuthService,
  SecurityGroupsService,
} from 'src/app/common/services';
import {AppMenuStateService, AuthStateService} from 'src/app/common/store';
import {provideRouter} from '@angular/router';
import {selectCurrentUserIsAdmin, selectUsersPagination} from 'src/app/state';
import {UsersStateService} from '../store';
import {UsersPageComponent} from './users-page.component';

describe('UsersPageComponent contact marks', () => {
  const user = (id: number, email: string) => ({id, email, firstName: 'Jane', lastName: 'Doe', role: 'user'});
  const status = (tenantUserId: number, extra: object) => ({
    tenantUserId, accountId: 'a', lastLoginAt: null, twoFactorEnabled: false, locked: false, methods: ['password'],
    email: null, emailConfirmed: false, phone: null, phoneConfirmed: false, ...extra,
  });

  const render = async (statuses: object[]) => {
    const users = {total: 3, entities: [
      user(1, 'jane.doe@example.org'), user(2, 'john.roe@example.org'), user(3, 'ann.poe@example.org')]};
    TestBed.configureTestingModule({
      imports: [UsersPageComponent, TranslateModule.forRoot(), NoopAnimationsModule],
      providers: [
        {provide: Store, useValue: {select: (selector: unknown) => of(selector === selectCurrentUserIsAdmin ? true
          : selector === selectUsersPagination ? {pageSize: 100, pageIndex: 0, offset: 0, total: 3} : null)}},
        {provide: AdminService, useValue: {getCentralLoginStatus: () => of({success: true, model: statuses})}},
        {provide: AppSettingsService, useValue: {getLoginPageSettings: () => of({success: true, model: {centralLogin: true}})}},
        {provide: GoogleAuthService, useValue: {twoFactorAuthInfo: () => of({model: true})}},
        {provide: SecurityGroupsService, useValue: {getAllSecurityGroups: () => of({model: {total: 0, entities: []}})}},
        {provide: UsersStateService, useValue: {getAllUsers: () => of({model: users}), updatePagination: vi.fn()}},
        {provide: AuthStateService, useValue: {}},
        {provide: AppMenuStateService, useValue: {getTitleByUrl: () => null}},
        provideRouter([]),
        {provide: MatDialog, useValue: {}},
        {provide: Overlay, useValue: {}},
      ],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('da', da);
    translate.use('da');
    const fixture = TestBed.createComponent(UsersPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('shows a check labelled Bekræftet for a confirmed e-mail and a confirmed phone', async () => {
    const el = await render([status(1, {email: 'jane.doe@example.org', emailConfirmed: true, phone: '+4512345678', phoneConfirmed: true})]);
    expect(el.querySelector('#userAdministrationEmailMark-0')?.getAttribute('aria-label')).toBe('Bekræftet');
    expect(el.querySelector('#userAdministrationEmailMark-0 mat-icon')?.textContent?.trim()).toBe('check');
    expect(el.querySelector('#userAdministrationPhoneMark-0')?.getAttribute('aria-label')).toBe('Telefon: Bekræftet');
    expect(el.querySelector('#userAdministrationEmailMark-0')?.getAttribute('role')).toBe('img');
  });

  it('shows Ikke bekræftet for an unconfirmed e-mail and phone', async () => {
    const el = await render([
      status(1, {email: 'jane.doe@example.org', emailConfirmed: true, phone: '+4512345678', phoneConfirmed: true}),
      status(2, {email: 'john.roe@example.org', emailConfirmed: false, phone: '+4587654321', phoneConfirmed: false}),
    ]);
    expect(el.querySelector('#userAdministrationEmailMark-1')?.textContent?.trim()).toBe('Ikke bekræftet');
    expect(el.querySelector('#userAdministrationEmailMark-1')?.getAttribute('aria-label')).toBe('Ikke bekræftet');
    // The chip's own gap separates the two words on screen.
    expect(el.querySelector('#userAdministrationPhoneMark-1')?.textContent).toContain('Telefon:');
    expect(el.querySelector('#userAdministrationPhoneMark-1')?.textContent).toContain('Ikke bekræftet');
    expect(el.querySelector('#userAdministrationPhoneMark-1')?.getAttribute('aria-label')).toBe('Telefon: Ikke bekræftet');
  });

  it('shows no mark for a user without a status row, or with no central e-mail or number', async () => {
    const el = await render([status(1, {email: 'jane.doe@example.org', emailConfirmed: true}),
      status(3, {email: 'old.address@example.org', emailConfirmed: true})]);
    expect(el.querySelector('#userAdministrationEmailMark-1')).toBeNull();
    expect(el.querySelector('#userAdministrationPhoneMark-1')).toBeNull();
    expect(el.querySelector('#userAdministrationPhoneMark-0')).toBeNull();
    expect(el.querySelector('#userAdministrationEmailMark-2')?.getAttribute('aria-label')).toBe('Ikke bekræftet');
  });
});
