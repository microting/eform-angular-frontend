import { Injectable, inject } from '@angular/core';
import { HttpContext } from '@angular/common/http';
import { Observable } from 'rxjs';
import { OperationDataResult, OperationResult } from 'src/app/common/models';
import { UserSettingsModel } from 'src/app/common/models/settings';
import { ApiBaseService } from 'src/app/common/services';
import { BACKGROUND_CHECK } from 'src/app/common/interceptors/background-check.token';
import { SKIP_LOADER } from 'src/app/common/interceptors/loader-interceptor.service';

export let UserSettingsMethods = {
  UserSettings: 'api/account/user-settings',
  CentralLoginLink: 'api/account/central-login-link',
  CentralLogout: 'api/account/central-logout',
  ProfilePictureDelete: 'api/account/profile-picture-delete',
};

@Injectable()
export class UserSettingsService {
  private apiBaseService = inject(ApiBaseService);


  getUserSettings(): Observable<OperationDataResult<UserSettingsModel>> {
    return this.apiBaseService.get(UserSettingsMethods.UserSettings);
  }

  updateUserSettings(model: UserSettingsModel): Observable<OperationResult> {
    return this.apiBaseService.post<UserSettingsModel>(
      UserSettingsMethods.UserSettings,
      model
    );
  }

  /** Shadow or Central tenant and the current user has a my.microting.com account: the menu offers "Login methods". */
  getCentralLoginLink(): Observable<OperationDataResult<boolean>> {
    return this.apiBaseService.getNoToast<boolean>(UserSettingsMethods.CentralLoginLink);
  }

  /**
   * Central tenant and the current user has a my.microting.com account: logout ends on the portal.
   * Asked in the background at session start, possibly with an expired stored token: no page loader, and a
   * failure never logs out, refreshes or retries (BACKGROUND_CHECK).
   */
  getCentralLogout(): Observable<OperationDataResult<boolean>> {
    return this.apiBaseService.getNoToast<boolean>(
      UserSettingsMethods.CentralLogout,
      undefined,
      new HttpContext().set(SKIP_LOADER, true).set(BACKGROUND_CHECK, true),
    );
  }

  deleteProfilePicture(): Observable<OperationResult> {
    return this.apiBaseService.delete(UserSettingsMethods.ProfilePictureDelete);
  }
}
