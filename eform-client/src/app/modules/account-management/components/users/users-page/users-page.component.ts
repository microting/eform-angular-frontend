import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import {
  UserInfoModel,
  Paged,
  SecurityGroupModel,
  PaginationModel,
} from 'src/app/common/models';
import {
  SecurityGroupsService,
  AdminService,
  AppSettingsService,
  GoogleAuthService,
} from 'src/app/common/services';
import {UsersStateService} from '../store';
import {AuthStateService} from 'src/app/common/store';
import {Sort} from '@angular/material/sort';
import { MtxGridColumn, MtxGrid } from '@ng-matero/extensions/grid';
import {AutoUnsubscribe} from 'ngx-auto-unsubscribe';
import {Subscription, filter, of, switchMap, take} from 'rxjs';
import { TranslateService, TranslatePipe } from '@ngx-translate/core';
import {MatDialog} from '@angular/material/dialog';
import {Overlay} from '@angular/cdk/overlay';
import {dialogConfigHelper} from 'src/app/common/helpers';
import {
  UserModalComponent,
  RemoveUserModalComponent,
  ConfirmEmailModalComponent,
  UserSetPasswordComponent
} from 'src/app/modules/account-management/components';
import {catchError} from 'rxjs/operators';
import {Store} from '@ngrx/store';
import {
  selectUsersIsSortDsc,
  selectUsersPagination,
  selectUsersSort,
  selectCurrentUserClaimsUsersUpdate,
  selectCurrentUserIsAdmin
} from 'src/app/state';
import {format} from "date-fns";
import { EformNewSubheaderComponent } from '../../../../../common/modules/eform-shared/components/eform-new-subheader/eform-new-subheader.component';
import { NgIf, NgTemplateOutlet, AsyncPipe } from '@angular/common';
import { MatCheckbox } from '@angular/material/checkbox';
import { ReactiveFormsModule, FormsModule } from '@angular/forms';
import { MatTooltip } from '@angular/material/tooltip';
import { MatIconButton } from '@angular/material/button';
import { MatMenuTrigger, MatMenu, MatMenuItem } from '@angular/material/menu';
import { MatIcon } from '@angular/material/icon';
import { EformPaginationComponent } from '../../../../../common/modules/eform-shared/components/eform-pagination/eform-pagination.component';
import {centralLoginBadges, ContactMark, emailMark, LoginBadge, phoneMark, withLoginColumn} from './central-login-badges';

/** What the Login column shows for one linked user. */
interface CentralLoginRow {
  badges: LoginBadge[];
  twoFactorEnabled: boolean;
  locked: boolean;
  email: ContactMark;
  phone: ContactMark;
}

@AutoUnsubscribe()
@Component({
    selector: 'app-users-page',
    templateUrl: './users-page.component.html',
    imports: [EformNewSubheaderComponent, NgIf, MatCheckbox, ReactiveFormsModule, FormsModule, MatTooltip, MtxGrid, MatIconButton, MatMenuTrigger, MatIcon, MatMenu, MatMenuItem, EformPaginationComponent, AsyncPipe, NgTemplateOutlet, TranslatePipe]
})
export class UsersPageComponent implements OnInit, OnDestroy {
  private adminService = inject(AdminService);
  private appSettingsService = inject(AppSettingsService);
  private store = inject(Store);
  authStateService = inject(AuthStateService);
  private googleAuthService = inject(GoogleAuthService);
  private securityGroupsService = inject(SecurityGroupsService);
  usersStateService = inject(UsersStateService);
  private translateService = inject(TranslateService);
  private dialog = inject(MatDialog);
  private overlay = inject(Overlay);


  userInfoModelList: Paged<UserInfoModel> = new Paged<UserInfoModel>();
  securityGroups: Paged<SecurityGroupModel> = new Paged<SecurityGroupModel>();
  public selectCurrentUserIsAdmin$ = this.store.select(selectCurrentUserIsAdmin);

  spinnerStatus: boolean;
  isChecked = true;
  /** my.microting.com sign-in status per linked user of the visible page; null hides the Login column. */
  centralLoginStatus: Map<number, CentralLoginRow> | null = null;
  /** An admin on a Shadow or Central tenant: the Login column is asked for on every page load. */
  centralLoginEnabled = false;
  centralLoginEnabledSub$: Subscription;
  centralLoginStatusSub$: Subscription;

  tableHeaders: MtxGridColumn[] = [
    {header: this.translateService.stream('Id'), field: 'id', sortProp: {id: 'Id'}, sortable: true},
    {header: this.translateService.stream('Email'), sortProp: {id: 'Email'}, field: 'email', sortable: true},
    {header: this.translateService.stream('Full Name'), sortProp: {id: 'FullName'}, field: 'fullName', sortable: true},
    {header: this.translateService.stream('Role'), sortProp: {id: 'Role'}, field: 'role', sortable: true},
    {header: this.translateService.stream('GroupName'), sortProp: {id: 'GroupName'}, field: 'groupName', sortable: true},
    {header: this.translateService.stream('Language'), sortProp: {id: 'Language'}, field: 'language', sortable: true},
    {
      header: this.translateService.stream('Archive Model & OS version'),
      sortProp: {id: 'ArchiveManufacturer'},
      field: 'archiveManufacturer', sortable: true
    },
    {
      header: this.translateService.stream('Archive Software version'),
      sortProp: {id: 'ArchiveSoftwareVersion'},
      field: 'archiveSoftwareVersion', sortable: true
    },
    {
      header: this.translateService.stream('Time Model & OS version'),
      sortProp: {id: 'TimeRegistrationManufacturer'},
      field: 'timeRegistrationManufacturer', sortable: true
    },
    {
      header: this.translateService.stream('Time Software version'),
      sortProp: {id: 'TimeRegistrationSoftwareVersion'},
      field: 'timeRegistrationSoftwareVersion', sortable: true
    },
    {header: this.translateService.stream('Actions'), field: 'actions', sortable: false},
  ];
  userDeletedSub$: Subscription;
  userEmailConfirmedSub$: Subscription;
  newUserModalComponentAfterClosedSub$: Subscription;
  editUserModalComponentAfterClosedSub$: Subscription;
  setUserPasswordModalComponentAfterClosedSub$: Subscription;
  public selectCurrentUserClaimsUsersCreate$ = this.store.select(selectCurrentUserClaimsUsersUpdate);
  public selectCurrentUserClaimsUsersUpdate$ = this.store.select(selectCurrentUserClaimsUsersUpdate);
  public selectCurrentUserClaimsUsersDelete$ = this.store.select(selectCurrentUserClaimsUsersUpdate);

  public selectUsersPagination$ = this.store.select(selectUsersPagination);
  public selectUsersSort$ = this.store.select(selectUsersSort);
  public selectUsersIsSortDsc$ = this.store.select(selectUsersIsSortDsc);


  ngOnInit() {
    this.getUserInfoList();
    this.getTwoFactorInfo();
    this.getSecurityGroups();
    this.initCentralLogin();
    // this.getCurrentUserClaimsAsyncSub$ = this.authStateService.currentUserClaimsAsync.subscribe(x => {
    //   if(x.usersUpdate || x.usersDelete) {
    //     this.tableHeaders = [...this.tableHeaders.filter(x => x.field !== 'actions'),
    //       {
    //         header: this.translateService.stream('Actions'),
    //         field: 'actions',
    //         type: 'button',
    //         buttons: [
    //           {
    //             type: 'icon',
    //             icon: 'edit',
    //             color: 'accent',
    //             tooltip: 'Edit User',
    //             click: (rowData) => this.openEditModal(rowData.id),
    //             iif: () => this.userClaims.usersUpdate,
    //           },
    //           {
    //             type: 'icon',
    //             icon: 'delete',
    //             color: 'warn',
    //             tooltip: 'Delete user',
    //             click: (rowData) => this.openRemoveUserModal(rowData),
    //             iif: () => this.userClaims.usersDelete,
    //           }
    //         ]
    //       },
    //     ];
    //   }
    // })
  }

  getTwoFactorInfo() {
    this.googleAuthService.twoFactorAuthInfo()
      .pipe(catchError(
        (error, caught) => {
          this.spinnerStatus = false;
          return caught;
        }))
      .subscribe(
        (data) => {
          this.isChecked = data.model;
        },
      );
  }

  /**
   * The Login column (central login): only for an admin (the endpoint is admin-only), only when
   * the tenant is in Shadow or Central mode, and only when my.microting.com answered. Any
   * failure leaves the column hidden.
   */
  initCentralLogin() {
    this.centralLoginEnabledSub$ = this.selectCurrentUserIsAdmin$.pipe(
      take(1),
      filter((isAdmin) => !!isAdmin),
      switchMap(() => this.appSettingsService.getLoginPageSettings()),
      filter((settings) => !!settings?.success && !!settings.model?.centralLogin),
    ).subscribe(() => {
      this.centralLoginEnabled = true;
      this.getCentralLoginStatus();
    });
  }

  /** The status of the visible page's users only; called again whenever the page reloads. */
  getCentralLoginStatus() {
    const ids = (this.userInfoModelList?.entities ?? []).map((user) => user.id);
    if (!this.centralLoginEnabled || ids.length === 0) {
      return;
    }
    this.centralLoginStatusSub$?.unsubscribe();
    this.centralLoginStatusSub$ = this.adminService.getCentralLoginStatus(ids).pipe(
      // A failed request (HTTP error) is the same as an unavailable portal: no statuses.
      catchError(() => of(null)),
    ).subscribe((result) => {
      if (!result?.success || !result.model) {
        // Never show the statuses of an earlier page or load next to this page's users.
        this.centralLoginStatus = null;
        return;
      }
      const rowEmails = new Map(this.userInfoModelList.entities.map((user) => [user.id, user.email]));
      this.centralLoginStatus = new Map(result.model.map((status) => [
        status.tenantUserId,
        {badges: centralLoginBadges(status.methods), twoFactorEnabled: status.twoFactorEnabled, locked: status.locked,
          email: emailMark(rowEmails.get(status.tenantUserId), status), phone: phoneMark(status)},
      ]));
      this.tableHeaders = withLoginColumn(this.tableHeaders,
        {header: this.translateService.stream('Login method'), field: 'centralLogin', sortable: false});
    });
  }

  getUserInfoList() {
    this.usersStateService.getAllUsers()
      .subscribe((data) => {
        if (data && data.model) {
          this.userInfoModelList = data.model;
          this.getCentralLoginStatus();
        }
      });
  }

  getSecurityGroups() {
    this.securityGroupsService
      .getAllSecurityGroups({
        sort: 'Id',
        pageSize: 10000,
        pageIndex: 0,
        offset: 0,
        nameFilter: '',
        isSortDsc: false,
      })
      .subscribe((data) => {
        if (data && data.success) {
          this.securityGroups = data.model;
        }
      });
  }

  openEditModal(userId: number) {
    this.editUserModalComponentAfterClosedSub$ = this.dialog.open(UserModalComponent,
      dialogConfigHelper(this.overlay, {availableGroups: this.securityGroups, selectedId: userId}))
      .afterClosed().subscribe(result => result.result && result.edit ? this.getUserInfoList() : undefined);
  }

  openNewUserModal() {
    this.newUserModalComponentAfterClosedSub$ = this.dialog.open(UserModalComponent,
      dialogConfigHelper(this.overlay, {availableGroups: this.securityGroups}))
      .afterClosed().subscribe(result => result.result && !result.edit ? this.getUserInfoList() : undefined);
  }

  openRemoveUserModal(selectedUser: UserInfoModel) {
    const modalId = this.dialog.open(RemoveUserModalComponent,
      dialogConfigHelper(this.overlay, selectedUser)).id;
    this.userDeletedSub$ = this.dialog.getDialogById(modalId).componentInstance.userDeleted
      .subscribe(x => this.onUserDeleted(x, modalId));
  }

  openConfirmEmailModal(selectedUser: UserInfoModel) {
    const modalId = this.dialog.open(ConfirmEmailModalComponent,
      dialogConfigHelper(this.overlay, selectedUser)).id;
    this.userEmailConfirmedSub$ = this.dialog.getDialogById(modalId).componentInstance.emailConfirmed
      .subscribe(x => this.onEmailConfirmed(x, modalId));
  }

  openSetPasswordModal(selectedUser: UserInfoModel) {

    const modalId = this.dialog.open(UserSetPasswordComponent,
      dialogConfigHelper(this.overlay, selectedUser)).id;
    this.setUserPasswordModalComponentAfterClosedSub$ = this.dialog.getDialogById(modalId).componentInstance.userPasswordSet
      .subscribe(x => this.dialog.getDialogById(modalId).close());
  }

  checked(e: any) {
    if (e.target && e.target.checked) {
      this.adminService.enableTwoFactorAuth().pipe(catchError(
        (error, caught) => {
          this.spinnerStatus = false;
          return caught;
        }))
        .subscribe(
          () => {
            this.isChecked = true;
          }
        );
    } else if (e.target && !e.target.checked) {
      this.adminService.disableTwoFactorAuth().pipe(catchError(
        (error, caught) => {
          this.spinnerStatus = false;
          return caught;
        }))
        .subscribe(
          () => {
            this.isChecked = false;
          },
        );
    } else {
      return;
    }
  }

  onSortTable(sort: Sort) {
    this.usersStateService.onSortTable(sort.active);
    this.getUserInfoList();
  }

  onUserDeleted(selectedUser: UserInfoModel, modalId: string) {
    this.adminService.deleteUser(selectedUser.id).subscribe((data) => {
      if (data.success) {
        this.dialog.getDialogById(modalId).close();
        this.usersStateService.onDelete();
        this.getUserInfoList();
      }
    });
  }

  onEmailConfirmed(selectedUser: UserInfoModel, modalId: string) {
    this.adminService.confirmEmail(selectedUser.id).subscribe((data) => {
      if (data && data.success) {
        this.dialog.getDialogById(modalId).close();
        this.getUserInfoList();
      }
    });
  }

  onPaginationChanged(paginationModel: PaginationModel) {
    this.usersStateService.updatePagination(paginationModel);
    this.getUserInfoList();
  }

  ngOnDestroy(): void {
  }

  openResetPasswordModal(id) {
    this.adminService.resetPassword(id).subscribe((data) => {
      if (data.success) {
        this.getUserInfoList();
      }
    });
  }

  getFormattedDate(date: Date) {
    return format(date, 'P', {locale: this.authStateService.dateFnsLocale});
  }
}
