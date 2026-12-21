/**
 * Public shared-calendar page. Its URL fragment carries a bearer share code, which Sentry
 * would record in event request.url, navigation breadcrumbs, logs and session replay.
 * Scrubbing cannot reliably reach replay, so Sentry is not started on this path at all.
 */
const SHARED_CALENDAR_PATH = '/p/kalender';

export function shouldStartSentry(pathname: string): boolean {
  return !(
    pathname === SHARED_CALENDAR_PATH ||
    pathname.startsWith(SHARED_CALENDAR_PATH + '/')
  );
}
