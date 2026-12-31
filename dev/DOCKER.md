![Amichiamoci](https://raw.githubusercontent.com/Amichiamoci/Loghi/main/banner/amichiamoci-banner.png)

# App Amichiamoci

[![Apri l’app su app.amichiamoci.it](https://raster.shields.io/badge/Apri_l%E2%80%99app-app.amichiamoci.it-206BC4.png?style=for-the-badge)](https://app.amichiamoci.it)

L’app web di [Amichiamoci](https://www.amichiamoci.it), una manifestazione sportiva di beneficenza: partite, classifiche, campi e iscrizioni.
Legge e salva i dati attraverso un [Portale Staff](https://github.com/Amichiamoci/Staff) versione 3.5 o successiva, quindi non ha un database.

Questa pagina descrive le due immagini del progetto, che funzionano insieme:

| Immagine | Contenuto | Volume |
| --- | --- | --- |
| [`amichiamoci/app`](https://hub.docker.com/r/amichiamoci/app) | Il sito. | `/amichiamoci/logs`, il registro delle richieste ricevute. |
| [`amichiamoci/app-files`](https://hub.docker.com/r/amichiamoci/app-files) | VirtualFS, il servizio privato che archivia i documenti caricati. | `/data/files`, i documenti salvati sul server. Conservane una copia. |

Entrambe rispondono in HTTP sulla porta **8080** e usano un utente senza privilegi.
Le stesse immagini sono anche su `ghcr.io`.

## Versioni

| Tag | Quando cambia |
| --- | --- |
| `latest` | A ogni [release](https://github.com/Amichiamoci/App/releases) stabile. |
| `vX.Y.Z` | Mai: è quella della release con lo stesso nome. |
| `nightly` | Quando cambia il codice. Serve per le prove, non per la produzione. |

Usa lo stesso tag per entrambe le immagini.

## Avvio rapido

Salva questo file come `docker-compose.yml`, sostituisci i valori di esempio ed esegui `docker compose up -d --wait`.

```yaml
services:
  app:
    image: amichiamoci/app:latest
    restart: unless-stopped
    environment:
      Application__ApiBaseUrl: https://www.example.org/admin
      Application__ApiToken: da-sostituire
      Application__PublicBaseUrl: https://app.example.org
      # Generalo con: openssl rand -base64 48
      DataProtection__Secrets__0: da-sostituire
      # Indirizzo o rete del proxy, come lo vede l’app.
      TrustedProxies: 172.30.0.0/24
    ports:
      - 127.0.0.1:8080:8080
    networks: [proxy, uploads]
    volumes:
      - logs:/amichiamoci/logs
    depends_on:
      files:
        condition: service_healthy

  files:
    image: amichiamoci/app-files:latest
    restart: unless-stopped
    networks: [uploads]
    volumes:
      - uploads:/data/files

networks:
  proxy:
    ipam:
      config:
        - subnet: 172.30.0.0/24
  uploads:

volumes:
  logs:
  uploads:
```

Davanti all’app serve un proxy che offra HTTPS ai visitatori.
Non esporre mai VirtualFS: non chiede credenziali, quindi deve essere raggiungibile solo dall’app.

## Variabili di `amichiamoci/app`

Obbligatorie:

| Variabile | Significato |
| --- | --- |
| `Application__ApiBaseUrl` | Indirizzo del Portale Staff, senza `/api` finale. |
| `Application__ApiToken` | Token API generato nelle impostazioni del Portale Staff. |
| `Application__PublicBaseUrl` | Indirizzo pubblico dell’app, in HTTPS. |
| `DataProtection__Secrets__0` | Segreto di almeno 32 caratteri che protegge i cookie di accesso. Usa lo stesso per tutte le copie dell’app. |
| `TrustedProxies` | Indirizzi o reti dei proxy, separati da virgole. Necessaria dietro un proxy. |

Facoltative:

| Variabile | Significato | Predefinito |
| --- | --- | --- |
| `Application__VirtualFileSystem` | Indirizzo privato di VirtualFS. | `http://files:8080` |
| `Uploads__MaxFileMegabytes` | Dimensione massima di ogni file, in MiB. | `16` |
| `Uploads__MaxRequestMegabytes` | Dimensione massima di un intero invio, in MiB. | `48` |
| `Cache__Redis` | Indirizzo di un container Redis per la cache, per esempio `redis:6379`. | Nessuno |
| `Social__Google__ClientId`, `Social__Google__ClientSecret` | Accesso con Google. | Nessuno |
| `Social__GitHub__ClientId`, `Social__GitHub__ClientSecret` | Accesso con GitHub. | Nessuno |
| `Social__Facebook__ClientId`, `Social__Facebook__ClientSecret` | Accesso con Facebook. | Nessuno |
| `Recaptcha__SiteKey`, `Recaptcha__SecretKey` | Chiavi reCAPTCHA v3, che proteggono l’accesso con password. | Nessuno |

## Variabili di `amichiamoci/app-files`

Sono tutte facoltative.
Imposta quelle di Google Drive, con gli stessi valori del Portale Staff, per permettere agli organizzatori di aprire i documenti dal portale.

| Variabile | Significato | Predefinito |
| --- | --- | --- |
| `VFS_DRIVE_CLIENT_ID`, `VFS_DRIVE_CLIENT_SECRET`, `VFS_DRIVE_REFRESH_TOKEN` | Credenziali di Google Drive. | Nessuno |
| `VFS_DRIVE_FOLDER` | Nome della cartella di Drive, non il suo ID. | Nessuno |
| `VFS_DRIVE_BASE_KEY` | Chiave di 32 byte in Base64 che cifra i documenti. | Nessuno |
| `Uploads__MaxFileMegabytes`, `Uploads__MaxRequestMegabytes` | Limiti di dimensione, uguali a quelli dell’app. | `16`, `48` |

## Altre informazioni

Il [README su GitHub](https://github.com/Amichiamoci/App#readme) contiene l’elenco completo delle variabili e gli esempi per Traefik, Cloudflare Tunnel e bilanciatori di carico.
Il progetto usa la [PolyForm Noncommercial License 1.0.0](https://github.com/Amichiamoci/App/blob/main/LICENSE.md).
