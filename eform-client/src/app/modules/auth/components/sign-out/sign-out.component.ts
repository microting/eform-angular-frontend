import { Component, OnInit, inject } from '@angular/core';
import { AuthStateService } from 'src/app/common/store';

/**
 * /auth/sign-out: logs out once. logout() owns the navigation; a second one from here would cancel it
 * (run from ngAfterViewChecked, that became an endless navigate/cancel loop that froze the tab).
 */
@Component({
    // eslint-disable-next-line @angular-eslint/component-selector
    selector: 'sign-out',
    template: ''
})
export class SignOutComponent implements OnInit {
  private authStateService = inject(AuthStateService);

  ngOnInit(): void {
    this.authStateService.logout();
  }
}
