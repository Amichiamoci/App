// Load before the stylesheet so the saved Tabler mode applies on the first paint.
(() => {
    const system = matchMedia('(prefers-color-scheme: dark)');
    let choice = 'system';
    try {
        choice = localStorage.getItem('amichiamoci-theme') || 'system';
    } catch {
        // The system preference is still available when browser storage is disabled.
    }
    function applyTheme(value) {
        choice = ['light', 'dark'].includes(value) ? value : 'system';
        const dark = choice === 'dark' || choice === 'system' && system.matches;
        document.documentElement.dataset.bsTheme = dark ? 'dark' : 'light';
        document.querySelector('meta[name="color-scheme"]').content = choice === 'system' ? 'light dark' : choice;
        if (document.body) {
            document.querySelector('meta[name="theme-color"]').content = getComputedStyle(document.body).backgroundColor;
        }
        for (const button of document.querySelectorAll('[data-theme-choice]')) {
            button.setAttribute('aria-pressed', button.value === choice);
            button.classList.toggle('btn-primary', button.value === choice);
        }
    }
    applyTheme(choice);
    system.addEventListener('change', () => applyTheme(choice));
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-theme-choice]');
        if (!button) return;
        applyTheme(button.value);
        try {
            if (choice === 'system') {
                localStorage.removeItem('amichiamoci-theme');
            } else {
                localStorage.setItem('amichiamoci-theme', choice);
            }
        } catch {}
    });
    document.addEventListener('DOMContentLoaded', () => applyTheme(choice));
    // The page color is known only once the stylesheet has loaded.
    window.addEventListener('load', () => applyTheme(choice));
    window.addEventListener('storage', event => {
        if (event.key === 'amichiamoci-theme') {
            applyTheme(event.newValue);
        }
    });
})();
