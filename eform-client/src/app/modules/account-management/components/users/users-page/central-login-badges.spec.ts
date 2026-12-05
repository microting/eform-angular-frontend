import {describe, it, expect} from 'vitest';
import {centralLoginBadges, emailMark, phoneMark, withLoginColumn} from './central-login-badges';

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

describe('withLoginColumn', () => {
  const login = {field: 'centralLogin'};

  it('puts the Login column before Actions', () => {
    expect(withLoginColumn([{field: 'id'}, {field: 'email'}, {field: 'actions'}], login).map((h) => h.field))
      .toEqual(['id', 'email', 'centralLogin', 'actions']);
  });

  it('appends it when there is no Actions column, dropping nothing', () => {
    expect(withLoginColumn([{field: 'id'}, {field: 'email'}], login).map((h) => h.field))
      .toEqual(['id', 'email', 'centralLogin']);
  });

  it('adds no second Login column', () => {
    const once = withLoginColumn([{field: 'id'}, {field: 'actions'}], login);
    expect(withLoginColumn(once, login)).toBe(once);
    expect(once.map((h) => h.field)).toEqual(['id', 'centralLogin', 'actions']);
  });
});

describe('contact marks', () => {
  const status = {email: 'jane.doe@example.org', emailConfirmed: true, phone: '+4512345678', phoneConfirmed: true};

  it('marks an e-mail confirmed only for the address the row shows now', () => {
    expect(emailMark('jane.doe@example.org', status)).toBe('confirmed');
    expect(emailMark(' Jane.Doe@Example.org ', status)).toBe('confirmed');
    expect(emailMark('new@example.org', status)).toBe('unconfirmed');
    expect(emailMark('jane.doe@example.org', {...status, emailConfirmed: false})).toBe('unconfirmed');
    expect(emailMark('', status)).toBeNull();
    expect(emailMark('jane.doe@example.org', {...status, email: null})).toBeNull();
    expect(emailMark('jane.doe@example.org', {...status, email: ' '})).toBeNull();
  });

  it('marks a phone confirmed or not, and nothing without a number', () => {
    expect(phoneMark(status)).toBe('confirmed');
    expect(phoneMark({...status, phoneConfirmed: false})).toBe('unconfirmed');
    expect(phoneMark({...status, phone: null})).toBeNull();
  });
});
