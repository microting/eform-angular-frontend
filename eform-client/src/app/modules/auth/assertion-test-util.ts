/**
 * Spec helper: an UNSIGNED assertion shaped like the portal's, carrying `state`. The callback
 * routes only read the state, never verify the signature, so this is all they need.
 */
export function assertionWithState(state: string): string {
  const b64url = (text: string) =>
    btoa(String.fromCharCode(...new TextEncoder().encode(text)))
      .replace(/\+/g, '-')
      .replace(/\//g, '_')
      .replace(/=+$/, '');
  return `${b64url('{"alg":"RS256"}')}.${b64url(JSON.stringify({sub: 'account-7', state}))}.sig`;
}
