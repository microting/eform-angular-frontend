export class LoginPageSettingsModel {
  mainText: string;
  mainTextVisible: boolean;
  secondaryText: string;
  secondaryTextVisible: boolean;
  imageLink: string;
  imageLinkVisible: boolean;
  isSendGridExists: boolean;
  /** Identity:Mode is Shadow or Central: show "Log in with my.microting.com". */
  centralLogin: boolean;
  /** Identity:Mode is Central: the portal sends linked users' reset mail. */
  centralMode: boolean;
  /** Mode Central with Identity:WebRedirect on: the login page goes straight to my.microting.com. */
  webRedirect: boolean;
}
