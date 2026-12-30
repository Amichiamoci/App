// The layout and the menu declare how htmx moves between pages. This module handles the exceptions and the gestures.
import 'htmx.org';
import 'htmx.org/dist/ext/hx-preload.js';

const isPage = ctx => ctx?.target?.id === 'contenuto';

// Errors and redirects, for example to the login, need a full page.
document.addEventListener('htmx:after:request', event => {
    const { ctx } = event.detail;
    if (isPage(ctx) && (!ctx.response.raw.ok || ctx.response.raw.redirected)) {
        event.preventDefault();
        location.assign(ctx.request.action);
    }
});
document.addEventListener('htmx:error', ({ detail: { ctx } }) => {
    if (isPage(ctx)) location.assign(ctx.request.action);
});

// Do not refresh what the visitor cannot see or is using.
document.addEventListener('htmx:config:request', event => {
    const { sourceElement, sourceEvent } = event.detail.ctx;
    if (sourceEvent.type === 'every' && (document.hidden || !navigator.onLine || sourceElement.contains(document.activeElement))) {
        event.preventDefault();
    }
});

// A new GET avoids resubmitting a form when the current page resulted from a POST.
function refresh() {
    location.replace(location.pathname + location.search);
}

let start;
function begin(event, point) {
    start = null;
    if (!point || event.target.closest('input, textarea, select, button, [contenteditable], [role="dialog"], dialog, venue-map, .filepond--root, #cc-main, pwa-install')) {
        return;
    }
    start = { x: point.clientX, y: point.clientY, top: scrollY <= 0 };
}
function finish(point) {
    if (!start) return;
    const dx = point.clientX - start.x;
    const dy = point.clientY - start.y;
    const top = start.top;
    start = null;
    if (getSelection()?.type === 'Range' || document.querySelector('form[data-dirty], .swal2-container, dialog:modal, dialog:popover-open')) return;
    if (top && scrollY <= 0 && dy > 90 && dy > 2 * Math.abs(dx)) {
        refresh();
    } else if (Math.abs(dx) > 65 && Math.abs(dx) > 2 * Math.abs(dy)) {
        const nav = document.querySelector('.main-nav');
        if (getComputedStyle(nav).position !== 'fixed') return;
        const links = [...nav.querySelectorAll('a')];
        const current = links.findIndex(link => link.matches('[aria-current="page"]'));
        if (current >= 0) links[current - Math.sign(dx)]?.click();
    }
}

document.addEventListener('input', ({ target }) => {
    if (target.form) target.form.dataset.dirty = '';
});
document.addEventListener('touchstart', event => begin(event, event.touches.length === 1 && event.touches[0]), { passive: true });
document.addEventListener('touchend', event => finish(event.changedTouches[0]));
document.addEventListener('touchcancel', () => start = null);
document.addEventListener('pointerdown', event => {
    if (event.pointerType !== 'touch') begin(event, event.isPrimary && event.button === 0 && event);
});
document.addEventListener('pointerup', event => {
    if (event.pointerType !== 'touch') finish(event);
});
