# VirtualFS upload service

VirtualFS accepts files over private HTTP, turns them into one document and returns the URI where it was stored.
It runs PHP’s built-in HTTP server on the PHP 8.5 FPM Alpine image.
The service uses Simple VirtualFS to convert images, merge PDFs, validate destination paths and encrypt Drive uploads.

## Start with Docker Compose

From the repository root, start the participant app and its dependencies:

```sh
docker compose -f dev/docker-compose.yml up --build --wait app
```

To run VirtualFS alone, replace `app` with `files` in that command.
Containers on the `uploads` network reach the service at `http://files:8080`.
It listens on port 8080 as the unprivileged user `amichiamoci`, whose ID 33 owns the upload volume.
The service has no published host port or application-level authentication, so only trusted callers should join this network.
Local storage works without credentials and persists in the `app_uploads` volume at `/data/files`.

## Upload files

Send a multipart form to `POST /store`.

| Field | Value |
| --- | --- |
| `files[]` | One field for each file, in the order wanted in the document. |
| `name` | A relative destination path, such as `documenti/file.pdf`, independent of the original filenames. Its extension selects the document to produce. |
| `schemes[]` | One field for each permitted root, using `app:///` for local storage or `drive:///` for encrypted Google Drive. |
| `preferred` | The root to try first, which must also appear in `schemes[]`. |

The service recognizes files by their contents and always stores one document.

| Files | Stored document |
| --- | --- |
| One PDF | The same bytes, as `.pdf`. |
| One DOC or DOCX | The same bytes, as `.doc` or `.docx`. |
| Any other mix of PDF, JPEG, PNG and WebP | One PDF, with each image on its own A4 page. |
| A Word document with other files | Refused, because the service has no Word converter. |

Photos are turned upright and reduced to 300 dpi on A4.
PDFs to merge first pass through `qpdf`, because the library cannot read modern compression and drops filled form fields.
A merge therefore invalidates digital signatures, so send a signed PDF alone.

The following example streams `example.pdf` from the host through the running app container, where curl can resolve the private service name:

```sh
docker compose -f dev/docker-compose.yml exec -T app curl --silent --show-error --fail-with-body \
  --form 'files[]=@-;filename=example.pdf' \
  --form-string 'name=documenti/example.pdf' \
  --form-string 'schemes[]=drive:///' \
  --form-string 'schemes[]=app:///' \
  --form-string 'preferred=drive:///' \
  http://files:8080/store < example.pdf
```

This writes to the indicated destination, so generate a unique name for each real upload.
For a local-only upload, supply just `schemes[]=app:///` and `preferred=app:///`.
Images can have up to 50 megapixels.

## Size limits

Give the app and VirtualFS the same values, in whole MiB.

| Variable | Default | Limit |
| --- | --- | --- |
| `Uploads__MaxFileMegabytes` | 16 | Each file. |
| `Uploads__MaxRequestMegabytes` | 48 | The whole request, with every file and the other fields. It must exceed the limit for each file. |

`config/uploads.ini` passes them to PHP.
The service keeps the uploaded files in memory while it converts them, so raise `memory_limit` and the container memory together with the request limit.

## Responses

| HTTP status | Meaning |
| --- | --- |
| `201 Created` | The plain-text body is the actual stored URI, for example `app:///documenti/example.pdf` if Drive failed and local storage succeeded. |
| `400 Bad Request` | A required form field or upload is missing or invalid, or the preferred root is outside the supplied list. |
| `404 Not Found` | The request path is unknown. |
| `405 Method Not Allowed` | The upload endpoint requires POST. |
| `413 Content Too Large` | A file or the whole request exceeds its [size limit](#size-limits). |
| `422 Unprocessable Content` | A file is unsupported, damaged or password-protected, or the files cannot produce the requested document. |
| `503 Service Unavailable` | Every permitted storage attempt failed, including cases where the library rejected the destination path. |

VirtualFS tries each supplied root at most once, starting with the preferred one.
Each failed attempt leaves its root and kind of error in the container log, without private details.
A lost response can leave a stored file, so reconcile uncertain writes before retrying.
The service has no download or deletion endpoint.

## Code structure

`public/index.php` handles each request from start to end with the classes of the `Amichiamoci\FsMicroservice` namespace, which Composer loads from `src/`.

| Class | Role |
| --- | --- |
| `UploadRequest` | Reads and validates the form. |
| `DocumentBuilder` | Turns the files into one document, with `FileType`, `ImageNormalizer` and `PdfNormalizer`. |
| `Storage` | Saves the document in the first `StorageRoot` that accepts it. |
| `HttpException` | Stops the request with an HTTP status and a safe message in Italian. |

After adding a class, rebuild the image to update its class map.
With the development containers running, check over HTTP that the service behaves as this document says:

```sh
docker compose -f dev/docker-compose.yml exec -T files php tests/specification.php
```

## Encrypted Google Drive storage

Supply these environment variables to the `files` service through Compose.
They have the same names and values as in the Staff Panel, which must read the documents.
For local development, write them in the untracked `.env` in the repository root and start Compose with `--env-file dev/.env --env-file .env`.
Never write them in `dev/.env`, which is tracked by git.

| Variable | Value |
| --- | --- |
| `VFS_DRIVE_CLIENT_ID` | OAuth client ID. |
| `VFS_DRIVE_CLIENT_SECRET` | OAuth client secret. |
| `VFS_DRIVE_REFRESH_TOKEN` | Refresh token for an account with write access to the target folder. |
| `VFS_DRIVE_FOLDER` | Name or path of the folder from the root of that account’s Drive, not its ID. |
| `VFS_DRIVE_BASE_KEY` | The same Base64-encoded 32-byte encryption key used by the Staff Panel. |

If Drive is unavailable or unconfigured, an upload can still succeed when its caller permits the local root.
Keep the returned canonical URI intact because the library uses it to authenticate encrypted content.

## Participant app integration

Compose sets `Application__VirtualFileSystem` on the app to the service root and waits for VirtualFS readiness before starting the app.
The typed client appends `store` to that base URL.
The app applies the same [size limits](#size-limits) before it sends the files, and reserves 1 MiB of each request for the other fields.

For a verified participant, the app chooses the extension, generates a unique filename under `documenti/` or `certificati/` and forwards only the roots authorized by the Staff API.
It checks that the returned URI contains the requested name under one of those roots, then submits it to the Staff API as `documentUri` or `certificateUri`.
An edit without a replacement file preserves the existing reference.
