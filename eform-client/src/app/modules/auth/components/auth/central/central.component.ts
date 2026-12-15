import {Component, DestroyRef, OnInit, inject} from '@angular/core';
import {RouterLink} from '@angular/router';
import {TranslatePipe} from '@ngx-translate/core';
import {Store} from '@ngrx/store';
import {AuthService} from 'src/app/common/services';
import {AuthStateService} from 'src/app/common/store';
import {logout} from 'src/app/state/auth/auth.actions';
import {takeDelegatedAssertion} from '../../../delegated-assertion';
import {readAssertionState} from '../../../delegated-state';
import {markCentralLoginOrigin, takeCentralState} from '../../../central-state';

/**
 * Landing route for a user coming back from the my.microting.com login page (spec 8.7):
 * `/auth/central#assertion=<jwt>`. main.ts lifts the fragment out of the URL before Sentry
 * starts (delegated-assertion.ts), and this component reads the in-memory value. The twin of
 * DelegatedComponent: the assertion must echo the state /auth/central/start left on this
 * origin, or it is refused without being posted (login CSRF).
 *
 * Every failure shows the same message, which offers both ways on: try again, or sign in with
 * the password (`/auth?local=1`, which never redirects, so a refusal cannot loop).
 */
@Component({
  selector: 'app-central',
  templateUrl: './central.component.html',
  imports: [RouterLink, TranslatePipe],
})
export class CentralComponent implements OnInit {
  private store = inject(Store);
  private authService = inject(AuthService);
  private authStateService = inject(AuthStateService);
  private destroyRef = inject(DestroyRef);

  refused = false;

  ngOnInit(): void {
    const assertion = takeDelegatedAssertion();
    // Taken, and so cleared, before any branch: a state is good for exactly one attempt.
    const expectedState = takeCentralState();
    if (!assertion || !expectedState || readAssertionState(assertion) !== expectedState) {
      this.refused = true;
      return;
    }
    const sub = this.authService.loginCentral(assertion).subscribe({
      next: (response) => {
        if (response) {
          // Clear rather than merge, and only after success: see DelegatedComponent.
          this.store.dispatch(logout());
          this.authStateService.completeLogin(response);
          // After completeLogin, which clears the mark for every other kind of login.
          markCentralLoginOrigin();
        } else {
          this.refused = true;
        }
      },
      error: () => {
        this.refused = true;
      },
    });
    this.destroyRef.onDestroy(() => sub.unsubscribe());
  }
}
