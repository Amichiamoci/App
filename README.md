<p align="center">
    <img src="https://raw.githubusercontent.com/Amichiamoci/Loghi/main/banner/amichiamoci-banner.svg" alt="Amichiamoci" width="420">
</p>

# App Amichiamoci

<p align="center">
    <a href="https://app.amichiamoci.it">
        <img src="https://img.shields.io/badge/Apri_l%E2%80%99app-app.amichiamoci.it-206BC4?style=for-the-badge" alt="Apri l’app su app.amichiamoci.it" height="48">
    </a>
</p>

<div align="center">

[![Ultima versione](https://img.shields.io/github/v/release/Amichiamoci/App?label=versione)](https://github.com/Amichiamoci/App/releases/latest "Vai all’ultima versione")
![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet)
![PHP 8.5](https://img.shields.io/badge/PHP-8.5-777BB4?logo=php&logoColor=white)
![Tabler](https://img.shields.io/badge/Tabler-UI-206BC4)
![htmx 4](https://img.shields.io/badge/htmx-4-3366CC?logo=htmx&logoColor=white)
![PWA](https://img.shields.io/badge/PWA-Workbox-FF9800)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)

[![Stato dell’app](https://img.shields.io/website?url=https%3A%2F%2Fapp.amichiamoci.it&label=app&up_message=online&down_message=offline)](https://app.amichiamoci.it "Vai all’app")
[![Esito dei test e della pubblicazione nightly](https://img.shields.io/github/actions/workflow/status/Amichiamoci/App/docker-nightly.yml?branch=main&label=nightly)](https://github.com/Amichiamoci/App/actions/workflows/docker-nightly.yml "Vai ai test e alle pubblicazioni nightly")

</div>

Questo è il codice sorgente dell’app web di [Amichiamoci](https://www.amichiamoci.it).

- **Partecipi alla manifestazione e sei curioso?** Leggi [come funziona](#-come-funziona) e [che fine fanno i tuoi dati](#-i-tuoi-dati).
- **Fai parte dell’organizzazione e devi occuparti dell’app?** Comincia da [come provarla sul tuo computer](#-provare-lapp-in-locale), poi passa alla [messa in produzione](#-produzione).

<p align="center">
    <img src=".github/screenshots/00-home.png" alt="Pagina iniziale, con le partite in evidenza e quelle personali" width="23%">
    <img src=".github/screenshots/01-matches.png" alt="Elenco delle partite, con i filtri per giorno, torneo e parrocchia" width="23%">
    <img src=".github/screenshots/02-leaderboard.png" alt="Classifica delle parrocchie" width="23%">
    <img src=".github/screenshots/03-person.png" alt="Modulo per aggiungere una persona da iscrivere" width="23%">
</p>

## 📱 Installare l’app sul telefono

L’app è un sito che si può installare, quindi non serve cercarla in uno store.

1. Apri <https://app.amichiamoci.it>.
2. Premi **Installa l’app** nella pagina iniziale o in **Account**.
3. Su iPhone e iPad, se il pulsante non basta, scegli **Condividi** e poi **Aggiungi alla schermata Home**.

## 🧩 Come funziona

L’app mostra partite, classifiche ed eventi, e permette di iscriversi.
Non ha un proprio archivio: chiede tutto al [Portale Staff](https://github.com/Amichiamoci/Staff), il programma con cui gli organizzatori gestiscono la manifestazione.
Quando un organizzatore inserisce un risultato nel portale, l’app lo mostra a tutti.

```mermaid
flowchart LR
    accTitle: Come funziona l’app
    accDescr: Il telefono parla con l’app. L’app legge e scrive i dati nel Portale Staff e affida i documenti a VirtualFS, che li salva su Google Drive in forma cifrata oppure sul server. Se c’è Redis, vi conserva per poco tempo le risposte uguali per tutti.

    phone["📱 Il tuo telefono"] --> app
    subgraph server["🐳 Questo repository"]
        app["🚀 <b>App</b><br/>ASP.NET Core"]
        files["📂 <b>VirtualFS</b><br/>PHP"]
    end
    app -->|"Partite, account<br/>e iscrizioni"| portal["🐘 Portale Staff"]
    app -->|Documenti| files
    files --> drive[("🔐 Google Drive<br/>cifrato")]
    files --> volume[("💾 Disco<br/>del server")]
    app -.->|"Risposte recenti"| redis[("⚡ Redis<br/>facoltativo")]
```

Il repository contiene due programmi, ognuno nel suo container Docker:

- **App**, nella cartella `app/`, crea le pagine e gestisce l’accesso;
- **VirtualFS**, nella cartella `fs-microservice/`, riceve i documenti allegati alle iscrizioni, li unisce in un solo file e lo salva.

## 🔐 I tuoi dati

- **Anagrafiche e iscrizioni** si trovano nel Portale Staff, gestito dagli organizzatori. L’app non ne conserva una copia.
- **La password** è verificata dal Portale Staff. L’app la inoltra senza salvarla. Se accedi con Google, GitHub o Facebook, l’app non la vede mai.
- **I documenti** finiscono su Google Drive in forma cifrata oppure sul server, secondo le impostazioni scelte dagli organizzatori.
- **Le visite** sono annotate in un registro di sicurezza con data, indirizzo IP, pagina e browser. Le più vecchie vengono eliminate automaticamente.
- **I cookie** sono solo quelli necessari, senza pubblicità né statistiche. L’elenco completo è nelle preferenze sui cookie dell’app. Se è attiva la protezione dai bot, la pagina di accesso contatta anche Google.

L’informativa completa è nella [pagina sulla privacy](https://www.amichiamoci.it/privacy).

Hai trovato un errore? Apri una [segnalazione](https://github.com/Amichiamoci/App/issues), senza scrivere dati personali perché è pubblica.
Per un problema di sicurezza scrivi invece a [dev@amichiamoci.it](mailto:dev@amichiamoci.it).

## 💻 Provare l’app in locale

Servono solo Git e Docker con Compose.
Non occorrono credenziali: insieme all’app parte un Portale Staff di prova, con dati inventati.

```sh
git clone --recurse-submodules https://github.com/Amichiamoci/App
cd App
docker compose -f dev/docker-compose.yml up --build --wait
```

Il primo avvio richiede qualche minuto.
Quando il comando termina, apri questi indirizzi:

| Indirizzo | Cosa trovi |
| --- | --- |
| <http://localhost:8080> | L’app. |
| <http://localhost:8025> | Mailpit, che raccoglie le email inviate dal Portale Staff di prova. |
| <http://localhost:8081> | phpMyAdmin, con utente `root` e password `root`. |

Per creare un account usa un indirizzo inventato e apri l’email di conferma in Mailpit.
Il collegamento inizia con `https`: sostituiscilo con `http` prima di aprirlo.

| Per… | Usa |
| --- | --- |
| fermare tutto | `docker compose -f dev/docker-compose.yml stop` |
| ripartire da zero, cancellando i dati di prova | `docker compose -f dev/docker-compose.yml down -v` |
| seguire il codice passo per passo | **Debug App** in VS Code |

<details>
<summary>La compilazione non trova i loghi</summary>

I loghi si trovano in un [altro repository](https://github.com/Amichiamoci/Loghi), collegato come sottomodulo.
Se hai clonato il codice senza `--recurse-submodules`, scaricali così:

```sh
git submodule update --init
```

</details>

<details>
<summary>Provare Google, GitHub, Facebook, reCAPTCHA e Google Drive</summary>

Questi servizi richiedono credenziali vere, diverse da quelle di produzione e autorizzate per `localhost`.
Scrivile in un file `.env` nella cartella principale, che git ignora, usando i nomi elencati in [Configurazione](#-configurazione).
Non scriverle mai in `dev/.env`, che è pubblico.

Poi avvia i container indicando entrambi i file, in quest’ordine:

```sh
docker compose --env-file dev/.env --env-file .env -f dev/docker-compose.yml up --build --wait
```

</details>

<details>
<summary>Usare un Portale Staff esistente</summary>

L’app può collegarsi a un Portale Staff già in funzione, invece di avviare quello di prova.
Scrivi le impostazioni nel file `.env.local` della cartella principale, che git ignora:

```sh
Application__ApiBaseUrl=https://www.example.org/admin
Application__ApiToken=…
DataProtection__Secrets__0=…
```

Genera il segreto con `openssl rand -base64 48`.
Puoi aggiungere le altre variabili elencate in [Configurazione](#-configurazione), comprese quelle di Google Drive.
Se il Portale Staff è sul tuo computer, usa `host.docker.internal` al posto di `localhost`.

Ferma i container di prova, poi avvia il profilo `existing-panel`:

```sh
docker compose -f dev/docker-compose.yml --profile existing-panel up --build --wait
```

Per fermarlo usa lo stesso comando con `down` al posto di `up --build --wait`.
In VS Code scegli invece **Debug App with an existing Staff Panel**.

> [!WARNING]
> Le modifiche fatte nell’app vengono salvate davvero in quel Portale Staff, che invia anche le email.
> Se puoi, usa un’installazione di prova.

</details>

<details>
<summary>Eseguire i test</summary>

I test .NET non richiedono altri container e sono divisi in tre gruppi:

| Cartella | Cosa controlla |
| --- | --- |
| `tests/Services` | I servizi dell’app, come lo scambio di dati con il Portale Staff, la cache e i documenti. |
| `tests/Website` | Le pagine, usate come farebbe una persona: apre i collegamenti, compila i moduli e legge le risposte. |
| `tests/Security` | L’accesso e i permessi: ognuno vede solo i propri dati, e nulla di privato finisce in pagine, errori o registri. |

In VS Code scegli **Run tests** e poi il gruppo da eseguire, oppure usa il terminale:

```sh
docker run --rm -v "$PWD:/repo:ro" mcr.microsoft.com/dotnet/sdk:11.0 sh -c 'cp -r /repo/app /repo/tests /tmp/ && dotnet test /tmp/tests'
```

Per eseguire un solo gruppo aggiungi `--filter Tests.Security` dopo `/tmp/tests`.

Gli altri usano i container di sviluppo già avviati:

```sh
# VirtualFS
docker compose -f dev/docker-compose.yml exec -T files php tests/specification.php

# Pagine nel browser
docker build -f app/Dockerfile --target assets -t amichiamoci-assets .
docker run --rm --network "container:$(docker compose -f dev/docker-compose.yml ps -q app)" -v "$PWD/tests:/build/tests:ro" amichiamoci-assets sh -ec '
  npx playwright install --with-deps chromium >/dev/null
  for check in interface first-visit account game; do node "tests/browser/$check.cjs"; done'
```

`account.cjs` crea due utenti, quindi eseguilo solo con i dati di prova.

</details>

### Orientarsi nel codice

| Percorso | Contenuto |
| --- | --- |
| `app/Controllers` | Gli indirizzi del sito, con un controller per ogni area. |
| `app/Views`, `app/Components` | La prima cartella contiene le pagine, la seconda gli elementi grafici riutilizzabili al loro interno, come le schede di partite e persone. |
| `app/Models` | I dati mostrati nelle pagine e i campi dei moduli, con le loro regole. |
| `app/Services` | Le comunicazioni con il Portale Staff e VirtualFS. |
| `app/Frontend` | Script, stili e loghi. |
| `app/data` | Comuni e Stati esteri usati per leggere i codici fiscali, copiati dalla libreria [CodiceFiscale](https://github.com/lorenzomaiuri-dev/CodiceFiscale/tree/main/CodiceFiscale/data). |
| `app/wwwroot` | File pubblici. `robots.txt` e `llms.txt`, per i motori di ricerca, sono scritti a mano. |
| `fs-microservice` | VirtualFS, con un proprio [README](fs-microservice/README.md) in inglese. |
| `tests` | Test .NET, divisi per argomento, e controlli nel browser. |

Alcune modifiche frequenti:

- **Cambiare un’icona:** sostituisci il suo nome nella pagina, per esempio `ti-home` con `ti-trophy`. I nomi sono su [tabler.io/icons](https://tabler.io/icons).
- **Aggiungere i loghi di una nuova edizione:** esegui `git submodule update --remote app/Frontend/logos` e registra la modifica con un commit.
- **Aggiungere una pagina pubblica:** segui le regole per i motori di ricerca in [AGENTS.md](AGENTS.md). I test segnalano le dimenticanze.

## 🚀 Produzione

### 1. Cosa serve

- Un server con Docker e Compose.
- Un dominio, `app.example.org` negli esempi.
- Un [Portale Staff](https://github.com/Amichiamoci/Staff) **versione 3.5 o successiva**, che riesca a inviare email.
- Un token per l’app. Nelle impostazioni del Portale Staff attiva **Abilita API**, poi apri **Token API** e premi **Genera token**.

### 2. Scegli le immagini

Le immagini sono già pronte su Docker Hub, e con gli stessi nomi su `ghcr.io`:

| Immagine | Contenuto |
| --- | --- |
| `amichiamoci/app` | App |
| `amichiamoci/app-files` | VirtualFS |

| Versione | Quando cambia |
| --- | --- |
| `latest` | A ogni [release](https://github.com/Amichiamoci/App/releases). |
| `v3.0.0`, … | Mai: è quella della release con lo stesso nome. |
| `nightly` | A ogni modifica del codice. Serve per le prove, non per la produzione. |

Usa la stessa versione per entrambe.

<details>
<summary>Usare un dominio diverso da app.amichiamoci.it</summary>

`robots.txt` e `llms.txt` contengono il dominio, quindi devi creare la tua immagine dell’app:

```sh
git clone --recurse-submodules https://github.com/Amichiamoci/App
cd App
```

Correggi il dominio in `app/wwwroot/robots.txt` e `app/wwwroot/llms.txt`, poi esegui:

```sh
docker build -t app-personalizzata -f app/Dockerfile .
```

Nel prossimo passaggio scrivi `app-personalizzata` al posto di `amichiamoci/app:latest`.

</details>

### 3. Scrivi la configurazione

In una nuova cartella del server crea tre file.

**`app.env`** contiene le impostazioni dell’app.
Genera il segreto con `openssl rand -base64 48`.

```sh
Application__ApiBaseUrl=https://www.example.org/admin
Application__ApiToken=…
Application__PublicBaseUrl=https://app.example.org
DataProtection__Secrets__0=…
```

**`files.env`** contiene le credenziali di Google Drive.
Le variabili hanno gli stessi nomi nel Portale Staff: copia da lì i valori, così i due programmi usano la stessa cartella e la stessa chiave.
Puoi lasciarlo vuoto se il Portale Staff consente il salvataggio sul server, ma in quel caso gli organizzatori non potranno aprire i documenti dal portale.

```sh
VFS_DRIVE_CLIENT_ID=…
VFS_DRIVE_CLIENT_SECRET=…
VFS_DRIVE_REFRESH_TOKEN=…
VFS_DRIVE_FOLDER=…
VFS_DRIVE_BASE_KEY=…
```

**`docker-compose.yml`** descrive i container e i loro volumi.
Redis è facoltativo: se non vuoi la cache, togli il servizio `redis`, la rete `cache` e la variabile `Cache__Redis`.

```yaml
name: amichiamoci

# Limiti in MiB, uguali per i due container.
x-upload-limits: &upload-limits
  Uploads__MaxFileMegabytes: 16
  Uploads__MaxRequestMegabytes: 48

services:
  app:
    image: amichiamoci/app:latest
    restart: unless-stopped
    env_file: app.env
    environment:
      <<: *upload-limits
      Cache__Redis: redis:6379
    networks: [proxy, uploads, cache]
    volumes:
      - logs:/amichiamoci/logs
    depends_on:
      files:
        condition: service_healthy

  files:
    image: amichiamoci/app-files:latest
    restart: unless-stopped
    env_file: files.env
    environment: *upload-limits
    networks: [uploads]
    volumes:
      - uploads:/data/files
    mem_limit: 640m

  redis:
    image: redis:8.8-alpine
    restart: unless-stopped
    command: redis-server --save "" --maxmemory 64mb --maxmemory-policy allkeys-lru
    networks: [cache]
    # La cache resta in memoria e non occupa il disco.
    tmpfs: /data

networks:
  # Collega l’app al proxy. L’app si fida solo degli indirizzi indicati in TrustedProxies.
  proxy:
    name: amichiamoci-proxy
    ipam:
      config:
        - subnet: 172.30.0.0/24
  # Collega l’app a VirtualFS, che non deve essere raggiungibile da altri.
  uploads:
  # Collega l’app a Redis, che non deve essere raggiungibile da altri.
  cache:

volumes:
  # Registro delle richieste ricevute dall’app.
  logs:
  # Documenti salvati sul server.
  uploads:
```

Proteggi i file con le credenziali:

```sh
chmod 600 app.env files.env
```

### 4. Scegli il proxy

L’app risponde in HTTP sulla porta 8080 del container e ha bisogno di un proxy che offra HTTPS ai visitatori.
Scegli **uno** degli esempi e salva la sua parte YAML come `docker-compose.override.yml`, accanto a `docker-compose.yml`: Compose unisce i due file da solo.

<details>
<summary><b>Traefik</b>: un server con le porte 80 e 443 aperte</summary>

Traefik ottiene e rinnova da solo il certificato HTTPS.
Il dominio deve già puntare al server.

```yaml
services:
  app:
    environment:
      TrustedProxies: 172.30.0.0/24
    labels:
      - traefik.enable=true
      - traefik.http.routers.amichiamoci.rule=Host(`app.example.org`)
      - traefik.http.routers.amichiamoci.entrypoints=https
      - traefik.http.routers.amichiamoci.tls.certresolver=letsencrypt
      - traefik.http.services.amichiamoci.loadbalancer.server.port=8080

  traefik:
    image: traefik:v3.8
    restart: unless-stopped
    command:
      - --providers.docker.exposedbydefault=false
      - --providers.docker.network=amichiamoci-proxy
      - --entrypoints.http.address=:80
      - --entrypoints.http.http.redirections.entrypoint.to=https
      - --entrypoints.https.address=:443
      - --certificatesresolvers.letsencrypt.acme.email=webmaster@example.org
      - --certificatesresolvers.letsencrypt.acme.storage=/certificates/acme.json
      - --certificatesresolvers.letsencrypt.acme.tlschallenge=true
    ports:
      - 80:80
      - 443:443
    networks: [proxy]
    volumes:
      - /var/run/docker.sock:/var/run/docker.sock:ro
      - certificates:/certificates

volumes:
  certificates:
```

Sostituisci il dominio e l’indirizzo email.

Con questo esempio puoi avviare più copie dell’app sullo stesso server: Traefik le trova da solo e distribuisce le richieste.

```sh
docker compose up -d --wait --scale app=3
```

Se usi già Traefik per altri siti, ometti il suo servizio e il volume, collega il tuo Traefik alla rete `amichiamoci-proxy` e adatta i nomi `https` e `letsencrypt` ai tuoi.

</details>

<details>
<summary><b>Cloudflare Tunnel</b>: un server senza porte aperte verso Internet</summary>

Il container `cloudflared` si collega a Cloudflare, che riceve i visitatori e gestisce il certificato HTTPS.
Il dominio deve essere gestito da Cloudflare.

1. Nel pannello di Cloudflare apri **Networking** > **Tunnels** e crea un tunnel.
   Il comando di installazione proposto contiene il token: copia solo quello.

2. Scrivilo nel file `tunnel.env` e proteggilo con `chmod 600 tunnel.env`.

   ```sh
   TUNNEL_TOKEN=…
   ```

3. Salva questo `docker-compose.override.yml`.

   ```yaml
   services:
     app:
       environment:
         TrustedProxies: 172.30.0.0/24

     cloudflared:
       image: cloudflare/cloudflared:2026.12.2
       restart: unless-stopped
       command: tunnel --no-autoupdate run
       env_file: tunnel.env
       networks: [proxy]
       depends_on:
         app:
           condition: service_healthy
   ```

4. Dopo aver avviato i container, aggiungi al tunnel una **Published application** con il tuo dominio e `http://app:8080` come **Service URL**.

</details>

<details>
<summary><b>Bilanciatore di carico</b>: più server che si dividono i visitatori</summary>

In questo esempio NGINX si trova su una macchina con indirizzo privato `10.0.0.10` e divide le richieste tra due server, `10.0.0.11` e `10.0.0.12`.

Su **ogni server** ripeti i passaggi precedenti con lo stesso `app.env`, poi salva questo `docker-compose.override.yml`.
Cambia solo l’indirizzo in `ports`, che deve essere quello privato del server.

```yaml
services:
  app:
    environment:
      TrustedProxies: 10.0.0.10
    ports:
      - 10.0.0.11:8080:8080
```

Sul **bilanciatore** aggiungi questa configurazione, per esempio in `/etc/nginx/conf.d/amichiamoci.conf`.

```nginx
upstream amichiamoci {
    server 10.0.0.11:8080;
    server 10.0.0.12:8080;
}

server {
    listen 80;
    server_name app.example.org;
    return 301 https://$host$request_uri;
}

server {
    listen 443 ssl;
    server_name app.example.org;
    ssl_certificate /etc/ssl/app.example.org.pem;
    ssl_certificate_key /etc/ssl/app.example.org.key;

    # Lo stesso valore di Uploads__MaxRequestMegabytes.
    client_max_body_size 48m;

    location / {
        proxy_pass http://amichiamoci;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        # La conversione dei documenti può durare fino a un minuto.
        proxy_read_timeout 90s;
    }
}
```

Usa Google Drive per i documenti: con il salvataggio locale resterebbero divisi tra i server.

Con un altro bilanciatore valgono le stesse regole: deve inoltrare `Host`, `X-Forwarded-For` e `X-Forwarded-Proto`, e può controllare lo stato dei server su `/health/live`.

</details>

> [!IMPORTANT]
> `TrustedProxies` è l’indirizzo, o la rete, da cui il proxy contatta l’app.
> Se è sbagliato, l’app crede che i visitatori usino HTTP e che arrivino tutti dallo stesso indirizzo: l’accesso non funziona o si blocca per troppi tentativi.

### 5. Avvia

```sh
docker compose up -d --wait
```

Per controllare che tutto funzioni, apri questi indirizzi sul tuo dominio:

| Indirizzo | Se risponde |
| --- | --- |
| `/health/live` | L’app è in funzione. |
| `/health/staff-api` | L’app raggiunge il Portale Staff e il token è valido. |

Per comparire nei motori di ricerca, indica `https://app.example.org/sitemap.xml` in Google Search Console e in Bing Webmaster Tools.

## 🌍 Più server insieme

L’app è **senza stato**: per rispondere a una richiesta non ha bisogno di nulla che si trovi in una sola copia.
Su disco scrive soltanto il registro delle richieste.
Chi ha effettuato l’accesso è riconosciuto da un cookie cifrato nel suo browser, e tutto il resto arriva dal Portale Staff.

Qualsiasi copia dell’app può quindi rispondere a qualsiasi richiesta.
Puoi aggiungere, riavviare o spegnere una copia senza disconnettere nessuno, purché ne resti almeno una.

```mermaid
flowchart LR
    accTitle: Più server insieme
    accDescr: Il bilanciatore invia ogni richiesta a una copia qualsiasi dell’app. Tutte usano lo stesso segreto e lo stesso Portale Staff.

    user["📱 Visitatore<br/>🍪 cookie cifrato"] --> balancer["⚖️ Bilanciatore"]
    balancer --> app1["🚀 App sul server A<br/>🔑 stesso segreto"]
    balancer --> app2["🚀 App sul server B<br/>🔑 stesso segreto"]
    app1 & app2 --> portal["🐘 Portale Staff"]
```

Servono alcune accortezze:

- **Stessa configurazione:** `app.env` deve essere identico ovunque, soprattutto i segreti `DataProtection__Secrets__…`.
- **Stesso archivio:** usa Google Drive, oppure un solo VirtualFS raggiungibile da tutte le copie in una rete privata. VirtualFS non chiede credenziali, quindi non esporlo mai su Internet.
- **Un registro per copia:** ognuna annota le richieste che riceve in file con il proprio nome, quindi più copie sullo stesso server possono condividere il volume.
- **Cache:** ogni server può avere il proprio Redis, oppure tutti possono usarne uno solo in una rete privata.
- **Limite dei tentativi di accesso:** ogni copia conta i propri, 20 ogni 5 minuti per indirizzo. Se vuoi un limite complessivo, impostalo sul bilanciatore.

## 🔧 Configurazione

Ogni container si configura con variabili d’ambiente e conserva i dati che devono durare in un volume.

| Container | Serve per | Configurazione | Volume |
| --- | --- | --- | --- |
| [App](#-container-dellapp) | Le pagine e l’accesso | `app.env` | `/amichiamoci/logs` |
| [VirtualFS](#-container-di-virtualfs) | I documenti | `files.env` | `/data/files` |
| [Redis](#-container-di-redis-facoltativo) | La cache, facoltativa | Nessuna | Nessuno |

Se non assegni un nome ai volumi, Docker ne crea di anonimi, che è facile perdere quando si ricreano i container.
Al posto di un volume puoi montare una cartella del server, purché sia scrivibile dall’utente `amichiamoci` del container.

### 🚀 Container dell’app

Immagine `amichiamoci/app`.
L’app non parte se manca un’impostazione obbligatoria o se un valore non è valido.

#### Volume

| Percorso | Contenuto | Se lo perdi |
| --- | --- | --- |
| `/amichiamoci/logs` | [Registro delle richieste](#registro-delle-richieste) ricevute | Perdi solo il registro: l’app continua a funzionare. |

#### Impostazioni obbligatorie

| Variabile | Significato |
| --- | --- |
| `Application__ApiBaseUrl` | Indirizzo del Portale Staff, senza `/api` finale. Usa HTTPS, tranne che in una rete privata fidata. |
| `Application__ApiToken` | Token generato nel Portale Staff. |
| `Application__PublicBaseUrl` | Indirizzo pubblico dell’app, in HTTPS. Compare nei collegamenti inviati per email. |
| `DataProtection__Secrets__0` | Segreto di almeno 32 caratteri che protegge i cookie. |
| `TrustedProxies` | Indirizzi o reti dei proxy, separati da virgole. L’app parte anche senza, ma dietro un proxy è necessaria. |

#### Documenti

| Variabile | Significato | Predefinito |
| --- | --- | --- |
| `Application__VirtualFileSystem` | Indirizzo privato di VirtualFS. | `http://files:8080` |
| `Uploads__MaxFileMegabytes` | Dimensione massima di ogni file, in MiB. | 16 |
| `Uploads__MaxRequestMegabytes` | Dimensione massima di un intero invio, in MiB. Deve superare quella di un file. | 48 |

I due limiti devono avere [gli stessi valori in VirtualFS](#limiti-di-dimensione).
Un modulo accetta fino a 10 file, che insieme possono occupare il limite dell’invio meno 1 MiB.

#### Registro delle richieste

Per motivi di sicurezza l’app annota ogni richiesta ricevuta: data e ora (UTC), indirizzo IP, pagina, esito, durata e browser.
Non annota cookie, dati dei moduli né ciò che segue il `?` negli indirizzi.

Un nuovo file comincia ogni giorno e ogni volta che si raggiunge la dimensione massima; i più vecchi vengono eliminati.
Con i valori predefiniti il registro di un container non supera 300 MiB e 30 giorni di attività.

| Variabile | Significato | Predefinito |
| --- | --- | --- |
| `RequestLog__MaxFileMegabytes` | Dimensione massima di ogni file, in MiB, da 1 a 1024. | 10 |
| `RequestLog__MaxFiles` | Numero di file da conservare, da 1 a 1000. | 30 |

Per seguire il registro:

```sh
docker compose exec app sh -c 'tail -f "$(ls -t logs/* | head -n 1)"'
```

#### Cache

Con un [container Redis](#-container-di-redis-facoltativo) l’app riutilizza per un po’ le risposte del Portale Staff che sono uguali per tutti.
I dati personali non finiscono mai nella cache, e le pagine di iscrizione leggono sempre lo stato aggiornato.

| Variabile | Significato | Predefinito |
| --- | --- | --- |
| `Cache__Redis` | Indirizzo di Redis, per esempio `redis:6379`. Senza, l’app non usa la cache. | Nessuno |
| `Cache__InfoSeconds` | Durata di edizione, parrocchie, campi, squadre ed eventi, in secondi, fino a un giorno. | 21600 (6 ore) |
| `Cache__ResultsSeconds` | Durata di partite, tornei e classifiche, in secondi, fino a un’ora. | 30 |

Una modifica fatta nel Portale Staff può quindi comparire con un ritardo pari a questi valori.
Per mostrarla subito, svuota la cache:

```sh
docker compose restart redis
```

#### Accesso con servizi esterni e protezione dai bot

Ogni servizio si attiva quando sono presenti entrambe le sue credenziali.

| Variabili | Significato |
| --- | --- |
| `Social__Google__ClientId`, `Social__Google__ClientSecret` | Accesso con Google. Tra gli indirizzi di ritorno autorizza `https://app.example.org/signin-google`. |
| `Social__GitHub__ClientId`, `Social__GitHub__ClientSecret` | Accesso con GitHub. Tra gli indirizzi di ritorno autorizza `https://app.example.org/signin-github`. |
| `Social__Facebook__ClientId`, `Social__Facebook__ClientSecret` | Accesso con Facebook: ID e chiave segreta dell’app creata su Meta for Developers, con il permesso `email`. Tra gli URI di reindirizzamento OAuth validi inserisci `https://app.example.org/signin-facebook`. |
| `Recaptcha__SiteKey`, `Recaptcha__SecretKey` | Chiavi reCAPTCHA v3, che proteggono l’accesso con password. |
| `Recaptcha__MinimumScore` | Punteggio minimo, da 0 a 1. Predefinito: `0.5`. |
| `Recaptcha__Hostname` | Dominio atteso, se diverso da quello pubblico. |

#### Altre impostazioni

| Variabile | Significato |
| --- | --- |
| `DataProtection__Secrets__1`, … | Segreti precedenti, ancora accettati per non disconnettere nessuno quando ne introduci uno nuovo. |
| `Authentication__CookieDays` | Durata dell’accesso, da 1 a 31 giorni. Predefinita: 30. |
| `Application__PrivacyUrl` | Indirizzo dell’informativa. Predefinito: `https://www.amichiamoci.it/privacy`. |
| `Application__ReadAttempts` | Tentativi per ogni lettura dal Portale Staff, da 1 a 3. Predefinito: 2. |
| `LiveRefreshSeconds` | Secondi tra due aggiornamenti delle partite nella pagina iniziale, da 10 a 300. Predefinito: 30. |
| `SocialLinks__Instagram`, `SocialLinks__WhatsApp`, `SocialLinks__TikTok`, `SocialLinks__Facebook`, `SocialLinks__YouTube` | Indirizzi HTTPS dei profili social, mostrati come icone in fondo alle pagine. Quelli non impostati non compaiono. |
| `TZ` | Fuso orario. Predefinito: `Europe/Rome`. |
| `Android__PackageName`, `Android__CertificateFingerprints` | Dati della futura [app Android](#app-android), da impostare insieme. |

### 📂 Container di VirtualFS

Immagine `amichiamoci/app-files`.
Deve essere raggiungibile solo dall’app, perché non chiede credenziali.

#### Volume

| Percorso | Contenuto | Se lo perdi |
| --- | --- | --- |
| `/data/files` | Documenti salvati sul server | Perdi i documenti: conservane una copia. |

Il volume resta vuoto finché i documenti finiscono su Google Drive.
È il Portale Staff a scegliere dove salvarli.

#### Google Drive

Non servono se i documenti si salvano solo sul server.

| Variabile | Significato |
| --- | --- |
| `VFS_DRIVE_CLIENT_ID`, `VFS_DRIVE_CLIENT_SECRET`, `VFS_DRIVE_REFRESH_TOKEN` | Credenziali di Google Drive. |
| `VFS_DRIVE_FOLDER` | Nome della cartella di Drive, non il suo ID. |
| `VFS_DRIVE_BASE_KEY` | Chiave di 32 byte in Base64 che cifra i documenti. |

#### Limiti di dimensione

| Variabile | Significato | Predefinito |
| --- | --- | --- |
| `Uploads__MaxFileMegabytes` | Come [nell’app](#documenti). | 16 |
| `Uploads__MaxRequestMegabytes` | Come [nell’app](#documenti). | 48 |

Se aumenti il secondo, adegua anche il proxy e la memoria del container.

### ⚡ Container di Redis (facoltativo)

Immagine ufficiale `redis`.
Rende le pagine più veloci e riduce le richieste al Portale Staff.
Se si ferma, l’app continua a funzionare e legge tutto dal Portale Staff.

Per usarlo basta indicare il suo indirizzo all’app in `Cache__Redis`, come nel [`docker-compose.yml` di esempio](#3-scrivi-la-configurazione).
Non ha bisogno di un volume, perché ciò che contiene si può sempre rileggere.
Deve essere raggiungibile solo dall’app.

## 🎯 Obiettivi futuri

### App Android

Vogliamo pubblicare l’app anche su Google Play, con una Trusted Web Activity che mostra il sito a schermo intero.
Il sito è già predisposto: restano da creare e pubblicare il pacchetto Android.

<details>
<summary>Come fare</summary>

1. Con il sito già in produzione, crea il progetto con [Bubblewrap](https://github.com/GoogleChromeLabs/bubblewrap).

   ```sh
   npx @bubblewrap/cli init --manifest https://app.example.org/manifest.webmanifest
   npx @bubblewrap/cli build
   ```

2. Aggiungi ad `app.env` il nome del pacchetto e le impronte SHA-256 dei certificati di firma, separate da virgole.
   Con Google Play serve l’impronta della chiave di firma indicata nella Play Console, più quella della chiave di caricamento per le prove locali.

   ```sh
   Android__PackageName=org.example.app
   Android__CertificateFingerprints=AA:BB:…,CC:DD:…
   ```

3. Riavvia l’app e verifica che `/.well-known/assetlinks.json` risponda.
   Se l’app Android mostra la barra degli indirizzi, il nome del pacchetto o un’impronta non corrisponde.

Conserva la chiave di firma fuori dal repository.
Ricrea l’app Android quando cambiano nome, icone o scorciatoie del sito.

</details>

## 📜 Licenza

Il codice è pubblico per trasparenza ed è distribuito con la [PolyForm Noncommercial License 1.0.0](LICENSE.md), la stessa del Portale Staff.

- **Usi non commerciali:** puoi usare, modificare e ridistribuire il codice alle condizioni della licenza.
- **Usi commerciali:** sono vietati senza un consenso scritto. Per richiederlo scrivi a [dev@amichiamoci.it](mailto:dev@amichiamoci.it).

In caso di differenze prevale il testo della licenza.

I loghi di Amichiamoci non rientrano in questa licenza e seguono la propria [licenza d’uso](https://github.com/Amichiamoci/Loghi/blob/main/LICENSE.md).

I componenti di terze parti mantengono le proprie licenze:

- librerie, icone e strumenti dell’app sono elencati nella pagina `/crediti`;
- le librerie PHP di VirtualFS sono elencate, con le relative licenze, in `fs-microservice/composer.lock`;
- gli elenchi di comuni e Stati esteri di Lorenzo Maiuri hanno una [licenza MIT](app/data/LICENSE).

## 🕰 Cronologia delle versioni

### Versione 3 · ASP.NET Core

- App riscritta da zero in C#, con un microservizio PHP per i documenti.
- Cache facoltativa con Redis e registro delle richieste ricevute.
- Nessun database: account, password ed email sono gestiti dal Portale Staff.
- Più istanze possono funzionare insieme, anche su server diversi.
- Più file caricati insieme diventano un solo documento, salvato in locale o cifrato su Google Drive.
- Inviti ad accedere e a installare l’app alla prima visita, scorciatoie e supporto per l’app Android.
- Accesso con password, Google, GitHub o Facebook.

### Versione 2 · PHP e Symfony

- Passaggio da applicazione per telefono ad app web installabile, sviluppata in questo repository dal 2024.
- Account conservati in un database dell’app.

### Versione 1 · Xamarin

- Prima applicazione di Amichiamoci per telefono.
