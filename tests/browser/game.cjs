// Checks the hidden balloon game, opened online from the credits and offline in place of a page.
const assert = require('node:assert/strict');
const { chromium } = require('playwright');

const base = 'http://localhost:8080';
const logo = page => page.locator('.sky .balloon[data-year]:not(.popped)').first();
const plain = page => page.locator('.sky .balloon:not([data-year]):not(.popped)').first();

async function open(browser, options) {
    const context = await browser.newContext({ viewport: { width: 360, height: 740 }, hasTouch: true, locale: 'en-US', ...options });
    await context.addInitScript(() => {
        localStorage.setItem('amichiamoci-login-prompt', 'shown');
        localStorage.setItem('amichiamoci-install-prompt', 'shown');
    });
    const page = await context.newPage();
    page.setDefaultTimeout(10000);
    page.on('pageerror', error => {
        throw error;
    });
    return page;
}

/** Touches a balloon directly, because Playwright waits for moving elements to stop. */
const touch = balloon => balloon.dispatchEvent('pointerdown');

async function online(browser) {
    const page = await open(browser, { colorScheme: 'dark' });
    await page.goto(base + '/crediti');
    await page.getByText('Ho capito', { exact: true }).click();
    // Control the time from here on, to play a whole game quickly.
    await page.clock.install();
    await page.getByRole('link', { name: 'Palloncini' }).click();
    await page.getByRole('heading', { name: 'Scoppia i palloncini!' }).waitFor();
    assert.ok(await page.evaluate(() => document.body.classList.contains('night')), 'The dark theme starts at night.');
    await page.getByRole('button', { name: 'Gioca' }).click();

    await page.clock.runFor(1000);
    await touch(logo(page));
    assert.equal(await page.locator('#score').textContent(), '1');
    for (let second = 0; await plain(page).count() === 0; second++) {
        assert.ok(second < 60, 'A plain balloon must appear.');
        await page.clock.runFor(500);
        if (await logo(page).count()) await touch(logo(page));
    }
    const points = Number(await page.locator('#score').textContent());
    await touch(plain(page));
    await page.getByRole('img', { name: 'Errori: 1 su 5' }).waitFor();

    await page.keyboard.press('Escape');
    await page.getByRole('heading', { name: 'Pausa' }).waitFor();
    const position = await page.locator('.sky .balloon').evaluateAll(all => all.map(balloon => balloon.style.translate));
    await page.clock.runFor(3000);
    const later = await page.locator('.sky .balloon:not(.popped)').evaluateAll(all => all.map(balloon => balloon.style.translate));
    assert.ok(later.every(place => position.includes(place)), 'Balloons must stop during a pause.');
    await page.getByRole('button', { name: 'Riprendi' }).click();

    // Ignored logos fly away and end the game.
    for (let round = 0; !await page.getByRole('heading', { name: 'Nuovo record!' }).isVisible(); round++) {
        assert.ok(round < 60, 'The game must end.');
        await page.clock.runFor(1000);
    }
    await page.getByText(`Il tuo record è ${points}.`).waitFor();
    await page.getByRole('button', { name: 'Gioca ancora' }).click();
    assert.equal(await page.locator('#score').textContent(), '0');
    await page.keyboard.press('Escape');
    await page.getByRole('link', { name: 'Esci' }).click();
    await page.waitForURL(base + '/crediti');
}

async function offline(browser) {
    const page = await open(browser, { colorScheme: 'light' });
    await page.goto(base);
    await page.evaluate(() => navigator.serviceWorker.ready);
    await page.reload();
    await page.waitForFunction(() => navigator.serviceWorker.controller);
    await page.context().setOffline(true);
    await page.goto(base + '/classifiche');
    await page.getByRole('heading', { name: 'Connessione assente' }).waitFor();
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), 360);
    if (process.env.SHOTS) console.log('@@offline ' + (await page.screenshot()).toString('base64'));

    await page.getByRole('link', { name: 'Gioca con i palloncini' }).dispatchEvent('click');
    await page.getByRole('button', { name: 'Gioca' }).waitFor();
    if (process.env.SHOTS) console.log('@@menu ' + (await page.screenshot()).toString('base64'));
    await page.getByRole('button', { name: 'Gioca' }).click();
    await logo(page).waitFor();
    await page.waitForFunction(() => document.querySelector('.sky .balloon img')?.naturalWidth > 0);
    await page.waitForTimeout(2500);
    if (process.env.SHOTS) console.log('@@game ' + (await page.screenshot()).toString('base64'));

    // A popped balloon falls straight down.
    const fall = await logo(page).evaluate(async balloon => {
        const before = balloon.getBoundingClientRect();
        balloon.dispatchEvent(new PointerEvent('pointerdown'));
        await new Promise(resolve => setTimeout(resolve, 400));
        const after = balloon.getBoundingClientRect();
        return { x: after.x - before.x, y: after.y - before.y, width: after.width - before.width };
    });
    assert.ok(Math.abs(fall.x) < 1 && Math.abs(fall.width) < 1 && fall.y > 10, JSON.stringify(fall));

    await page.keyboard.press('Escape');
    await page.getByRole('link', { name: 'Esci' }).click();
    await page.waitForURL(base + '/classifiche');
    await page.getByRole('heading', { name: 'Connessione assente' }).waitFor();
    // The page that was requested opens by itself once the connection returns.
    await page.context().setOffline(false);
    await page.locator('.main-nav a[href="/classifiche"][aria-current="page"]').waitFor();
}

(async () => {
    const browser = await chromium.launch({ args: ['--no-sandbox'] });
    try {
        await Promise.all([online(browser), offline(browser)]);
        console.log('Game checks passed');
    } finally {
        await browser.close();
    }
})();
