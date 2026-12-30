// Asks a new visitor one thing at a time: cookies first, then login, then installation.
import * as CookieConsent from 'vanilla-cookieconsent';
import '@khmyznikov/pwa-install';

const install = document.querySelector('pwa-install');
// The server adds this dialog only for guests.
const login = document.getElementById('login-dialog');

// Chrome names the Android app as the referrer of the first page that it opens.
// Keep that fact for this tab only, because the app shares its storage with the browser.
const { androidApp } = document.body.dataset;
if (androidApp && document.referrer.replace(/\/$/, '') === `android-app://${androidApp}`) {
    try {
        sessionStorage.setItem('amichiamoci-android', 'true');
    } catch {}
}

/** True in the installed web app and in the Android app, even while Android has not verified it. */
function insideApp() {
    try {
        if (sessionStorage.getItem('amichiamoci-android')) return true;
    } catch {}
    return install.isUnderStandaloneMode || matchMedia('(display-mode: fullscreen), (display-mode: minimal-ui)').matches;
}

/** Returns true once per browser, and never when storage is disabled, to avoid repeating a question on every page. */
function firstTime(prompt) {
    const key = `amichiamoci-${prompt}-prompt`;
    try {
        if (localStorage.getItem(key)) return false;
        localStorage.setItem(key, 'shown');
        return true;
    } catch {
        return false;
    }
}

/** Shows the next question unless another one is open or the user is filling in a form. */
export function showNextPrompt() {
    if (!CookieConsent.validConsent() || login?.open || document.querySelector('#contenuto form[method="post"]')) {
        return;
    }
    if (login && firstTime('login')) {
        login.showModal();
    } else if (install?.isInstallAvailable && !insideApp() && firstTime('install')) {
        install.showDialog();
    }
}

/** Reveals the installation buttons only where they can work. */
export function updateInstallButtons() {
    for (const button of document.querySelectorAll('[data-install]')) {
        button.hidden = !install?.isInstallAvailable || insideApp();
    }
}

login?.addEventListener('close', showNextPrompt);
install?.addEventListener('pwa-install-available-event', () => {
    updateInstallButtons();
    showNextPrompt();
});
document.addEventListener('click', event => {
    if (event.target.closest('[data-install]')) install?.showDialog(true);
});
