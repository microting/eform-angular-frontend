import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { OperationDataResult, OperationResult } from 'src/app/common/models';
import { UserSettingsModel } from 'src/app/common/models/settings';
import { ApiBaseService } from 'src/app/common/services';

export let UserSettingsMethods = {
  UserSettings: 'api/account/user-settings',
  CentralLoginLink: 'api/account/central-login-link',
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

  deleteProfilePicture(): Observable<OperationResult> {
    return this.apiBaseService.delete(UserSettingsMethods.ProfilePictureDelete);
  }
}
