import { test, expect, Page, Route } from '@playwright/test';
import { LoginPage } from '../../Page objects/Login.page';
import { MyEformsPage } from '../../Page objects/MyEforms.page';
import { ProfileSettingsPage } from '../../Page objects/ProfileSettings.page';

/**
 * Profile settings → Telefonnummer, E-mail and Login-metoder (contact verification, #8267). There is no
 * my.microting.com in CI: api/account/contact/* is routed per test, and every request to the portal is
 * intercepted. The user's language is set to Dansk first, so the copy is asserted verbatim.
 */

const PORTAL_LOGIN_METHODS = 'https://my.microting.com/p/my-microting-pn/central/profile';

type Json = Record<string, unknown>;

const status = (overrides: Json = {}): Json => ({
  available: true,
  phone: '+4512345678',
  phoneConfirmed: false,
  email: 'jane.doe@example.org',
  emailConfirmed: false,
  methods: ['password'],
  ...overrides,
});

const ok = (model: Json): Json => ({ success: true, message: 'Success', model });
const refused = (message: string, model: Json): Json => ({ success: false, message, model });

test.describe('Profile settings - contact verification', () => {
  let page: Page;
  let myEformsPage: MyEformsPage;
  let profileSettings: ProfileSettingsPage;

  // What the routed endpoints answer, set by each test.
  let statusReply: Json;
  let sendReplies: Json[];
  let confirmReplies: Json[];
  let posted: { path: string; body: unknown }[];

  test.beforeAll(async ({ browser }) => {
    page = await browser.newPage();
    // On the context, so the popup "Forbind med …" opens is intercepted too.
    await page.context().route('https://my.microting.com/**', (route) =>
      route.fulfill({ contentType: 'text/html', body: '<p>portal</p>' }));
    await page.route('**/api/account/contact/**', async (route: Route) => {
      const path = new URL(route.request().url()).pathname;
      let body: Json;
      if (path.endsWith('/status')) {
        body = statusReply;
      } else {
        posted.push({ path, body: route.request().postDataJSON() });
        body = (path.endsWith('/send-code') ? sendReplies : confirmReplies).shift()!;
      }
      await route.fulfill({ contentType: 'application/json', body: JSON.stringify(body) });
    });

    const loginPage = new LoginPage(page);
    myEformsPage = new MyEformsPage(page);
    profileSettings = new ProfileSettingsPage(page);
    statusReply = ok({ available: false, methods: [] });
    await loginPage.open('/');
    await loginPage.login();
    await myEformsPage.Navbar.goToProfileSettings();
    await profileSettings.chooseLanguage('Dansk');
    await profileSettings.saveProfileSettings();
  });

  test.afterAll(async () => {
    await page.close();
  });

  test.beforeEach(() => {
    sendReplies = [];
    confirmReplies = [];
    posted = [];
  });

  async function openSettings() {
    await myEformsPage.Navbar.goToMyEForms();
    await myEformsPage.Navbar.goToProfileSettings();
    await page.locator('#ProfileSettingsSaveBtn').waitFor({ state: 'visible', timeout: 40000 });
  }

  test('the sections are hidden when the user has no my.microting.com account', async () => {
    statusReply = ok({ available: false, methods: [] });
    await openSettings();

    await expect(page.locator('#contactPhoneSection')).toHaveCount(0);
    await expect(page.locator('#contactEmailSection')).toHaveCount(0);
    await expect(page.locator('#loginMethodsSection')).toHaveCount(0);
  });

  test('phone: send a code, a wrong code, then Bekræftet', async () => {
    statusReply = ok(status());
    sendReplies = [ok({ sent: true, resendInSeconds: 60 })];
    confirmReplies = [
      refused('ContactCodeWrong', { confirmed: false, triesLeft: 4 }),
      ok({ confirmed: true }),
    ];
    await openSettings();

    await expect(page.locator('#contactPhoneSection h2')).toHaveText('Telefonnummer');
    await expect(page.locator('#contact-sms-unconfirmed')).toContainText('Ikke bekræftet');
    await expect(page.locator('#contact-sms-target')).toHaveValue('+4512345678');
    await page.locator('#contact-sms-send').click();

    await expect(page.locator('#contact-sms-sent')).toHaveText(
      'Koden er sendt til +45 12 34 56 78. Den gælder i 24 timer.');
    await expect(page.locator('#contact-sms-resend')).toHaveText(/Send igen om \d+ s/);
    await expect(page.locator('#contact-sms-resend')).toBeDisabled();

    await page.locator('#contact-sms-code').fill('111111');
    await page.locator('#contact-sms-confirm').click();
    await expect(page.locator('#contact-sms-error')).toHaveText('Forkert kode. Du har 4 forsøg tilbage.');

    // The portal stores the confirmed number and mirrors it back; the page reloads the status.
    statusReply = ok(status({ phoneConfirmed: true }));
    await page.locator('#contact-sms-code').fill('482913');
    await page.locator('#contact-sms-confirm').click();
    await expect(page.locator('#contact-sms-confirmed')).toContainText('Bekræftet');
    await expect(page.locator('#contact-sms-value')).toHaveText('+45 12 34 56 78');
    await expect(page.locator('#contact-sms-change')).toContainText('Skift nummer');

    expect(posted).toEqual([
      { path: '/api/account/contact/send-code', body: { channel: 'sms', target: '+4512345678' } },
      { path: '/api/account/contact/confirm', body: { channel: 'sms', target: '+4512345678', code: '111111' } },
      { path: '/api/account/contact/confirm', body: { channel: 'sms', target: '+4512345678', code: '482913' } },
    ]);
  });

  test('pending codes: code field at once and Send igen, for both channels', async () => {
    statusReply = ok(status({ smsPending: true, emailPending: true }));
    await openSettings();

    for (const channel of ['sms', 'email']) {
      await expect(page.locator(`#contact-${channel}-code`)).toBeVisible();
      await expect(page.locator(`#contact-${channel}-confirm`)).toContainText('Bekræft');
      await expect(page.locator(`#contact-${channel}-sent`)).toContainText('Den gælder i 24 timer.');
      await expect(page.locator(`#contact-${channel}-resend`)).toHaveText('Send igen');
    }
    expect(posted).toEqual([]);
  });

  test('e-mail: Send bekræftelse, and an unconfirmed e-mail does not block Save', async () => {
    statusReply = ok(status());
    sendReplies = [ok({ sent: true })];
    await openSettings();

    await expect(page.locator('#contact-email-value')).toHaveText('jane.doe@example.org');
    await expect(page.locator('#contact-email-unconfirmed')).toContainText('Ikke bekræftet');
    await expect(page.locator('#contact-email-send')).toContainText('Send bekræftelse');
    await page.locator('#contact-email-send').click();
    await expect(page.locator('#contact-email-code')).toBeVisible();
    expect(posted).toEqual([
      { path: '/api/account/contact/send-code', body: { channel: 'email', target: 'jane.doe@example.org' } },
    ]);

    const saved = page.waitForResponse((r) =>
      r.url().includes('/api/account/user-settings') && r.request().method() === 'POST');
    await page.locator('#ProfileSettingsSaveBtn').click();
    expect((await saved).ok()).toBe(true);
  });

  test('e-mail: confirmed shows Bekræftet', async () => {
    statusReply = ok(status({ emailConfirmed: true }));
    await openSettings();

    await expect(page.locator('#contact-email-confirmed')).toContainText('Bekræftet');
    await expect(page.locator('#contact-email-send')).toHaveCount(0);
  });

  test('Login-metoder: connected providers with a check, branded buttons for the others', async () => {
    statusReply = ok(status({
      methods: ['password', 'google'],
      enabledProviders: ['apple', 'google', 'microsoft', 'facebook'],
    }));
    await openSettings();

    const section = page.locator('#loginMethodsSection');
    await expect(section.locator('h2')).toHaveText('Login-metoder');
    const rows = section.locator('.login-methods__row');
    await expect(rows).toHaveCount(1);
    await expect(rows.first()).toHaveAttribute('data-method', 'google');
    await expect(rows.first().locator('.login-methods__ok')).toBeVisible();

    const buttons = section.locator('a.central-provider-btn');
    await expect(buttons).toHaveText(['Forbind med Apple', 'Forbind med Microsoft', 'Forbind med Facebook']);
    for (const id of ['apple', 'microsoft', 'facebook']) {
      const button = page.locator(`#connectProvider-${id}`);
      await expect(button).toHaveClass(new RegExp(`central-provider-btn--${id}`));
      await expect(button).toHaveAttribute('href', PORTAL_LOGIN_METHODS);
      await expect(button).toHaveAttribute('target', '_blank');
    }
    // The brand colours reach the page (Facebook blue, Apple black).
    await expect(page.locator('#connectProvider-facebook')).toHaveCSS('background-color', 'rgb(24, 119, 242)');
    await expect(page.locator('#connectProvider-apple')).toHaveCSS('background-color', 'rgb(0, 0, 0)');

    const popup = page.waitForEvent('popup');
    await page.locator('#connectProvider-microsoft').click();
    const portal = await popup;
    await portal.waitForURL(PORTAL_LOGIN_METHODS);
    await portal.close();
  });

  test('Login-metoder: only providers switched on at my.microting.com are offered', async () => {
    statusReply = ok(status({ methods: ['password'], enabledProviders: ['apple'] }));
    await openSettings();

    const buttons = page.locator('#loginMethodsSection a.central-provider-btn');
    await expect(buttons).toHaveText(['Forbind med Apple']);
  });

  test('Login-metoder: hidden when no provider is switched on and none is connected', async () => {
    statusReply = ok(status({ methods: ['password'], enabledProviders: [] }));
    await openSettings();

    await expect(page.locator('#contactPhoneSection')).toBeVisible();
    await expect(page.locator('#loginMethodsSection')).toHaveCount(0);
  });
});
