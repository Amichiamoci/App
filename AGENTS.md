# AGENTS.md — Amichiamoci App

## 1. Mission and working rules

Build the next Amichiamoci App, a public non-commercial charity event PWA for participants, families and spectators, replacing PHP/Symfony at <https://github.com/Amichiamoci/App>. Organizers operate <https://github.com/Amichiamoci/Staff>.

Prioritize maintainability, simple deployment, mobile UX, privacy and low resource/JS use for ~1,000 users. Prefer libraries/framework features.

- Read this file, existing repository instructions and the relevant code before making changes. Preserve working features and established branding unless a requirement explicitly changes them. Inspect the legacy App's controllers, templates, translations, assets, authentication, data migration needs and PWA configuration before replacing them. Do not blindly reproduce obsolete API calls or security assumptions.
- Write the root `README.md` and `dev/DOCKER.md` in Italian. They are the only exceptions to the next rule.
- Write identifiers, source comments, developer documentation and commit messages in English; all user-visible UI, validation, errors, emails, prompts and accessibility labels must be in Italian (`it-IT`).
- Never write "Staff" alone, because it also means the people who organize the event.
  Write "Staff API" for requests, sessions, data and errors, with the `StaffApi` prefix in identifiers.
  Write "Staff Panel" for the application itself, such as its emails, its Drive and its container.
  In Italian, write "Portale Staff" for the application and "organizzatori" for the people.
- In Markdown prose and source code comments, keep each sentence on one source line and let the editor wrap it visually.
  Start a new source line after each sentence.
  Consecutive very short sentences may share a line.
- Use one executable statement or CSS declaration per source line.
- In HTML and Razor, place element content on a separate indented line between its opening and closing tags.
- When the attributes of a tag take several lines, indent them by four spaces.
  If the tag name has one or two characters, such as `a`, `i`, `li` or `h1`, keep the first attribute on the line of the tag and align it with the others, as in `<a  href="…"` and `<h1 class="…"`.
- Keep MVC models, form inputs, view models and their data types in `app/Models/`.
- Make small tested changes; avoid unrelated rewrites, unrequested features and speculative abstractions. Document decisions/blockers; report only tests actually run.
- Do not modify the Staff Panel repository or its production data. If a required feature is not supported by the contract, document the gap and request a change in the Staff Panel instead of inventing routes, fields or behavior.

## 2. Mandatory Staff API contract synchronization

**The live specification is authoritative:**

- Human-readable: <https://github.com/Amichiamoci/Staff/blob/main/Api/README.md>
- Raw Markdown: <https://raw.githubusercontent.com/Amichiamoci/Staff/main/Api/README.md>

Contract reviewed 2026-12-27; summaries below are guidance, not a frozen specification.

Fetch `main` Api/README.md at the start of API-related sessions, before API changes/releases and at least weekly during development. Update clients, DTOs, fixtures, UI and tests together. Coordinate breaking changes; if unavailable, report and use last verified contract. Optional CI drift checks report, never rewrite. No runtime spec fetches.

## 3. Architecture and fixed stack

Use .NET 11 STS / C# 15 (`net11.0`), ASP.NET Core MVC, Razor and Kestrel. The app has no database and no local accounts. Framework-dependent build; official `sdk:11.0` and `aspnet:11.0` images, stable Microsoft 11.0.x packages; follow .NET 11 docs. Keep the main application a modular monolith. The PHP file service is the only initially required companion application. Use internal HTTP with typed `HttpClient`; a Unix domain socket carrying HTTP is an optional later optimization if supported by both sides. PHP-FPM's FastCGI socket is not an HTTP server. Do not introduce a custom socket protocol, gRPC, a message broker, Kubernetes or other complexity without a demonstrated need.

| Area | Selection |
| --- | --- |
| Rendering | MVC views for pages and fragments, statically rendered Razor components for the reusable pieces inside them; no Blazor circuits, which would tie a browser to one instance |
| Styling | Open-source Tabler (Bootstrap 5 included); no separate duplicate Bootstrap bundle |
| DOM / events | jQuery 3.x, latest tested compatible security-patched release |
| Partial requests | htmx 4.x |
| Icons | Tabler Icons webfont (`@tabler/icons-webfont`), self-hosted |
| Forms | jQuery Validation + Microsoft jQuery Unobtrusive Validation |
| Dialogs | SweetAlert2 |
| Uploads | FilePond (open-source plugins only) |
| Maps | Leaflet with OpenStreetMap tiles |
| PWA | Workbox and `@khmyznikov/pwa-install` |
| Consent | `vanilla-cookieconsent` (Orest Bida) |
| Bot protection | Google reCAPTCHA v3 (login) |
| Optional widgets | Tom Select, Flatpickr, PhotoSwipe only if needed |
| Mail | Sent by the Staff Panel only |
| Authentication | ASP.NET Core cookies, OpenID Connect for Google and OAuth for GitHub, with a verified email, and for Facebook |
| Markdown | Markdig, for event descriptions written in the Staff Panel |
| Cache | `HybridCache` over an optional Redis container, for public Staff API answers |
| Request log | W3C logger of ASP.NET Core |
| Storage service | Supported PHP release + `richie314/simple-virtualfs` |
| Tests | xUnit, ASP.NET Core integration tests, PHP tests, Playwright for critical browser flows |

Pin stable supported NuGet/npm/Composer dependencies; no floating `latest` at runtime. Use npm and a minimal build-time asset pipeline (esbuild/Vite only if needed); no production Node.js. Self-host fonts, CSS, JS, icons and PWA assets. No CDN scripts except official reCAPTCHA; no React, Vue, Angular, SPA, DataTables or paid UI kits. Avoid MediatR, AutoMapper, CQRS, generic repositories and unnecessary layers.

Monorepo: `app/` (ASP.NET Components, Configuration, Controllers, Models, Services, Views, Frontend, wwwroot), `fs-microservice/` (PHP Composer, public entrypoint, src, tests). Root solution, `tests/` (`Services`, `Website`, `Security`, `Support` and `browser`), `docs/`, `.vscode/`, `dev/docker-compose.yml`, `dev/.env`, `LICENSE.md`. Per-service Dockerfiles and lockfiles.
Take the Amichiamoci logos unmodified from the `app/Frontend/logos` submodule (<https://github.com/Amichiamoci/Loghi>, under its own license), list the ones in use in `app/Frontend/build.mjs`, and never copy them into `app/wwwroot`.
The build only shrinks the edition logos, which the balloon game in `app/wwwroot/palloncini.html` uses online and offline.
No separate repos or `src/` wrapper.

Run any number of app instances, possibly on different servers and without sticky sessions.
Keep no state in the app container: any instance must be able to serve any request.
Its only volume is `/amichiamoci/logs`, for the rotating log of the received requests.
Declare with `VOLUME` in each Dockerfile every folder that must outlive the container, and describe it in the README.
Share the same `DataProtection__Secrets` values across all instances.
Mount a dedicated upload volume only in VirtualFS for local storage.
Send uploads from the app to VirtualFS over private HTTP and keep temporary files private to the processing service.
In both images, listen on port 8080 and run as the unprivileged `amichiamoci` user, with explicit filesystem permissions.
Provide suitable container build files, health checks and graceful shutdown.
Provide development Docker Compose in `dev/` for local integration of both services, with internal HTTP, health checks, persistent development storage and sample environment variables.
Use plain HTTP in development and publish the app on localhost port 8080, phpMyAdmin on 8081 and the Mailpit inbox on 8025.
Keep the Staff Panel, MariaDB, VirtualFS and Redis private.
Production proxy and orchestration remain the maintainer's responsibility.

## 4. Authentication and accounts

The Staff Panel stores the accounts, verifies passwords and email addresses, and sends every account email.
The app authenticates users with external providers, forwards password forms to the Staff API and keeps the resulting session in a cookie.
Do not add a database, a local user store, password hashing or an email sender to the app.

- Identify a user only by the normalized email returned by the Staff API. Read any other information from the Staff API when a page needs it.
- Register each external provider only when its client ID and secret are configured. Never expose credentials.
- Send `trusted_source=OpenID` only for an address that the provider states is verified. Use OpenID Connect where the provider supports it.
  Facebook has no field that marks an address as verified, but the maintainer has established that it requires users to confirm their email, so treat every address it returns as verified, like those from Google and GitHub.
  Do not add other providers that cannot confirm the address.
- The Staff API links accounts by verified email, so there is no provider linking in the app.
- Provide registration, emailed confirmation, login, logout (POST/antiforgery), password recovery, reset and change. Give the same answer for known and unknown addresses.
- Supply `Application__PublicBaseUrl` for emailed links, never a value from the request. Links open `/collegamento`, where a script moves the token from the URL fragment into a form and clears the address. Never log these tokens.
- Report the validated client IP on login and verification. Never retry account requests automatically.
- All users have equal application permissions: no roles, admin dashboard or bans. Ignore the Staff Panel administrator indicator. Enforce ownership of records and documents.
- Public event information is accessible to guests; personal screens and mutations require login.
- Rate-limit account forms by client address. The limit applies within each instance, so configure a global limit on the production proxy when running several.

### Login bot protection

Verify password-login POSTs with Google reCAPTCHA v3 whenever its site and secret keys are configured, in every environment. Without keys, skip the check and log a startup warning outside development; refuse to start with only one key. Use its official script only on login pages, execute on submit (`login` action), and verify each token server-side before authentication. Validate success, expected action, hostname, freshness and configurable score (initially 0.5); reject replay, missing/invalid tokens, quota errors and low scores. Fail safely on outages, with Italian retry/help messaging; keep rate limits. Do not require CAPTCHA on cookie renewal or OAuth callbacks. Use typed options (`Recaptcha__SiteKey`, `Recaptcha__SecretKey`, `Recaptcha__MinimumScore`), server-only secret, and separate keys for development. Follow current <https://developers.google.com/recaptcha/docs/v3> and Google Cloud requirements.

### Persistent sign-in (critical)

The authentication cookie is the only session store.
It contains the user's email and Staff API session, encrypted and authenticated by ASP.NET Core Data Protection.
Any instance must be able to resume the user from that cookie alone.

- Issue a persistent, Secure, HttpOnly, host-only, `SameSite=Lax` cookie for all sign-in flows.
- Default to 30 days without sliding renewal, because a Staff API session ends 31 days after sign-in regardless of activity.
- Derive the Data Protection keys from `DataProtection__Secrets`. The first secret protects new data and the others remain readable, which allows a gradual rotation.
- When the Staff API refuses a session with HTTP 403, clear the cookie and ask for a new login.
- Valid cookies must survive container replacement, server restarts and a change of instance. Test this with separate instances that share only their configuration.
- Do not use server memory, Redis or local files for authentication tickets, TempData, antiforgery or OAuth state.

## 5. Staff API integration

Implement a single typed Staff API client (`IApiClient`, DTOs and typed results), with base URL and app token supplied via protected configuration. Controllers use application services/view models, not raw HTTP calls. Follow the current Api/README.md for every route, parameter, schema and validation rule.

Contract essentials: require the HTTP or HTTPS installation URL and `App-Bearer` token at startup.
Use HTTPS outside trusted private networks.
Only the account routes send an email address. The other personal routes use the Staff API session.
Use the protected Staff API session for personal GET queries and POST forms. Use URL-encoded form bodies for documented POST operations. Respect installation URL prefixes, exact parameter names, nullable fields, integer IDs, omitted optional fields and JSON response shapes. Treat status codes as the basis for error handling, including non-JSON route errors. Read the current date and time from the container clock with `DateTime.Now` and `DateTime.Today`: the image sets `TZ=Europe/Rome`, so do not convert time zones in code. Do not leak upstream errors containing sensitive details. Use `DateOnly`/`TimeOnly` as appropriate and test DST.

### Feature-to-route map (verify against current Api/README.md)

| Feature | Staff API |
| --- | --- |
| Password and OpenID login | `POST /api/login` |
| Registration and confirmation | `POST /api/register`, `POST /api/verify` |
| Password recovery, reset and change | `POST /api/recover_password`, `POST /api/reset_password`, `POST /api/change_password` |
| Edition, registration configuration, venues, storage | `GET /api/edition` |
| Live scores | `GET /api/live_matches` |
| Parish standings | `GET /api/leaderboard` |
| Competitions | `GET /api/tournaments` |
| Competition rankings | `GET /api/tournament_standings` |
| Match list and filters | `GET /api/matches` |
| Parish's matches today | `GET /api/today_matches` |
| Personal team membership | `GET /api/my_teams` |
| Personal matches | `GET /api/my_matches` |
| Teams and parish fixtures | `GET /api/teams`, `GET /api/parish_matches` |
| Managed people with their registration (replaces `people` and `participants`) | `GET /api/my_data` |
| Scheduled events and signup | `GET /api/events`, `POST /api/register_event` |
| Create/edit personal record | `POST /api/save_person` |
| Create/update registration | `POST /api/save_participant` |

Never fabricate unsupported API actions (e.g. deletion, cancellation, payments, document listing or live match status). As of review, the live route is a schedule-based window, not proof a match is actively being played; label it appropriately and display the scores as supplied. The Staff API server is authoritative for profile access, current edition and registration eligibility. It is not enough for the UI to hide a button: verify authorization and current state on every mutation.

### Reliability and caching

Use `IHttpClientFactory`, cancellation tokens, bounded timeouts, configurable retry/backoff for safe read operations and graceful failure messages. Never indiscriminately retry writes, uploads or login reports. For ambiguous write outcomes reconcile with a fresh authorized lookup where possible. Treat malformed responses, or ones without a required field, as errors and not as empty lists. Ignore the fields that the app does not know, so that the Staff Panel can be updated first. Handle expired/revoked tokens as server configuration problems; don't log the token or tell users their own credentials are wrong.

Cache only the public answers of the Staff API, in Redis, and only when `Cache__Redis` is set.
Without Redis, or while it is unreachable, the app must read everything from the Staff API and keep working.
In `ApiClient`, read information that rarely changes with `Info` and matches or standings with `Results`: each has a configurable lifetime, and concurrent reads share one call.
Read routes that need a session with `Get`, which never uses the cache, and never store failures, personal data or secrets.
Pass `fresh: true` where a form or a health check depends on the current state.
Do not add a second cache in the memory of the app, because instances would show different data.

During outages, show a useful Italian error state and distinguish last-known public data with a timestamp from current data. Do not show a failed load as zero scores, no registrations or an empty profile list. Never replay offline registration or file-upload mutations automatically.

## 6. Mobile-first product design and main pages

Phone experience comes first. Preserve existing branding and approved assets; use Tabler with minimal custom CSS, legible typography and compact sports cards. Aim for WCAG 2.2 AA, labelled controls, keyboard/focus support, accessible dialogs, reduced motion, safe areas, 44px touch targets and no horizontal overflow down to 320 CSS pixels. Never rely only on color for status. Prefer bottom navigation on mobile and a responsive desktop navbar, not a desktop sidebar on phones. Proposed navigation: **Home**, **Partite**, **Classifiche**, **Iscrizione**, **Account** (login, theme dialog, map, privacy, install, credits). Adjust grouping if needed, keeping primary workflows accessible. All UI in Italian.

Define labels, input types, limits and messages with data annotations on the form model, and bind fields in `.cshtml` views with `asp-for`, `asp-items` and `asp-validation-for`.
Tag helpers do not run in `.razor` components, so never put a model-bound form in one.
Use `Views/Shared/EditorTemplates` for fields that need more than one element.
Never explain in the interface how the Staff Panel or VirtualFS work, for example that uploaded files are merged.
State only what users need, such as the accepted file types and sizes, and let each error say why something was refused.
Require the acknowledgement of the privacy statement to add a person or to register one, and check it on the server too.
At the top of the form of a registered person, show only the first six characters of the tax code, with the age or a warning when the code is not valid.
Use Bootstrap floating labels for supported form controls and semantic text colors for status cues.
Keep status text explicit in Italian and use theme-aware emphasis colors for contrast.
Keep the home page banner small, and smaller still for visitors who saw it in the last day or scrolled past it.
On phones, show the footer only on the pages whose content has the `data-show-footer` attribute.
Show the social accounts in the footer only when their `SocialLinks__…` addresses are configured, with no default.
Redirect `/privacy` to the configured site and serve `/crediti` with build-generated licenses.
Mark every page that guests can read with `[PublicPage(description)]`, which feeds the page metadata, and add `[SitemapInclude]` when its address has no parameters.
Sidio.Sitemap.AspNetCore generates `/sitemap.xml` on request; list the values of parameterized public pages in `app/Services/EditionSitemapNodes.cs`.
Derive every page controller directly from `Controller`, because the library ignores the others, and share helpers through `PageExtensions`.
Never mark a page that shows personal data.
Write `robots.txt` and `llms.txt` by hand in `app/wwwroot`, and update them when a private or public page is added.

### Visual identity and themes

Support light, dark and automatic (system) themes using Tabler's native color modes and shared CSS variables. Default to system preference; expose an Italian theme selector, persist the choice locally, and apply it before first paint without flashing. Match browser/PWA chrome and map controls to the active theme where supported. Test dialogs, forms, icons, scores, validation and all third-party widgets in both themes.

The app belongs to a church and charity event, so every page should inspire fun and joy.
Take the look from the logo: its palette, the rounded display font for headings, thick outlines and slightly tilted colored blocks.
Avoid plain gray layouts, corporate dashboards and excessive gradients.
Use the `tone-…` classes of `app/Frontend/site.scss` for these colors, because each one pairs a readable text color and a contrasting icon color with a dark theme variant.
Keep the backgrounds of the dark theme blue, never purple.
The area of a sport is always "Calcio", "Pallavolo" or "Basket", and the `Sport` record in `app/Models/StaffApi/Sport.cs` gives each one its icon and color.
Keep accessible contrast, explicit labels and still pages for users who prefer reduced motion.

### Home — primary landing page

- Show current edition/year/motto, registration availability and quick actions; handle no edition. No hardcoded years, parishes, sports or IDs.
- Prioritize live/near-current matches, teams, sport, time, venue, scores and forfeits. Never infer match completion/winner from scores alone.
- For authenticated users show today's matches of their managed people's teams, using the personal matches route, using the container date and deduplicating by match ID. Put this section before the live matches when it has any match. Annotate relevant people/teams if helpful. Parish-wide fixtures are a separate feature, not a substitute. Show guest/no-team states.
- Link to registration, fixtures, rankings and map. Provide loading/empty/error states and last refresh time. Refresh live fragments with the htmx `every` trigger (configurable, initially 30s), only when visible/online; avoid overlapping requests or disrupting focus/scroll. No SignalR/WebSockets initially.

### Partite and Classifiche

Give each tournament a single page with both its standings and its matches.
Provide schedules/results with mobile-friendly filters for day, tournament and relevant team/parish where supported; today shortcut, personal/all fixtures, venue and map links. Preserve filter URLs where appropriate. Show pending schedule as `Da definire`, handle nulls and forfeits, respect string scores. Join tournaments/venues using official IDs. Display parish and competition standings in authoritative ordering; handle unavailable points/statistics. Use cards or responsive basic tables, no DataTables.

### Iscrizione — Anagrafica and registrations (authenticated)

List manageable people (including guardianship-linked profiles) and current-edition registration status; join by IDs. Actions: `Aggiungi persona`, `Modifica anagrafica`, `Iscrivi` / `Modifica iscrizione` where allowed. Show existing registrations when closed. Separate profile editing from registration, populate choices from event data, enforce required/immutable fields, preserve omitted existing documents/certificates on updates and respect guardian eligibility. Verify every person/guardian ID against managed records and upstream rules. Use confirmation for sensitive submissions and Italian validation/closed/ask-the-organizers errors. No invented cancel/delete feature or browser-controlled email.

### Mappa — venues

Leaflet markers from Staff API fields with valid coordinates; show name, address and related matches if useful. Provide address list/fallback for missing coordinates or offline tiles; optional directions links. No automatic geolocation. Escape popups; initialize lazily, call `invalidateSize` when shown. Use the OpenStreetMap public tiles, with the address and attribution hardcoded in `app/Frontend/map.js`, and obey <https://operations.osmfoundation.org/policies/tiles/>.
Send the referrer with each tile request, show the attribution on the map and never prefetch tiles or store them for offline use.
In automated tests, answer the tile requests locally.
The tile servers receive network information even without cookies.

### Account and information

Provide account flows, privacy/cookie information and preferences, install help, credits/licenses and approved event contact details. Do not fabricate legal text or contact details. Document account deletion/data-request workflow for organizer approval; no invented Staff API deletion routes.

## 7. Frontend implementation conventions

Everything that an action returns is a `.cshtml` file in `app/Views/<Controller>/`, named after the action, with a strongly typed model and its title in `ViewData["Title"]`.
Parts of a single page and htmx fragments are partial views in the same folder, whose names start with an underscore.
A Razor component in `app/Components/` is a reusable or repeated piece of interface, such as a card, with typed parameters and the logic to display them.
Embed it with `<component type="typeof(PersonCard)" render-mode="Static" param-Person="person" />`, and never return one from an action.
Before writing JavaScript, look for a way to do the same with Razor, an htmx attribute or an HTML feature such as `popover`, `details` and `dialog`.

Use ASP.NET model binding, data annotations and server validation as the authority. Prefer declarative htmx (`hx-get`, `hx-post`, `hx-target`, `hx-swap`, `hx-trigger`) over AJAX handlers. Preserve usable ordinary form submissions and links when practical. Use jQuery for DOM glue and shared behavior; Bootstrap/Tabler handles component mechanics. Do not write per-page boilerplate JavaScript when a library or shared component can handle it.

Create a small shared initialization module, executed once on page load and safely after htmx swaps. Re-parse unobtrusive validation for newly inserted forms, initialize widgets idempotently, dispose removed maps/widgets, and avoid repeated event listeners. Prefer declarative `data-*` options and event delegation. Submit forms that change data as ordinary requests with their antiforgery field, never through htmx. Use safe redirect handling for expired authentication, and consistent success/error responses for partial forms. Disable htmx history snapshots for private pages and avoid sensitive URL query strings. The layout enables `hx-boost` for the links and search forms of every page except the account ones, and htmx replaces only `#contenuto` and the current item of the menu.
Add `hx-boost="false"` to every form that uses POST, and to links that need a full page, such as those to the login or to a file.

Use small Tag Helpers or partials for icons, match cards, alerts, empty states, confirmation dialogs, upload controls and common forms only when repetition justifies them. Keep wrappers transparent and avoid reinventing Bootstrap. Write Tabler icons as `<i class="icon ti ti-home" aria-hidden="true"></i>`, with a name from <https://tabler.io/icons>, and do not add wrapper components or lists of names. Keep the icons of the navigation menus monochrome and color the others to highlight content.
Show the social accounts and the login services with the colors of their brands. Include text labels or accessible names.

Use SweetAlert2 for destructive/important confirmations and toasts; accessible inline errors remain necessary. FilePond provides the upload UI, progress, preview and input validation. Only enable compatible open-source plugins. Client validation is convenience, not a security control. Choose normal multipart submission first for small PDFs if that reduces state complexity; add asynchronous/chunked uploads only if justified, with appropriate ownership and expiry. Do not retain sensitive previews after leaving a form or signing out.

## 8. PWA and installation UX

Use Workbox to generate/manage a service worker and precache revisioned public static assets. Serve a valid manifest with stable app ID, app names, Italian description, scope/start URL, `standalone` display, theme/background colors, 192/512px icons, maskable icons and appropriate Apple touch icon. Use real existing branding; do not replace it arbitrarily. Serve HTTPS in production. Test the installed experience on Android Chromium, iOS Safari and desktop browsers.

Use MIT [`@khmyznikov/pwa-install`](https://github.com/khmyznikov/pwa-install) in the shared layout for detection, prompts and platform instructions. Keep the manual mode, because `app/Frontend/prompts.js` decides when to show it. No custom `beforeinstallprompt` or UA detection. Test actual browsers; native install requires interaction/support, Safari may need manual Add to Home Screen. No guaranteed install or cross-browser detection.

Ask a new visitor one thing at a time: cookie notice, then an invitation to log in for guests, then an invitation to install.
Show each invitation once per browser, never over a form, and keep `Accedi` and `Installa l’app` available on the pages.
Never invite to install inside the installed app or the Android app.

The site is also packaged as an Android app (Trusted Web Activity) outside this repository.
Its package name and certificate fingerprints come from `Android__PackageName` and `Android__CertificateFingerprints`, which enable `/.well-known/assetlinks.json` and the related application in the manifest.
Recognize it from the display mode or the `android-app://` referrer of that exact package, and remember it only for the current tab because the app shares its storage with Chrome.
Keep at most four manifest shortcuts, each with a PNG icon of at least 96 pixels.

Offline policy: precache static assets and a generic Italian offline page; network-only for reCAPTCHA, authenticated HTML, auth routes, account details, Staff API-derived personal responses, uploads, mutations and documents. Do not use a broad runtime cache rule that captures them. Public schedules/results may get a deliberately scoped bounded offline cache only if useful, with stale indicators and no personal/secret data. No service-worker precaching of map tiles against provider policy. Clear any user-specific client state on logout, do not cache sensitive responses in browser history/local storage, and use `Cache-Control: no-store` for sensitive responses. Apply service-worker update prompts without interrupting uploads or forms. Test first load, offline behavior, updates and logout/account switching.

## 9. File handling: PHP VirtualFS service (mandatory)

Reuse the pinned Composer package `richie314/simple-virtualfs` for canonical paths, storage adapters and encryption.
Use the official PHP-FPM Alpine base image and run PHP’s built-in HTTP server as the VirtualFS container process.
Keep nonstandard runtime settings in configuration files copied by the Dockerfile.
Keep the service code in the `Amichiamoci\FsMicroservice` namespace, one class per file in `src/`, and only the request flow in `public/index.php`.

- Expose only `POST /store` and accept multipart fields `files[]`, `name`, `schemes[]` and `preferred`.
- Accept PDF, JPEG, PNG, WebP, DOC and DOCX files, recognized by their contents, and always store a single PDF or Word document.
- Convert images to PDF and merge multiple files in upload order with the package's `Media` class, after normalizing PDFs with `qpdf`.
- Store a lone PDF or Word file unchanged. Refuse a Word file sent with other files, because the service cannot convert it.
- Set the size limits of each file and of the whole request only through `Uploads__MaxFileMegabytes` and `Uploads__MaxRequestMegabytes`, with the same values and defaults in both containers.
- Try the preferred root first and fall back only to another permitted root when a write fails.
- Return the actual canonical URI on success and an error when no allowed write succeeds.
- Mount `app:///` on the dedicated local volume and configure encrypted `drive:///` using only private environment variables for OAuth, the folder ID and the Base64-encoded 32-byte key.
- Keep the service accessible only to the participant app on its Docker network.

### Upload and ownership workflow

1. Verify the authenticated email and registration eligibility in the participant app.
   The app owns document policy and generates unique names, ending in `.pdf`, `.doc` or `.docx`, under `documenti/` and `certificati/`.
2. Send the relative destination name with the roots and preference authorized by the Staff API to VirtualFS.
   Submit the returned URI to the Staff API only after checking its root and exact generated name.
3. Retain uploads after a rejected or uncertain Staff API mutation for manual reconciliation.
   Keep the upload endpoint write-only and avoid automatically repeating mutations.
4. Limit the app to uploading and replacing documents and displaying the Staff API's document-presence indicators.
   Use shared Drive when the Staff Panel also needs to access uploaded documents.

VirtualFS may buffer entire files despite HTTP streaming. Bound file sizes/concurrency, measure peak RAM, use private disk-backed temporary files where suitable and clean on success/failure/expiry. Protect identity/medical documents at rest and in backups; coordinate encryption/retention with organizers. Never silently disable required encryption. Test with synthetic documents.

## 10. Privacy, cookie consent and licensing

CookieConsent is mandatory. Use Orest Bida's Vanilla CookieConsent in Italian, with a concise notice and permanent preferences link. Inventory actual cookies/storage (sign-in, notices, home page banner, antiforgery, OAuth state, preferences, install dismissal, PWA caches, reCAPTCHA security cookies). Keep essential mechanisms functional regardless of optional consent. No fictitious tracking categories or forced consent. If only necessary storage exists, explain/acknowledge it. Future optional processing must default off, be blocked before consent and support withdrawal. No ads or analytics. Disclose reCAPTCHA data transfers, Google terms/privacy and badge; review legal basis/consent with organizers, including an accessible alternative if required. Never load reCAPTCHA globally or for analytics.

Cookie banners alone do not guarantee GDPR compliance. Obtain organizer approval of privacy/cookie information, legal bases, retention, user rights and data handling, including external login, email sent by the Staff Panel, tiles, Drive, medical documents and children's data. Minimize data; use HTTPS, antiforgery, safe redirects, output encoding, CSP and secure headers. Audit IDOR, XSS, CSRF, traversal and credential leakage; no tokens in localStorage or real participant data in logs/tests.

### License policy

Prefer permissive open-source licenses (MIT/BSD/Apache-2.0/ISC; OFL fonts). Verify actual direct/transitive NuGet/npm/Composer dependencies, icons, fonts, assets, map data/tiles and VirtualFS licensing. A public GitHub repo is not automatically licensed. No paid-only or incompatible field-of-use restrictions; flag copyleft/unclear licenses for review, not blanket rejection. The project uses PolyForm Noncommercial 1.0.0, which reserves commercial use. Keep third-party attribution in the generated `/crediti` page, `app/data/LICENSE` and the README `Licenza` section, and obtain authorization for uncertain assets. Do not change the project's own license. Tabler core, Workbox, FilePond, CookieConsent and pwa-install have MIT upstream licenses; Leaflet BSD-2-Clause. Iconify collections have separate licenses: review <https://github.com/iconify/icon-sets> and brand/trademark rules. No Tabler PRO. External services' terms, fees, quotas and privacy obligations are independent of library licenses.

## 11. Configuration and diagnostics

Use typed validated options and environment overrides for Staff API base URL/token, PHP base URL and Drive mount credentials, upload limits, social provider credentials, Data Protection secrets, public base URL, cookie days, request log limits, Redis address and cache lifetimes. Document placeholders in README. Never commit secrets, keys, DBs or real documents. Use `ILogger`, correlation IDs and redaction; no sensitive bodies, identity data, tokens, keys or auth links in logs. Log every request received by the app, except its own health checks, with the setup in `app/Configuration/RequestLog.cs`: never add query strings, cookies, referrers or user names to it, and keep it bounded in size and number of files. Health checks distinguish dependency outages from process death; no secret disclosure or restart loops. Measure idle/peak memory using synthetic workloads before optimizing.

## 12. Testing, implementation order and acceptance

### Local development and debugging

Use VS Code to launch the app, VirtualFS and a seeded Staff Panel nightly fixture through Docker Compose.
Run application builds, tests and debugger targets inside containers.
Keep the app in `/amichiamoci` and attach to it with the in-container .NET debugger.
Configure all three services through Compose and `dev/.env`, the only environment file in the repository.
It is tracked, contains only safe test values and must be enough to start, test and debug everything.
Keep real credentials for optional local checks in the untracked root `.env`, loaded explicitly after `dev/.env`, and never require it.
Use the `existing-panel` Compose profile to connect the app and VirtualFS to an existing Staff Panel.
Only that profile reads the untracked root `.env.local`, which holds all its settings.
Keep debugger tooling specific to the .NET app.

Implement incrementally: (1) legacy/API audit, MVC scaffold, Italian localization and Tabler; (2) typed Staff API client, public Home, fixtures, rankings, maps; (3) authentication, persistent login, personal home and registrations; (4) PHP service, PDFs, storage and registration mutations; (5) Workbox, install prompt, consent, accessibility, migration and release checks.

Put each .NET test in the folder of its purpose.
`tests/Services` checks the classes of the app, `tests/Website` checks the pages by using them as a visitor, and `tests/Security` checks authentication, authorization and leaks.
In `tests/Website`, open links and fill in forms by their visible labels with `Browser` and `Page`, instead of searching the HTML for fragments.
In `tests/Support`, keep `FakeStaffApi` as strict as the documented contract, with separate users.
When you add personal data to a page, add a value of it to the `Secrets` of the users in `tests/Support/Fixtures.cs`; when you add a private page or a form for guests, list it in `AccessControlTests`.
Check that a new security test fails when the protection is removed.
Keep the test of VirtualFS limited to the behavior stated in its README.
`tests/browser` runs against the development containers and covers what needs a real browser or the real Staff Panel.
Document real build/test commands (`dotnet restore/build/test`, `npm ci`, `npm run build`, `composer install` and PHP tests).
Keep the workflows in `.github/workflows` aligned with those of the Staff Panel.
Every push to `main` runs all the tests and publishes the `nightly` images, and a GitHub release publishes both images with its tag and `latest`.
On those pushes, `tests.yml` runs only when called by `docker-nightly.yml`, whose result is the one shown by the README badge.
A stable release also publishes `dev/DOCKER.md` as the Docker Hub page of both images through `docker-readme.yml`.
Keep that page brief, with absolute links, PNG images only and no HTML, and update it when a tag, port, volume or main variable changes.
Create releases with the manual `release.yml` workflow, which tags the tested commit.
The nightly workflow rebuilds an image only when the hash of its sources differs from the one in the label of the published image, so list every new build input of an image under `sources` in `docker.yml`.
CI should build, test, check dependencies and optionally report API drift. Use mocks/sandbox only, never production mutation endpoints or real participant data. Test mobile/desktop browsers and manually verify iOS/Android PWA behavior.

Release acceptance:

- [ ] Staff API spec reviewed; test success/empty/null/error/HTML errors, missing edition, closed registrations, invalid token and outages. No invented routes or fields.
- [ ] Public screens work for guests; verified authentication for private screens. Equal app permissions, managed-record ownership enforced; Staff Panel admin grants no local privileges.
- [ ] Password and enabled external login, Italian recovery/verification through the Staff Panel. Real-cookie test across separate instances; documented old-account migration plan. CAPTCHA tests cover valid, invalid, low-score, expired/replayed tokens, wrong action/host, quota and outage.
- [ ] Home shows live and deduplicated personal matches today, Europe/Rome, including midnight/DST, unscheduled and forfeit tests.
- [ ] Profile/registration updates respect guardians, immutable/omitted fields, closed enrollment; reject unauthorized IDs/client email. No unsafe retries.
- [ ] Local and encrypted Drive uploads with exact PHP/Staff Panel URI interoperability; tamper/wrong-key tests, upload ownership, limits, interruptions and reconciliation of retained files. No public storage service/secrets.
- [ ] Italian accessible mobile UI in light/dark/system modes; theme persists and htmx widgets work. Map handles missing coordinates/tiles and attribution.
- [ ] Both services build/run through development Compose; VS Code tasks and .NET debugger attachment work with documented local fixtures and no production credentials.
- [ ] Manifest/install UX, dismissal, standalone suppression, offline/update behavior and account switching; no private caches or offline mutation replay.
- [ ] Cookie notice accurate, essential sign-in unaffected, no analytics/unapproved external scripts; approved privacy content, pinned/audited dependencies and notices.

Document blockers (credentials, license, API limitations or policy) and provide mock paths. Do not claim production readiness without resolving them.

