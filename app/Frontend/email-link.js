// The Staff Panel emails links that end in "#register=…" or "#recover=…".
// The fragment never reaches a server log, so the page moves its token into the matching form.
const missing = document.querySelector('[data-email-link-missing]');
if (missing) {
    const [purpose, token] = location.hash.slice(1).split('=');
    // Remove the single-use token from the address bar and browser history.
    history.replaceState(null, '', location.pathname);
    const form = [...document.querySelectorAll('[data-email-link]')]
        .find(({ dataset }) => dataset.emailLink === purpose);
    if (form && token) {
        form.querySelector('[data-email-link-token]').value = decodeURIComponent(token);
        form.hidden = false;
        missing.hidden = true;
    }
}
