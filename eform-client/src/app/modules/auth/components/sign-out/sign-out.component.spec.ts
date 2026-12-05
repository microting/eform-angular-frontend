import {describe, it, expect, beforeEach, vi} from 'vitest';
import {TestBed} from '@angular/core/testing';
import {Router} from '@angular/router';
import {SignOutComponent} from './sign-out.component';
import {AuthStateService} from 'src/app/common/store';

describe('SignOutComponent', () => {
  let navigate: ReturnType<typeof vi.fn>;
  let logout: ReturnType<typeof vi.fn>;

  function create() {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [SignOutComponent],
      providers: [
        {provide: Router, useValue: {navigate}},
        {provide: AuthStateService, useValue: {logout}},
      ],
    });
    return TestBed.createComponent(SignOutComponent);
  }

  beforeEach(() => {
    navigate = vi.fn().mockResolvedValue(true);
  });

  it('never navigates inside the app once logout() is leaving for the portal, across repeated checks', () => {
    logout = vi.fn().mockReturnValue(true);
    const fixture = create();
    fixture.detectChanges();
    fixture.componentInstance.ngAfterViewChecked();
    fixture.detectChanges();

    expect(logout).toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('keeps navigating to /auth when logout() stays in the app', () => {
    logout = vi.fn().mockReturnValue(false);
    const fixture = create();
    fixture.detectChanges();

    expect(navigate).toHaveBeenCalledWith(['/auth']);
  });
});
