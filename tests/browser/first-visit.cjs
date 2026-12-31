// Checks what a new visitor is asked in a browser, in the installed app and in the Android app.
const assert = require('node:assert/strict');
const { chromium } = require('playwright');

const base = 'http://localhost:8080';
// Matches Android__PackageName in dev/.env.
const androidApp = 'it.amichiamoci.test';

/** Opens a new visitor's page, where Chrome can install the app and which may simulate another way of opening it. */
async function visit(browser, path, { displayMode, referrer } = {}) {
    const context = await browser.newContext({ viewport: { width: 390, height: 844 }, locale: 'en-US' });
    await context.addInitScript(({ displayMode, referrer }) => {
        const matchMedia = window.matchMedia.bind(window);
        window.matchMedia = query => displayMode && query.includes(`display-mode: ${displayMode}`)
            ? { matches: true, media: query, addEventListener() {}, removeEventListener() {} }
            : matchMedia(query);
        // Android sends its referrer only for the first page of the tab.
        if (referrer && !sessionStorage.getItem('test-opened')) {
            sessionStorage.setItem('test-opened', 'true');
            Object.defineProperty(document, 'referrer', { value: referrer });
        }
        // Headless Chromium does not announce that a site can be installed.
        window.addEventListener('load', () => setTimeout(() =>
            window.dispatchEvent(Object.assign(new Event('beforeinstallprompt', { cancelable: true }), { platforms: ['web'] })), 300));
    }, { displayMode, referrer });
    const page = await context.newPage();
    page.setDefaultTimeout(5000);
    await page.goto(base + path);
    return page;
}

const loginDialog = page => page.locator('#login-dialog');
const installDialog = page => page.locator('pwa-install .install-dialog.available:visible').first();
const installButton = page => page.locator('[data-install]').first();
const acceptCookies = page => page.getByText('Ho capito', { exact: true }).click();
const settle = page => page.waitForTimeout(1500);

async function browserVisitor(browser) {
    const page = await visit(browser, '/partite?day=2026-06-20');
    await settle(page);
    assert.equal(await loginDialog(page).isVisible(), false, 'Login must wait for the cookie notice.');
    assert.equal(await installDialog(page).count(), 0, 'Installation must wait for the cookie notice.');
    await acceptCookies(page);
    await loginDialog(page).waitFor();
    await settle(page);
    assert.equal(await installDialog(page).count(), 0, 'Installation must wait for the login dialog.');
    if (process.env.SHOTS) console.log('@@login ' + (await page.screenshot()).toString('base64'));
    assert.equal(
        await loginDialog(page).getByRole('link', { name: 'Accedi', exact: true }).getAttribute('href'),
        '/accedi?returnUrl=%2Fpartite%3Fday%3D2026-06-20');
    await loginDialog(page).getByRole('button', { name: 'Continua senza accedere' }).click();
    await installDialog(page).waitFor();
    await settle(page);
    if (process.env.SHOTS) console.log('@@install ' + (await page.screenshot()).toString('base64'));

    // Neither question returns, but the installation button remains.
    await page.goto(base);
    await settle(page);
    assert.equal(await loginDialog(page).isVisible(), false);
    assert.equal(await installDialog(page).count(), 0);
    await installButton(page).waitFor();
}

async function insideApp(browser, options) {
    const page = await visit(browser, '/iscrizioni', options);
    // The shortcut leads a guest to the login page, which asks nothing else.
    await page.waitForURL('**/accedi?**');
    await acceptCookies(page);
    assert.equal(await loginDialog(page).count(), 0);
    await page.goto(base);
    await loginDialog(page).waitFor();
    await loginDialog(page).getByRole('button', { name: 'Continua senza accedere' }).click();
    await settle(page);
    assert.equal(await installDialog(page).count(), 0, `Installation offered with ${JSON.stringify(options)}`);
    assert.equal(await installButton(page).isVisible(), false);
}

async function otherAndroidApp(browser) {
    const page = await visit(browser, '/', { referrer: 'android-app://com.google.android.gm/' });
    await acceptCookies(page);
    await loginDialog(page).waitFor();
    await page.keyboard.press('Escape');
    await installDialog(page).waitFor();
}

async function cookieDetails(browser) {
    const page = await visit(browser, '/');
    await page.getByText('Dettagli', { exact: true }).click();
    await page.getByRole('button', { name: 'Funzioni essenziali' }).click();
    await page.getByText('__Oltre-tutto-tutt-altro').waitFor();
    await settle(page);
    if (process.env.SHOTS) console.log('@@cookies ' + (await page.screenshot()).toString('base64'));
}

(async () => {
    const browser = await chromium.launch({ args: ['--no-sandbox'] });
    try {
        await Promise.all([
            browserVisitor(browser),
            insideApp(browser, { displayMode: 'standalone' }),
            insideApp(browser, { displayMode: 'fullscreen' }),
            insideApp(browser, { referrer: `android-app://${androidApp}/` }),
            otherAndroidApp(browser),
            cookieDetails(browser)
        ]);
        console.log('First visit checks passed');
    } finally {
        await browser.close();
    }
})();
