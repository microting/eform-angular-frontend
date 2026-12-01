import {describe, it, expect} from 'vitest';
import {centralLoginBadges} from './central-login-badges';

describe('centralLoginBadges', () => {
  it('maps every portal method to its badge, in a fixed order', () => {
    const badges = centralLoginBadges(['sms', 'apple', 'facebook', 'microsoft', 'google', 'password']);
    expect(badges.map((b) => b.icon ?? b.letter)).toEqual(['password', 'G', 'M', 'f', 'A', 'sms']);
  });

  it('skips unknown methods and duplicates, and ignores case', () => {
    expect(centralLoginBadges(['GOOGLE', 'google', 'carrier-pigeon']).map((b) => b.method)).toEqual(['google']);
  });

  it('is empty for no methods, which the list shows as "invited, not logged in"', () => {
    expect(centralLoginBadges([])).toEqual([]);
    expect(centralLoginBadges(null)).toEqual([]);
    expect(centralLoginBadges(undefined)).toEqual([]);
  });
});
