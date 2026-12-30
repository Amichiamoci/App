import * as CookieConsent from 'vanilla-cookieconsent';
import { showNextPrompt } from './prompts.js';

// Keep this list aligned with the cookies set by the server and by Google.
const cookies = [
    ['__Oltre-tutto-tutt-altro', 'Mantiene l’accesso al tuo account.', 'Fino a 31 giorni'],
    ['.AspNetCore.Antiforgery', 'Protegge i moduli da invii non autorizzati.', 'Sessione'],
    ['.AspNetCore.Mvc.CookieTempDataProvider', 'Mostra una sola volta la conferma di un’operazione.', 'Sessione'],
    ['__Amichiamoci-External, .AspNetCore.Correlation, .AspNetCore.OpenIdConnect.Nonce', 'Completano l’accesso con Google, GitHub o Facebook.', 'Pochi minuti'],
    ['banner', 'Riduce il riquadro della pagina iniziale se l’hai già visto da poco.', '1 giorno'],
    ['cc_cookie', 'Ricorda la tua scelta sui cookie.', '6 mesi'],
    ['_GRECAPTCHA', 'Impostato da Google nella pagina di accesso, se è attiva la protezione dai bot.', '6 mesi']
];

CookieConsent.run({
    // The notice also applies in browsers that expose WebDriver for accessibility and testing.
    hideFromBots: false,
    onConsent: showNextPrompt,
    categories: { necessary: { enabled: true, readOnly: true } },
    language: {
        default: 'it',
        translations: {
            it: {
                consentModal: {
                    title: 'Cookie e preferenze',
                    description: 'Usiamo solo cookie e memoria locale necessari per l’accesso, la sicurezza e le preferenze dell’app. Non usiamo cookie di tracciamento o pubblicità.',
                    acceptAllBtn: 'Ho capito',
                    showPreferencesBtn: 'Dettagli',
                    footer: document.querySelector('[data-privacy]').outerHTML
                },
                preferencesModal: {
                    title: 'Preferenze cookie',
                    closeIconLabel: 'Chiudi',
                    savePreferencesBtn: 'Chiudi e salva',
                    sections: [{
                        title: 'Funzioni essenziali',
                        description: 'La memoria locale conserva inoltre il tema scelto, gli inviti già mostrati, il record nel gioco dei palloncini e i file pubblici dell’app.',
                        linkedCategory: 'necessary',
                        cookieTable: {
                            headers: { name: 'Nome', purpose: 'Scopo', duration: 'Durata' },
                            body: cookies.map(([name, purpose, duration]) => ({ name, purpose, duration }))
                        }
                    }]
                }
            }
        }
    }
});
