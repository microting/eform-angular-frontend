import {ChangeDetectionStrategy, Component, Input} from '@angular/core';
import {NgTemplateOutlet} from '@angular/common';
import {MatIcon} from '@angular/material/icon';
import {TranslatePipe} from '@ngx-translate/core';
import {centralProfileUrl} from 'src/app/modules/auth/central-state';

export interface LoginProvider {
  /** The provider string in the status' `methods`. */
  id: 'apple' | 'google' | 'microsoft' | 'facebook';
  name: string;
}

export const LOGIN_PROVIDERS: LoginProvider[] = [
  {id: 'apple', name: 'Apple'},
  {id: 'google', name: 'Google'},
  {id: 'microsoft', name: 'Microsoft'},
  {id: 'facebook', name: 'Facebook'},
];

/**
 * Login-metoder on Profile settings: the providers the user's my.microting.com account is connected to (✓),
 * and a branded "Forbind med …" link for each of the others that my.microting.com has switched on
 * (`enabledProviders`). Connecting happens on the portal's Login-metoder
 * page (it needs the portal's own session), so the links open that page in a new tab.
 * Logos: the official marks, as on the portal's central login (inline SVG, no image requests).
 * Styles: scss/components/_provider-buttons.scss.
 */
@Component({
  selector: 'app-login-methods',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {class: 'login-methods'},
  imports: [NgTemplateOutlet, MatIcon, TranslatePipe],
  template: `
    @if (notConnected.length > 0) {
      <div class="helper">
        {{ 'Connect an account so you can log in with it on my.microting.com. You must be logged in to connect.' | translate }}
      </div>
    }
    @if (connected.length > 0) {
      <ul class="login-methods__list" id="loginMethodsConnected">
        @for (provider of connected; track provider.id) {
          <li class="login-methods__row" [attr.data-method]="provider.id">
            <ng-container *ngTemplateOutlet="logo; context: {$implicit: provider.id, mark: true}"></ng-container>
            <span class="login-methods__name">{{ provider.name }}</span>
            <mat-icon class="login-methods__ok" [attr.aria-label]="'Confirmed' | translate">check</mat-icon>
          </li>
        }
      </ul>
    }
    @if (notConnected.length > 0) {
      @if (connected.length > 0) {
        <div class="helper">{{ 'Connect more:' | translate }}</div>
      }
      <div class="login-methods__buttons">
        @for (provider of notConnected; track provider.id) {
          <a class="central-provider-btn" [class]="'central-provider-btn--' + provider.id"
             [id]="'connectProvider-' + provider.id" [href]="profileUrl" target="_blank" rel="noopener">
            <ng-container *ngTemplateOutlet="logo; context: {$implicit: provider.id, mark: false}"></ng-container>
            <span>{{ connectKey | translate: {provider: provider.name} }}</span>
          </a>
        }
      </div>
    }

    <ng-template #logo let-id let-mark="mark">
      <span class="central-provider-logo-slot"
            [class]="mark ? 'central-provider-mark central-provider-mark--' + id : ''">
        @switch (id) {
          @case ('google') {
            <svg data-logo="google" width="20" height="20" viewBox="0 0 48 48" aria-hidden="true" focusable="false">
              <path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z" />
              <path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z" />
              <path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z" />
              <path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z" />
            </svg>
          }
          @case ('microsoft') {
            <svg data-logo="microsoft" width="21" height="21" viewBox="0 0 21 21" aria-hidden="true" focusable="false">
              <rect x="0" y="0" width="10" height="10" fill="#F25022" />
              <rect x="11" y="0" width="10" height="10" fill="#7FBA00" />
              <rect x="0" y="11" width="10" height="10" fill="#00A4EF" />
              <rect x="11" y="11" width="10" height="10" fill="#FFB900" />
            </svg>
          }
          @case ('facebook') {
            <svg data-logo="facebook" width="20" height="20" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
              <path fill="currentColor" d="M24 12.073C24 5.405 18.627 0 12 0S0 5.405 0 12.073C0 18.1 4.388 23.094 10.125 24v-8.437H7.078v-3.49h3.047V9.413c0-3.026 1.792-4.697 4.533-4.697 1.312 0 2.686.236 2.686.236v2.971H15.83c-1.491 0-1.956.931-1.956 1.886v2.264h3.328l-.532 3.49h-2.796V24C19.612 23.094 24 18.1 24 12.073z" />
            </svg>
          }
          @case ('apple') {
            <svg data-logo="apple" width="15" height="18" viewBox="0 0 814 1000" aria-hidden="true" focusable="false">
              <path fill="currentColor" d="M788.1 340.9c-5.8 4.5-108.2 62.2-108.2 190.5 0 148.4 130.3 200.9 134.2 202.2-.6 3.2-20.7 71.9-68.7 141.9-42.8 61.6-87.5 123.1-155.5 123.1s-85.5-39.5-164-39.5c-76.5 0-103.7 40.8-165.9 40.8s-105.6-57-155.5-127C46.7 790.7 0 663 0 541.8c0-194.4 126.4-297.5 250.8-297.5 66.1 0 121.2 43.4 162.7 43.4 39.5 0 101.1-46 176.3-46 28.5 0 130.9 2.6 198.3 99.2zm-234-181.5c31.1-36.9 53.1-88.1 53.1-139.3 0-7.1-.6-14.3-1.9-20.1-50.6 1.9-110.8 33.7-147.1 75.8-28.5 32.4-55.1 83.6-55.1 135.5 0 7.8 1.3 15.6 1.9 18.1 3.2.6 8.4 1.3 13.6 1.3 45.4 0 102.5-30.4 135.5-71.3z" />
            </svg>
          }
        }
      </span>
    </ng-template>
  `,
})
export class LoginMethodsComponent {
  /** The status' `methods`; `password` and anything unknown are left out of the provider rows. */
  @Input() methods: string[] = [];
  /** The providers switched on at my.microting.com; only these are offered to connect. */
  @Input() enabledProviders: string[] = [];

  readonly profileUrl = centralProfileUrl();
  readonly connectKey = 'Connect with {{provider}}';

  get connected(): LoginProvider[] {
    return LOGIN_PROVIDERS.filter((p) => includesId(this.methods, p.id));
  }

  get notConnected(): LoginProvider[] {
    return LOGIN_PROVIDERS.filter((p) => !includesId(this.methods, p.id) && includesId(this.enabledProviders, p.id));
  }
}

/** Whether the section has anything to show: a connected provider or one that can be connected. */
export function hasLoginMethodRows(methods: string[] | null | undefined, enabledProviders: string[] | null | undefined): boolean {
  return LOGIN_PROVIDERS.some((p) => includesId(methods, p.id) || includesId(enabledProviders, p.id));
}

function includesId(list: string[] | null | undefined, id: string): boolean {
  return (list ?? []).some((m) => m?.toLowerCase() === id);
}
