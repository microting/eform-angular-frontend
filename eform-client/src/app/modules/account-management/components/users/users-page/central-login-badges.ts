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
