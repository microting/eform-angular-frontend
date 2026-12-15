/** One sign-in method as the user list shows it: a Material icon or a provider letter. */
export interface LoginBadge {
  method: string;
  /** Tooltip; translated when it is a word, a brand name otherwise. */
  label: string;
  icon?: string;
  letter?: string;
}

/** Display order, and the only methods shown: an unknown value from the portal is skipped. */
const BADGES: readonly LoginBadge[] = [
  {method: 'password', label: 'Password', icon: 'password'},
  {method: 'google', label: 'Google', letter: 'G'},
  {method: 'microsoft', label: 'Microsoft', letter: 'M'},
  {method: 'facebook', label: 'Facebook', letter: 'f'},
  {method: 'apple', label: 'Apple', letter: 'A'},
  {method: 'sms', label: 'SMS', icon: 'sms'},
];

export function centralLoginBadges(methods: readonly string[] | null | undefined): LoginBadge[] {
  const set = new Set((methods ?? []).map((m) => m.toLowerCase()));
  return BADGES.filter((badge) => set.has(badge.method));
}

/**
 * `headers` with `column` placed before the Actions column, or at the end when there is none.
 * `headers` itself when a column with the same field is already there, so a page reload adds no
 * second one and leaves the grid's columns alone.
 */
export function withLoginColumn<T extends {field?: string}>(headers: T[], column: T): T[] {
  if (headers.some((header) => header.field === column.field)) {
    return headers;
  }
  const actionsIndex = headers.findIndex((header) => header.field === 'actions');
  return actionsIndex < 0
    ? [...headers, column]
    : [...headers.slice(0, actionsIndex), column, ...headers.slice(actionsIndex)];
}

/** What the list shows for one contact value: nothing, confirmed or not confirmed. */
export type ContactMark = 'confirmed' | 'unconfirmed' | null;

interface ContactStatus {
  email?: string | null;
  emailConfirmed?: boolean;
  phone?: string | null;
  phoneConfirmed?: boolean;
}

/**
 * The row's e-mail mark. A confirmation counts only for the address the row shows now, so a changed
 * address is never marked confirmed. Only ever the confirmed mark: an unconfirmed e-mail shows nothing, so it
 * never competes with the host's own "Confirm email" button (which means enabled).
 */
export function emailMark(rowEmail: string | null | undefined, status: ContactStatus): ContactMark {
  if (!rowEmail?.trim() || !status.email?.trim() || !status.emailConfirmed) {
    return null;
  }
  return rowEmail.trim().toLowerCase() === status.email.trim().toLowerCase() ? 'confirmed' : null;
}

/**
 * The phone mark. The list has no phone column, so the status's own number is the only value there is;
 * no mark when the account has no number.
 */
export function phoneMark(status: ContactStatus): ContactMark {
  if (!status.phone?.trim()) {
    return null;
  }
  return status.phoneConfirmed ? 'confirmed' : 'unconfirmed';
}
