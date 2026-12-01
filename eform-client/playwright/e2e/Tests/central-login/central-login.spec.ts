import {test, expect, Page, Route} from '@playwright/test';

/**
 * Central login (my.microting.com) on the tenant's web login page, spec 8.7. The tenant's own
 * mode comes from api/settings/login-page, stubbed here per test; the portal is never
 * contacted: every request to my.microting.com is intercepted, and api/auth/central is
 * stubbed with the uniform refusal so no real session is made.
 */

const STATE_KEY = 'centralSignInState';

/**
 * The app as a customer tenant sees it: a customerNo as the hostname's first label, which the
 * button and WebRedirect need (a custom domain has none). Chromium resolves every *.localhost
 * name to the loopback address, so this is the same server as baseURL.
 */
const TENANT = 'http://950.localhost:4200';

/** An unsigned assertion carrying `state`: the callback page only reads, never verifies, it. */
function assertionWithState(state: string): string {
  const b64url = (text: string) => Buffer.from(text).toString('base64url');
  return `${b64url('{"alg":"RS256"}')}.${b64url(JSON.stringify({sub: 'account-7', state}))}.sig`;
}

async function stubLoginPageSettings(page: Page, centralLogin: boolean, webRedirect: boolean) {
  await page.route('**/api/settings/login-page', (route: Route) => route.fulfill({
    contentType: 'application/json',
    body: JSON.stringify({
      success: true,
      model: {
        mainText: 'Example Org A/S', mainTextVisible: true,
        secondaryText: '', secondaryTextVisible: false,
        imageLink: '', imageLinkVisible: false,
        isSMTPExists: false, isSendGridExists: false,
        centralLogin, webRedirect,
      },
    }),
  }));
}

test.describe('Central login', () => {
  test.beforeEach(async ({page}) => {
    await page.route('https://my.microting.com/**', (route) => route.fulfill({contentType: 'text/html', body: '<p>portal</p>'}));
  });

  test('shows the my.microting.com button when the tenant is in Central mode', async ({page}) => {
    await stubLoginPageSettings(page, true, false);
    await page.goto(`${TENANT}/auth`);

    await expect(page.locator('#loginBtn')).toBeVisible();
    const button = page.locator('#centralLoginBtn');
    await expect(button).toBeVisible();
    await expect(button).toHaveAttribute('href', '/auth/central/start');
  });

  test('WebRedirect goes through central/start to the portal login', async ({page}) => {
    await stubLoginPageSettings(page, true, true);
    await page.goto(`${TENANT}/auth`);

    await expect(page).toHaveURL(
      /^https:\/\/my\.microting\.com\/p\/my-microting-pn\/central\/login\?customerNo=950&state=/);
  });

  test('a hostname without a customerNo (custom domain) shows the plain form and does not redirect', async ({page}) => {
    await stubLoginPageSettings(page, true, true);
    await page.goto('/auth');

    await expect(page.locator('#loginBtn')).toBeVisible();
    await expect(page.locator('#centralLoginBtn')).toHaveCount(0);
    await expect(page).toHaveURL(/\/auth$/);
  });

  test('?local=1 shows the plain form', async ({page}) => {
    await stubLoginPageSettings(page, true, true);
    await page.goto('/auth?local=1');

    await expect(page.locator('#loginBtn')).toBeVisible();
    await expect(page.locator('#centralLoginBtn')).toHaveCount(0);
    await expect(page).toHaveURL(/\/auth\?local=1$/);
  });

  test('callback with a matching state calls api/auth/central', async ({page}) => {
    await stubLoginPageSettings(page, true, false);
    const posted: unknown[] = [];
    await page.route('**/api/auth/central', async (route) => {
      posted.push(route.request().postDataJSON());
      await route.fulfill({status: 401, contentType: 'application/json',
        body: JSON.stringify({success: false, message: 'CentralSignInRefused'})});
    });
    await page.goto('/auth?local=1');
    await page.evaluate((key) => sessionStorage.setItem(key, 'nonce-1'), STATE_KEY);

    const assertion = assertionWithState('nonce-1');
    await page.goto(`/auth/central#assertion=${assertion}`);

    await expect(page.locator('#centralError')).toBeVisible();
    expect(posted).toEqual([{assertion}]);
    // The fragment is lifted out of the URL before anything can record it.
    expect(new URL(page.url()).hash).toBe('');
  });

  test('a mismatched state shows the refusal message and posts nothing', async ({page}) => {
    await stubLoginPageSettings(page, true, false);
    let posted = 0;
    await page.route('**/api/auth/central', async (route) => {
      posted++;
      await route.abort();
    });
    await page.goto('/auth?local=1');
    await page.evaluate((key) => sessionStorage.setItem(key, 'nonce-1'), STATE_KEY);

    await page.goto(`/auth/central#assertion=${assertionWithState('nonce-attacker')}`);

    await expect(page.locator('#centralError')).toBeVisible();
    await expect(page.locator('#centralRetry')).toBeVisible();
    await expect(page.locator('#centralPasswordLogin')).toBeVisible();
    expect(posted).toBe(0);
  });
});
