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

  it('never navigates itself: logout() owns the navigation (two would cancel each other in a loop)', () => {
    for (const leaving of [true, false]) {
      logout = vi.fn().mockReturnValue(leaving);
      navigate.mockClear();
      const fixture = create();
      fixture.detectChanges();
      fixture.detectChanges();

      expect(logout).toHaveBeenCalledTimes(1);
      expect(navigate).not.toHaveBeenCalled();
    }
  });
});
