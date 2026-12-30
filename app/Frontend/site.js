import '@tabler/core/dist/css/tabler.min.css';
import '@tabler/core/dist/css/tabler-socials.min.css';
import '@tabler/icons-webfont/dist/tabler-icons.min.css';
import 'filepond/dist/filepond.min.css';
import 'sweetalert2/dist/sweetalert2.min.css';
import 'vanilla-cookieconsent/dist/cookieconsent.css';
import '@fontsource/lilita-one/latin-400.css';
import './site.scss';
import './navigation.js';
import './email-link.js';
import './cookie-consent.js';
import { showNextPrompt, updateInstallButtons } from './prompts.js';
import italian from 'filepond/locale/it-it.js';
import $ from 'jquery';
import 'jquery-validation';
import 'jquery-validation-unobtrusive';
import 'jquery-validation/dist/localization/messages_it';
import Swal from 'sweetalert2';
import { create, registerPlugin } from 'filepond';
import validateType from 'filepond-plugin-file-validate-type';
import validateSize from 'filepond-plugin-file-validate-size';

registerPlugin(validateType, validateSize);
const uploads = new WeakMap();

// Shrinks the banner once it has been scrolled away, without moving what the visitor is reading.
const banner = new IntersectionObserver(entries => {
    for (const { target, isIntersecting, boundingClientRect } of entries) {
        if (!isIntersecting && target.isConnected && boundingClientRect.bottom <= 0) {
            banner.unobserve(target);
            const height = document.documentElement.scrollHeight;
            const top = scrollY;
            target.classList.add('compact');
            scrollTo({ top: top + document.documentElement.scrollHeight - height, behavior: 'instant' });
        }
    }
});

function initialize(root) {
    updateInstallButtons();
    showUpdate();
    banner.disconnect();
    const hero = root.querySelector('.hero:not(.compact)');
    if (hero) {
        banner.observe(hero);
    }
    $.validator.unobtrusive.parse(root);
    for (const input of root.querySelectorAll('[data-upload-files]')) {
        if (uploads.has(input)) {
            continue;
        }
        uploads.set(input, create(input, {
            ...italian,
            storeAsFile: true,
            allowReorder: true,
            maxFiles: Number(input.dataset.uploadFiles),
            maxFileSize: Number(input.dataset.uploadFileSize),
            maxTotalFileSize: Number(input.dataset.uploadTotalSize),
            // Show sizes in the same unit as the limits.
            fileSizeBase: 1024,
            // The accept attribute lists extensions too, because some systems do not know the media type of Word files.
            fileValidateTypeDetectType: async file => '.' + file.name.split('.').pop().toLowerCase(),
            labelIdle: 'Trascina i file oppure <span class="filepond--label-action">sfoglia</span>',
            labelFileTypeNotAllowed: 'Formato non accettato',
            fileValidateTypeLabelExpectedTypes: 'Scegli PDF, JPG, PNG, WebP o Word'
        }));
    }
}

document.addEventListener('DOMContentLoaded', () => initialize(document));
document.addEventListener('htmx:after:swap', ({ detail: { ctx } }) => {
    if (ctx.target.id === 'contenuto') {
        initialize(document.getElementById('contenuto'));
        showNextPrompt();
    }
});
document.addEventListener('htmx:before:cleanup', event => {
    const element = event.target;
    for (const input of element.querySelectorAll('input')) {
        uploads.get(input)?.destroy();
    }
});

const approvedSubmissions = new WeakSet();
const pendingSubmissions = new WeakSet();
document.addEventListener('submit', async event => {
    const form = event.target;
    if (event.defaultPrevented || !(form instanceof HTMLFormElement) || approvedSubmissions.delete(form)) {
        return;
    }
    const { confirm, captchaSiteKey } = form.dataset;
    if (!confirm && !captchaSiteKey) {
        return;
    }
    event.preventDefault();
    if (pendingSubmissions.has(form)) {
        return;
    }
    pendingSubmissions.add(form);
    try {
        if (confirm) {
            const result = await Swal.fire({
                title: confirm,
                icon: 'question',
                confirmButtonText: 'Conferma',
                cancelButtonText: 'Annulla',
                showCancelButton: true,
                focusCancel: true,
                buttonsStyling: false,
                customClass: { actions: 'gap-2', confirmButton: 'btn btn-primary', cancelButton: 'btn' },
                theme: document.documentElement.dataset.bsTheme
            });
            if (!result.isConfirmed) {
                return;
            }
        }
        if (captchaSiteKey) {
            const captcha = window.grecaptcha;
            if (!captcha) {
                throw new Error('reCAPTCHA non disponibile');
            }
            const response = await new Promise((resolve, reject) => {
                const timeout = setTimeout(() => reject(new Error('reCAPTCHA timeout')), 8000);
                captcha.ready(() => captcha.execute(captchaSiteKey, { action: 'login' })
                    .then(resolve, reject).finally(() => clearTimeout(timeout)));
            });
            form.elements['Form.Captcha'].value = response;
        }
        approvedSubmissions.add(form);
        form.requestSubmit(event.submitter);
        approvedSubmissions.delete(form);
    } catch {
        const error = form.querySelector('[data-captcha-error]');
        if (error) {
            error.hidden = false;
        }
    } finally {
        pendingSubmissions.delete(form);
    }
});

// Offers a new version of the app, which starts only when the visitor chooses to apply it.
let worker;
function showUpdate() {
    for (const button of document.querySelectorAll('[data-update-app]')) {
        button.hidden = !worker?.waiting;
    }
}
navigator.serviceWorker?.register('/sw.js').then(registration => {
    worker = registration;
    showUpdate();
    worker.addEventListener('updatefound', () => worker.installing?.addEventListener('statechange', showUpdate));
}).catch(() => {});
document.addEventListener('click', event => {
    if (event.target.closest('[data-update-app]')) {
        navigator.serviceWorker.addEventListener('controllerchange', () => location.reload(), { once: true });
        worker?.waiting?.postMessage({ type: 'SKIP_WAITING' });
    }
});
