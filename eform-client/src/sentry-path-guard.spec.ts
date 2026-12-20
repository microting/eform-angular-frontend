import {describe, expect, it} from 'vitest';
import {shouldStartSentry} from './sentry-path-guard';

describe('shouldStartSentry', () => {
  it('skips Sentry on the shared calendar page', () => {
    expect(shouldStartSentry('/p/kalender')).toBe(false);
    expect(shouldStartSentry('/p/kalender/')).toBe(false);
    expect(shouldStartSentry('/p/kalender/anything')).toBe(false);
  });

  it('starts Sentry on normal app paths', () => {
    expect(shouldStartSentry('/')).toBe(true);
    expect(shouldStartSentry('/auth')).toBe(true);
    expect(shouldStartSentry('/plugins/items-planning-pn/plannings')).toBe(true);
  });

  it('starts Sentry when kalender appears elsewhere in the path', () => {
    expect(shouldStartSentry('/plugins/kalender')).toBe(true);
    expect(shouldStartSentry('/p/kalenderx')).toBe(true);
    expect(shouldStartSentry('/x/p/kalender')).toBe(true);
  });
});
