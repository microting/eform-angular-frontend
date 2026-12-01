import {Component, OnInit} from '@angular/core';
import {RouterLink} from '@angular/router';
import {TranslatePipe} from '@ngx-translate/core';
import {generateSignInState, tenantCustomerNo} from '../../../delegated-state';
import {centralLoginUrl, storeCentralState} from '../../../central-state';

/**
 * Entry point of the my.microting.com web login (spec 8.7): the "Log ind med my.microting.com"
 * button and WebRedirect both land here. Mints a state, keeps it on this origin and sends the
 * browser to the portal's login page with only its copy — the twin of DelegatedStartComponent,
 * with the same rule that nothing about the destination comes from the URL.
 */
@Component({
  selector: 'app-central-start',
  templateUrl: './central-start.component.html',
  imports: [RouterLink, TranslatePipe],
})
export class CentralStartComponent implements OnInit {
  /** True when this browser cannot start the round trip; shows the one approved refusal text. */
  refused = false;

  ngOnInit(): void {
    const customerNo = tenantCustomerNo(this.tenantHostname());
    const state = customerNo === null ? null : generateSignInState();

    if (customerNo === null || state === null || !storeCentralState(state)) {
      this.refused = true;
      return;
    }

    this.assignLocation(centralLoginUrl(customerNo, state));
  }

  /** Seam for tests. This tenant's own, server-controlled hostname. */
  protected tenantHostname(): string {
    return window.location.hostname;
  }

  /** Seam for tests. A full-page navigation: the portal is another origin, so not the Router. */
  protected assignLocation(url: string): void {
    window.location.assign(url);
  }
}
