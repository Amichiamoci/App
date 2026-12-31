// Follows a new user through the emails sent by the Staff Panel, on the development stack.
// A second user then tries to reach the data of the first one.
const assert = require('node:assert/strict');
const { chromium } = require('playwright');

const base = 'http://localhost:8080';
const mail = process.env.MAIL_URL ?? 'http://mail:8025';
const email = `browser-${Date.now()}@example.invalid`;

/** Waits for the message and returns its link, changed to the address of the app inside its container. */
async function emailedLink(purpose, address = email) {
    for (let attempt = 0; attempt < 20; attempt++) {
        const search = await (await fetch(`${mail}/api/v1/search?query=${encodeURIComponent(`to:${address}`)}`)).json();
        for (const { ID } of search.messages) {
            const { HTML } = await (await fetch(`${mail}/api/v1/message/${ID}`)).json();
            const link = HTML.match(new RegExp(`https://localhost:8080/collegamento/#${purpose}=[0-9a-f]+`));
            if (link) return link[0].replace('https://localhost:8080', base);
        }
        await new Promise(resolve => setTimeout(resolve, 250));
    }
    throw new Error(`No ${purpose} email received`);
}

async function check(browser) {
    const context = await browser.newContext({ viewport: { width: 390, height: 844 } });
    const page = await context.newPage();
    page.setDefaultTimeout(8000);
    // The invitations have their own check in first-visit.cjs.
    await page.addInitScript(() => {
        localStorage.setItem('amichiamoci-login-prompt', 'shown');
        localStorage.setItem('amichiamoci-install-prompt', 'shown');
    });
    const errors = [];
    const sentUrls = [];
    page.on('pageerror', error => errors.push(error.message));
    page.on('request', request => sentUrls.push(request.url()));

    async function login(password) {
        await page.goto(base + '/accedi');
        await page.locator('#Form_Email').fill(email);
        await page.locator('#Form_Password').fill(password);
        await page.locator('#contenuto form[action="/accedi"] button').click();
    }

    // Registration
    await page.goto(base + '/crea-account');
    await page.getByText('Ho capito', { exact: true }).click();
    await page.locator('#Email').fill(email);
    await page.locator('#Password').fill('prima password');
    await page.locator('#contenuto form[action="/crea-account"] button').click();
    await page.getByText('Controlla la tua posta').waitFor();
    await login('prima password');
    await page.getByText('Accesso non riuscito').waitFor();

    // Confirmation signs the user in and leaves no token in the address.
    const registration = await emailedLink('register');
    await page.goto(registration);
    assert.equal(page.url(), base + '/collegamento/');
    await page.getByRole('button', { name: 'Conferma e accedi' }).click();
    await page.waitForURL(base + '/');
    await page.goto(base + '/account');
    await page.getByText(email).waitFor();
    assert.ok(sentUrls.every(url => !url.includes(registration.split('=')[1]) || url.includes('#')));

    // The session supports concurrent requests.
    const pages = await Promise.all(Array.from({ length: 12 }, () => page.request.get(base + '/iscrizioni')));
    for (const response of pages) {
        assert.equal(new URL(response.url()).pathname, '/iscrizioni');
        assert.match(await response.text(), /Aggiungi persona/);
    }

    // Changing the password ends the session.
    await page.goto(base + '/account/password');
    await page.locator('#OldPassword').fill('prima password');
    await page.locator('#Password').fill('seconda password');
    await page.getByRole('button', { name: 'Cambia password' }).click();
    await page.getByText('Accedi con la nuova password').waitFor();
    await login('seconda password');
    await page.waitForURL(base + '/');

    // Recovery revokes the open session, which another tab discovers on its next personal page.
    await page.goto(base + '/recupera-password');
    await page.locator('#Email').fill(email);
    await page.getByRole('button', { name: 'Invia il collegamento' }).click();
    await page.getByText('Se l’indirizzo è associato').waitFor();
    const recovery = await emailedLink('recover');
    const other = await browser.newContext();
    const otherPage = await other.newPage();
    await otherPage.goto(recovery);
    await otherPage.locator('#Password').fill('terza password');
    await otherPage.getByRole('button', { name: 'Salva la nuova password' }).click();
    await otherPage.getByText('Password aggiornata').waitFor();
    await page.goto(base + '/iscrizioni');
    await page.waitForURL('**/accedi?returnUrl=%2Fiscrizioni');

    // A used link explains itself.
    await otherPage.goto(recovery);
    await otherPage.locator('#Password').fill('quarta password');
    await otherPage.getByRole('button', { name: 'Salva la nuova password' }).click();
    await otherPage.getByText('Collegamento scaduto o già utilizzato').waitFor();
    await other.close();

    // The first profile is created with a document, then registered for the event and the edition.
    await login('terza password');
    await page.waitForURL(base + '/');
    await page.goto(base + '/iscrizioni/persona');
    await page.locator('#Form_FirstName').fill('Ada');
    await page.locator('#Form_LastName').fill('Prova');
    await page.locator('#Form_TaxCode').fill(taxCode());
    await page.locator('#Form_DocumentTypeId').selectOption({ index: 1 });
    await page.locator('#Form_DocumentExpiry').fill('2035-01-31');
    // The upload field refuses a file just above the limit in dev/.env.
    await page.getByText('al massimo 16 MB ciascuno e 47 MB in tutto').waitFor();
    await page.locator('input[type=file]').first().setInputFiles(
        { name: 'grande.pdf', mimeType: 'application/pdf', buffer: Buffer.alloc(16 * 1024 * 1024 + 1) });
    await page.locator('.filepond--file-status-sub', { hasText: '16 MB' }).waitFor();
    await page.locator('.filepond--action-remove-item').click();
    await page.locator('.filepond--item').waitFor({ state: 'detached' });
    // The document is a photo of each side.
    const photo = await page.screenshot({ type: 'jpeg' });
    await attach(page, [
        { name: 'fronte.jpg', mimeType: 'image/jpeg', buffer: photo },
        { name: 'retro.png', mimeType: 'image/png', buffer: await page.screenshot() }
    ]);
    // The browser stops the form until the privacy statement is acknowledged.
    await page.getByRole('button', { name: 'Salva anagrafica' }).click();
    await page.getByText('Conferma di aver letto l’informativa sulla privacy.').waitFor();
    const statement = page.getByRole('link', { name: 'informativa sulla privacy' });
    assert.deepEqual([await statement.getAttribute('href'), await statement.getAttribute('target')], ['/privacy', '_blank']);
    await page.locator('#Form_PrivacyRead').check();
    await page.getByRole('button', { name: 'Salva anagrafica' }).click();
    await page.getByRole('button', { name: 'Conferma' }).click();
    await page.getByText('Dati anagrafici salvati').waitFor();
    await page.getByText('Documento: presente').waitFor();

    await page.getByRole('link', { name: 'Iscrivi · Ada Prova' }).click();
    await page.locator('#Form_ParishId').selectOption({ index: 1 });
    await page.locator('#Form_ShirtSize').selectOption({ index: 1 });
    await page.locator('#Form_PrivacyRead').check();
    const save = async () => {
        await page.getByRole('button', { name: 'Salva iscrizione' }).click();
        await page.getByRole('button', { name: 'Conferma' }).click();
    };
    const word = { name: 'certificato.docx', mimeType: '', buffer: Buffer.from('PK\x03\x04synthetic word/document.xml', 'latin1') };
    await attach(page, [word, { name: 'foto.jpg', mimeType: 'image/jpeg', buffer: photo }]);
    await save();
    await page.getByText('Un documento Word va allegato da solo').waitFor();
    await attach(page, [{ name: 'rotto.jpg', mimeType: 'image/jpeg', buffer: Buffer.from('not an image') }]);
    await save();
    await page.getByText('Non è stato possibile leggere gli allegati').waitFor();
    await attach(page, [word]);
    await save();
    await page.getByText('Iscrizione di Ada Prova salvata').waitFor();
    await page.getByText('Iscrizione presente').waitFor();

    await page.goto(base + '/eventi');
    const signup = page.locator('a[href$="/partecipa"]').first();
    if (await signup.count()) {
        await signup.click();
        await page.locator('#Form_Attendees').fill('2');
        await page.locator('#contenuto form[action$="/partecipa"] button').click();
        await page.getByText('registrata').waitFor();
    }

    await checkIsolation(browser, page);

    // Logout
    await page.goto(base + '/account');
    await page.getByRole('button', { name: 'Esci' }).click();
    await page.waitForURL(base + '/');
    await page.goto(base + '/iscrizioni');
    await page.waitForURL('**/accedi?**');
    assert.deepEqual(errors, []);
    console.log('Account checks passed');
}

/** Confirms with the real Staff Panel that another user cannot see or change the person added by the first one. */
async function checkIsolation(browser, page) {
    await page.goto(base + '/iscrizioni');
    const edit = await page.locator('a[href^="/iscrizioni/persona/"]').first().getAttribute('href');
    const id = edit.split('/').pop();

    const address = `other-${email}`;
    const context = await browser.newContext();
    const other = await context.newPage();
    other.setDefaultTimeout(8000);
    await other.goto(base + '/crea-account');
    await other.getByText('Ho capito', { exact: true }).click();
    await other.locator('#Email').fill(address);
    await other.locator('#Password').fill('altra password');
    await other.locator('#contenuto form[action="/crea-account"] button').click();
    await other.getByText('Controlla la tua posta').waitFor();
    await other.goto(await emailedLink('register', address));
    await other.getByRole('button', { name: 'Conferma e accedi' }).click();
    await other.waitForURL(base + '/');

    assert.equal((await page.goto(base + edit)).status(), 200);
    for (const path of [edit, `/iscrizioni/iscrivi/${id}`]) {
        assert.equal((await other.goto(base + path)).status(), 404, path);
    }
    await other.goto(base + '/iscrizioni');
    assert.doesNotMatch(await other.locator('#contenuto').textContent(), /Ada Prova/);
    await other.getByText('Non ci sono ancora persone che puoi gestire.').waitFor();

    // A valid form of the second user, changed by hand to reach the person of the first one.
    const token = await other.goto(base + '/account')
        .then(() => other.locator('form[action="/esci"] input[name=__RequestVerificationToken]').inputValue());
    for (const path of [edit, `/iscrizioni/iscrivi/${id}`]) {
        const answer = await other.request.post(base + path, { form: { __RequestVerificationToken: token, 'Form.FirstName': 'Altro' } });
        assert.equal(answer.status(), 404, path);
    }
    await context.close();
}

/** Chooses files and waits until the upload field has accepted all of them. */
async function attach(page, files) {
    await page.locator('input[type=file]').first().setInputFiles(files);
    await page.locator('.filepond--item').nth(files.length - 1).waitFor();
    assert.equal(await page.locator('.filepond--item[data-filepond-item-state*="invalid"]').count(), 0);
}

/** Builds a valid synthetic tax code for a birth date in Rome, varying the letters so that each run is unique. */
function taxCode() {
    const letters = Array.from({ length: 6 }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join('');
    const code = `${letters}90A01H501`;
    const odd = [1, 0, 5, 7, 9, 13, 15, 17, 19, 21, 2, 4, 18, 20, 11, 3, 6, 8, 12, 14, 16, 10, 22, 25, 24, 23];
    const sum = [...code].reduce((total, char, index) => {
        const value = /\d/.test(char) ? Number(char) : char.charCodeAt(0) - 65;
        return total + (index % 2 === 0 ? odd[value] : value);
    }, 0);
    return code + String.fromCharCode(65 + sum % 26);
}

(async () => {
    const browser = await chromium.launch({ args: ['--no-sandbox'] });
    try {
        await check(browser);
    } finally {
        await browser.close();
    }
})();
