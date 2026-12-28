import { Component, OnInit, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  GoogleAuthenticatorModel,
  LoginRequestModel,
} from 'src/app/common/models/auth';
import { AuthStateService } from 'src/app/common/store';
import { NgIf } from '@angular/common';
import { TranslatePipe } from '@ngx-translate/core';
import * as QRCode from 'qrcode';

@Component({
    selector: 'app-google-authenticator',
    templateUrl: './google-authenticator.component.html',
    imports: [NgIf, ReactiveFormsModule, RouterLink, TranslatePipe]
})
export class GoogleAuthenticatorComponent implements OnInit {
  private authStateService = inject(AuthStateService);
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private fb = inject(FormBuilder);

  googleAuthenticatorModel: GoogleAuthenticatorModel;
  loginRequestModel: LoginRequestModel;
  formGoogleAuth: FormGroup;
  code: AbstractControl;
  /** Drawn in the browser: the otpauth URL holds the user's secret and must not go to another site. */
  qrCode = signal<string | null>(null);

  constructor() {
    this.route.params.subscribe((params) => {
      const parsedModel = JSON.parse(atob(params['cypher']));
      this.loginRequestModel = parsedModel.loginData;
      this.googleAuthenticatorModel = parsedModel.googleAuthData;
    });
  }

  async ngOnInit() {
    this.formGoogleAuth = this.fb.group({
      code: ['', [Validators.required]],
    });
    this.code = this.formGoogleAuth.get('code');

    const { barcodeUrl } = this.googleAuthenticatorModel;
    if (barcodeUrl) {
      // The API sends the otpauth URL percent-encoded.
      this.qrCode.set(await QRCode.toDataURL(decodeURIComponent(barcodeUrl)));
    }
  }

  submitGoogleAuthForm() {
    this.loginRequestModel.code = this.code.value;
    this.authStateService.login(this.loginRequestModel);
  }
}
