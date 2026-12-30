// The offline page replaces the requested one, so reloading opens what the user wanted.
async function reloadWhenConnected() {
    try {
        // Browsers report a connection as soon as they join a network, even if the server is still out of reach.
        await fetch('/health/live', { cache: 'no-store' });
        location.reload();
    } catch {
        // Still offline: wait for the next event or for the user to try again.
    }
}

window.addEventListener('online', reloadWhenConnected);
window.addEventListener('pageshow', event => {
    // The browser may restore this page after the game, when the connection is already back.
    if (event.persisted) {
        reloadWhenConnected();
    }
});
