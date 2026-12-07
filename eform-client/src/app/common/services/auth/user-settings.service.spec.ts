import { describe, it, expect, beforeEach, afterEach } from 'vitest';
import {TestBed} from '@angular/core/testing';
import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {provideMockStore} from '@ngrx/store/testing';
import {ToastrService} from 'ngx-toastr';
import {ApiBaseService} from 'src/app/common/services/apiBase.service';
import {UserSettingsService} from './user-settings.service';
import {selectAuthIsAuth, selectBearerToken} from 'src/app/state';
import {BACKGROUND_CHECK} from 'src/app/common/interceptors/background-check.token';
import {SKIP_LOADER} from 'src/app/common/interceptors/loader-interceptor.service';

describe('UserSettingsService.getCentralLogout', () => {
  let http: HttpTestingController;
  let service: UserSettingsService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        UserSettingsService,
        ApiBaseService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideMockStore({
          selectors: [
            {selector: selectAuthIsAuth, value: true},
            {selector: selectBearerToken, value: 'token'},
          ],
        }),
        {provide: ToastrService, useValue: {}},
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(UserSettingsService);
  });

  afterEach(() => http.verify());

  it('is a background check: no page loader, and errors never end the session', () => {
    let answer: unknown;
    service.getCentralLogout().subscribe((result) => (answer = result));

    const req = http.expectOne('api/account/central-logout');
    expect(req.request.method).toBe('GET');
    expect(req.request.context.get(SKIP_LOADER)).toBe(true);
    expect(req.request.context.get(BACKGROUND_CHECK)).toBe(true);
    req.flush({success: true, model: true});
    expect(answer).toEqual({success: true, model: true});
  });
});
