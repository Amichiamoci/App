const assert = require('node:assert/strict');
const { chromium } = require('playwright');

async function check(browser) {
    const page = await browser.newPage({ viewport: { width: 320, height: 720 }, hasTouch: true, locale: 'en-US', colorScheme: 'dark' });
    page.setDefaultTimeout(5000);
    // The invitations have their own check in first-visit.cjs.
    await page.addInitScript(() => {
        localStorage.setItem('amichiamoci-login-prompt', 'shown');
        localStorage.setItem('amichiamoci-install-prompt', 'shown');
    });
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    const base = 'http://localhost:8080';
    const requests = [];
    page.on('request', request => requests.push(new URL(request.url()).pathname));
    await page.goto(base);
    await page.getByText('Ho capito', { exact: true }).click();
    assert.deepEqual(await page.locator('.main-nav a').allTextContents().then(labels => labels.map(label => label.trim())),
        ['Home', 'Partite', 'Classifiche', 'Iscrizione', 'Account']);
    assert.equal(await page.locator('header [data-theme-choice]').count(), 0);
    async function theme(value) {
        await page.locator('.main-nav a[href="/account"]').click();
        await page.waitForURL(base + "/account");
        await page.getByRole('button', { name: 'Scegli il tema' }).click();
        const dialog = page.getByRole('dialog', { name: 'Scegli il tema' });
        await dialog.locator('[data-theme-choice] .icon.ti').nth(2).waitFor();
        await dialog.locator('button[value="' + value + '"]').click();
        await dialog.waitFor({ state: 'hidden' });
    }
    // Without a saved choice the theme follows the device, even when it changes while the page is open.
    for (const scheme of ['dark', 'light', 'dark']) {
        await page.emulateMedia({ colorScheme: scheme });
        await page.waitForFunction(expected => document.documentElement.dataset.bsTheme === expected, scheme);
    }
    const offline = await browser.newPage();
    await offline.goto(base + '/offline.html');
    assert.notEqual(await offline.locator('meta[name="theme-color"]').getAttribute('content'), 'rgba(0, 0, 0, 0)');
    await offline.close();
    await theme('light');
    await page.locator('.main-nav a[href="/"]').click();
    await page.waitForURL(base + "/");
    assert.equal(await page.evaluate(() => document.documentElement.dataset.bsTheme), 'light');
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), 320);
    assert.equal(await page.evaluate(() => window.htmx.version), '4.0.2');
    await page.locator('.main-nav [aria-current=page]').waitFor();
    await page.evaluate(() => {
        const live = document.querySelector('[hx-trigger^=every]');
        live.textContent = 'attesa';
        // The event that htmx sends at every interval.
        window.htmx.trigger(live, 'every', {}, false);
    });
    await page.waitForFunction(() => !document.querySelector('[hx-trigger^=every]').textContent.includes('attesa'));
    assert.match(await page.locator('[hx-trigger^=every]').getAttribute('hx-trigger'), /^every \d+s$/);
    // The container clock must follow the time zone of the event.
    const romeTime = date => date.toLocaleTimeString('it-IT', { timeZone: 'Europe/Rome', hour: '2-digit', minute: '2-digit' });
    const updated = await page.getByText('Aggiornato alle').textContent();
    assert.ok([0, 60_000].some(age => updated.includes(romeTime(new Date(Date.now() - age)))), updated);
    // The social links appear only when their addresses are configured.
    for (const link of await page.locator('footer .social-links a').all()) {
        const { width, height } = await link.boundingBox();
        assert.ok(width >= 44 && height >= 44, `${await link.getAttribute('title')}: ${width}x${height}`);
    }
    // The fixed navigation must not cover the end of the page.
    const footerIsVisible = await page.evaluate(() => {
        scrollTo({ top: document.documentElement.scrollHeight, behavior: 'instant' });
        const visible = document.querySelector('footer').getBoundingClientRect().bottom <= document.querySelector('.main-nav').getBoundingClientRect().top;
        scrollTo({ top: 0, behavior: 'instant' });
        return visible;
    });
    assert.ok(footerIsVisible);
    // The logos come from a submodule, so check that the build published them.
    const manifest = await (await page.request.get(base + '/manifest.webmanifest')).json();
    for (const { src } of [...manifest.icons, ...manifest.shortcuts.flatMap(shortcut => shortcut.icons)]) {
        assert((await page.request.get(base + src)).ok(), src);
    }
    // A wrong icon name would leave an empty space.
    const icons = await page.locator('.icon.ti').evaluateAll(elements => elements.map(element =>
        [element.className, getComputedStyle(element, '::before').content]));
    assert.ok(icons.length > 0);
    for (const [name, glyph] of icons) {
        assert.notEqual(glyph, 'none', name);
    }
    assert.ok(await page.evaluate(() => document.fonts.ready.then(fonts =>
        [...fonts].some(font => font.family.includes('tabler-icons') && font.status === 'loaded'))));
    await page.evaluate(() => {
        window.shell = [...document.querySelectorAll('header, .main-nav, footer')];
    });
    const checkShell = async () => {
        assert.ok(await page.evaluate(() => window.shell?.length === 3 && window.shell.every(node => node.isConnected)));
        assert.equal(await page.locator('#contenuto').count(), 1);
    };
    // Pointing at a public page loads it in advance, but never a personal one.
    const visits = path => requests.filter(request => request === path).length;
    const personal = visits('/iscrizioni');
    await page.locator('.main-nav a[href="/iscrizioni"]').hover();
    const preloaded = page.waitForResponse(base + '/classifiche');
    await page.locator('.main-nav a[href="/classifiche"]').hover();
    await preloaded;
    await page.locator('.main-nav a[href="/classifiche"]').click();
    await page.waitForURL(base + '/classifiche');
    await page.getByRole('heading', { name: 'Classifiche', level: 1 }).waitFor();
    assert.equal(visits('/classifiche'), 1);
    assert.equal(visits('/iscrizioni'), personal);
    await page.waitForFunction(() => document.activeElement.id === 'contenuto' && scrollY === 0);
    assert.equal(await page.locator('.main-nav [aria-current=page]').getAttribute('href'), '/classifiche');
    await page.locator('.main-nav a[href="/"]').click();
    await page.waitForURL(base + '/');
    await page.locator('.hero').waitFor();
    await checkShell();
    const cdp = await page.context().newCDPSession(page);
    async function swipe(x, y, endX, endY) {
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y }] });
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: endX, y: endY }] });
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    }
    await swipe(260, 360, 60, 360);
    await page.waitForURL(base + '/partite');
    await page.locator('.main-nav [aria-current=page]').waitFor();
    // Phones show the footer only on some pages, also when only the content changes.
    assert.ok(await page.locator('footer').isHidden());
    await checkShell();
    assert.match(await page.title(), /Partite/);
    assert.equal(requests.filter(path => path === '/partite').length, 1);
    await page.locator('.main-nav a[href="/partite"][aria-current="page"]').waitFor();
    // Start on the heading, because gestures over the filter fields are ignored.
    await swipe(60, 100, 260, 100);
    await page.waitForURL(base + '/');
    await page.locator('[hx-trigger^=every]').waitFor();
    await checkShell();
    await page.goBack();
    await page.getByRole('heading', { name: 'Partite', exact: true }).waitFor();
    await checkShell();
    await page.goForward();
    await page.locator('[hx-trigger^=every]').waitFor();
    await checkShell();
    await Promise.all([page.waitForEvent('framenavigated', frame => frame === page.mainFrame()), swipe(200, 320, 200, 510)]);
    await page.waitForLoadState();
    await page.setViewportSize({ width: 1280, height: 800 });
    await page.locator('.main-nav [aria-current=page]').waitFor();
    await swipe(760, 320, 350, 320);
    assert.equal(page.url(), base + '/');
    await Promise.all([page.waitForEvent('framenavigated', frame => frame === page.mainFrame()), swipe(700, 330, 700, 530)]);
    await page.waitForLoadState();
    await theme('dark');
    await page.goto(base + '/crediti');
    assert.equal(await page.evaluate(() => document.documentElement.dataset.bsTheme), 'dark');
    const credits = await page.locator('#contenuto').textContent();
    for (const name of ['dev@amichiamoci.it', 'Riccardo Ciucci', 'htmx.org 4.0.2', 'Markdig', 'workbox-build', '@tabler/icons']) {
        assert.ok(credits.includes(name), name);
    }
    assert.doesNotMatch(credits, /Composer|simple-virtualfs/);
    for (const href of ['/privacy', 'https://github.com/Amichiamoci/App', 'https://ciucci.dev']) {
        assert.equal(await page.locator('a[href="' + href + '"]').first().getAttribute('target'), '_blank');
    }
    await page.goto(base + '/accedi');
    await page.locator('#Form_Email').fill('ind-invalid');
    await page.locator('#contenuto form[action="/accedi"] button').click();
    await page.getByText('Inserisci un indirizzo email valido.', { exact: true }).first().waitFor();
    await swipe(700, 330, 700, 530);
    assert.equal(await page.locator('#Form_Email').inputValue(), 'ind-invalid');
    const response = await page.request.get(base + '/privacy', { maxRedirects: 0 });
    assert.equal(response.headers().location, 'https://www.amichiamoci.it/privacy');
    assert.deepEqual(errors, []);
}

async function checkBanner(browser) {
    const page = await browser.newPage({ viewport: { width: 390, height: 500 } });
    await page.goto('http://localhost:8080/');
    const banner = page.locator('.hero');
    const height = async () => (await banner.boundingBox()).height;
    const full = await height();
    assert.ok(full < 200, `Full banner: ${full}px`);
    // Shrinking the banner while it is out of sight must not move the text being read.
    const movement = await page.evaluate(async () => {
        const heading = document.getElementById('personal-heading');
        scrollTo({ top: document.querySelector('.hero').getBoundingClientRect().bottom + 40, behavior: 'instant' });
        const before = heading.getBoundingClientRect().top;
        await new Promise(resolve => setTimeout(resolve, 500));
        return Math.abs(heading.getBoundingClientRect().top - before);
    });
    assert.ok(movement <= 1, `The page moved by ${movement}px`);
    const compact = await height();
    assert.ok(compact < full - 20, `Compact banner: ${compact}px instead of ${full}px`);
    await page.reload();
    assert.equal(await height(), compact);
    await page.close();
}

// OpenStreetMap refuses tile requests without a referrer, also when the map opens from another page of the app.
async function checkMap(browser) {
    const context = await browser.newContext({ viewport: { width: 320, height: 720 }, serviceWorkers: 'block' });
    await context.addInitScript(() => {
        localStorage.setItem('amichiamoci-login-prompt', 'shown');
        localStorage.setItem('amichiamoci-install-prompt', 'shown');
    });
    // Automated traffic must not reach the public servers.
    const referrers = [];
    const pixel = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkqPpfDwAD1QHV0bPNPAAAAABJRU5ErkJggg==';
    await context.route('https://tile.openstreetmap.org/**', async route => {
        referrers.push((await route.request().allHeaders()).referer);
        await route.fulfill({ contentType: 'image/png', body: Buffer.from(pixel, 'base64') });
    });
    const page = await context.newPage();
    page.setDefaultTimeout(5000);
    await page.goto('http://localhost:8080/');
    await page.getByText('Ho capito', { exact: true }).click();
    const map = page.locator('venue-map');
    const openMap = async () => {
        await page.locator('a.card[href="/mappa"]').click();
        await page.getByRole('heading', { name: 'Mappa', level: 1 }).waitFor();
        await page.waitForFunction(() => customElements.get('venue-map'));
        assert.equal(await map.isVisible(), false);
    };
    // The map must also work after leaving the page and coming back.
    await openMap();
    await page.locator('.main-nav a[href="/"]').click();
    await openMap();
    assert.equal(referrers.length, 0, 'The tiles must wait for the visitor to open the map.');
    await page.getByText('Mappa dei campi').click();
    await page.locator('.leaflet-tile-loaded').first().waitFor();
    assert.deepEqual([...new Set(referrers)], ['http://localhost:8080/']);
    assert.equal(await map.locator('.venue-marker').count(), 2);
    assert.ok(await map.getByRole('link', { name: 'Collaboratori di OpenStreetMap' }).isVisible());
    assert.ok(await page.locator('.map-error').isHidden());
    if (process.env.SHOTS) console.log('@@map ' + (await page.screenshot()).toString('base64'));
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), 320);
    await context.close();
}

(async () => {
    const browser = await chromium.launch({ args: ['--no-sandbox'] });
    try {
        await check(browser);
        await checkMap(browser);
        await checkBanner(browser);
        console.log('Interface checks passed');
    } finally {
        await browser.close();
    }
})();
