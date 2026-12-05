import { AfterViewChecked, Component, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthStateService } from 'src/app/common/store';

@Component({
    // eslint-disable-next-line @angular-eslint/component-selector
    selector: 'sign-out',
    template: ''
})
export class SignOutComponent implements OnInit, AfterViewChecked {
  private authStateService = inject(AuthStateService);
  private router = inject(Router);


  ngOnInit() {}

  signOut() {
    // Leaving for the portal: an in-app navigation (to /auth, which may itself redirect) would cancel it.
    if (this.authStateService.logout()) {
      return;
    }
    console.debug(`Let's kick the user out sign-out.component`);
    // this.cookieService.delete('.AspNetCore.Identity.Application');
    this.router.navigate(['/auth']).then();
  }

  ngAfterViewChecked(): void {
    this.signOut();
  }
}
