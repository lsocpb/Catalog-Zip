# Local API contract (M4)

The API is same-origin HTTPS only. M5 optionally serves Framepack's built frontend via `--webroot`; see README for production-build inspection and HTTPS Vite proxy setup. The approved M5 redesign adds owned previews and additive import fields; session, CSRF and export semantics remain unchanged. [openapi.yaml](openapi.yaml) describes the wire contract. All responses use `Cache-Control: no-store`; errors are `application/problem+json` with a stable `code` extension. Error text contains no source URL, local path or exception details. A broken download transport is aborted, with its lease released, rather than receiving a second error body.

## Approved M5 previews

Import JSON adds `fileName` (sanitized upload basename, maximum 240 characters), and each product adds `imageCount` and nullable `thumbnailUrl`. Count is Core planned images per product: one distinct URL within that product, including blocked indices, regardless of variant association multiplicity. It does not predict successful files. Upload and GET import metadata still make no source requests.

`GET /api/imports/{id}/products/{productId}/preview` verifies the session's owned available import, chooses the first policy-allowed planned source, and revalidates availability after fetching. No query parameters/URLs accepted. It returns validated original image bytes (JPEG, PNG, WebP), 404 for unavailable imports or permanently unavailable source images, 429 `PREVIEW_LIMIT` for capacity, 429 `STORAGE_LIMIT` for disk admission, 503 `PREVIEW_FAILED` for transient source failure, or 504 `PREVIEW_TIMEOUT` for execution timeout. Failure never changes catalogue/export eligibility. Browser requests only images near the viewport, with at most four simultaneous requests and at most three attempts for transient responses. A result-gallery thumbnail that exhausts these attempts offers a manual retry.

Defaults: 1 MiB/image (configurable maximum 2 MiB), five seconds waiting for one of two download slots, then ten seconds execution, one source attempt; at most ten distinct in-flight source tasks and sixteen active responses; 100 source starts/import, 120/session/hour and 600/global/hour. Concurrent requests for one source share a task. Successful bytes and permanent source failures are cached within the import; transient failures and capacity errors are removed from the cache for a later attempt. A 32 MiB shared memory budget (maximum configurable 64 MiB) reserves full capacity for in-flight sources and rejects new sources when full; it does not evict and refetch existing successes. At most sixteen response references can temporarily retain up to one image each beyond cache invalidation. Admission reserves image limit + 64 KiB per fetch against the existing private disk budget and active export reservations. M2 host, DNS, TLS, redirect, signature/media and streaming byte checks remain enabled. There is no server image decoder/resizer. Failed or overly large previews use a UI placeholder.

Temporary downloaded preview files live only in generated private workspace directories, are removed after reading, and count toward actual storage until removed; cleanup retries failed removal. Available-import checks revoke access immediately at expiry/delete; cleanup discards cached content, cancels deleted-import fetches and protects active workspaces. Graceful shutdown waits for in-flight fetches; restart clears all ephemeral cache/workspaces. Counters/cache are process-local. No additional persistent image artifact or public image endpoint is introduced.

`GET /api/exports/{id}/contents` returns `{fileName, archiveBytes, folders:[{productId,title,name,files:[{id,name,path,bytes,imageUrl}]}], reports:[{name,bytes}], noImageProductCount}`. `archiveBytes` is the actual compressed ZIP file length in bytes, read under the existing lease. Paths are **archive-relative output names**, never physical paths or source URLs. The server reads the actual ZIP directory, matches existing image entries against its retained Core plan and known report names, and includes only archived files. `noImageProductCount` counts selected products with no planned images; missing downloads are separately described by status/summary/errors.csv. `fileName` is `framepack-export-YYYY-MM-DD.zip` using the job creation date in UTC, matching Content-Disposition.

`GET /api/exports/{id}/images/{fileId}` accepts only a server-issued opaque SHA-256 ID; no query parameters or entry paths. It rechecks ownership/availability, resolves the ID against that job's actual entries and streams a single existing image without extraction or source HTTP. Both endpoints use existing archive leases (eight globally), plus two ZIP reader slots; image streams use at most one reader slot so metadata can proceed. Image requests have sixteen active slots and sixteen bounded waiting slots, at most two seconds waiting for admission, ten seconds waiting for the image reader and twenty seconds streaming with 64 KiB buffers; entry size is limited to the existing 20 MiB image bound. Capacity responses are 429 `PREVIEW_LIMIT` with `Retry-After: 1`. Metadata is bounded to 1,000 images plus three reports. No extra image/thumbnail copies occupy retained storage; only the existing ZIP does. New reads after expiry/delete return 404; an already leased stream may finish within its timeout while cleanup waits. Every response is private `no-store` with `nosniff`. Browser cache is not an authorization mechanism.

## Session and CSRF

First call `GET /api/session` and wait for 204. It creates/reuses `__Host-CatalogZip`, a random 256-bit Secure HttpOnly SameSite=Lax cookie scoped to `/`, without Domain. The server stores its hash and a fixed 24-hour deadline. No account or Shopify login is required. The SPEC CSRF protection is the combination of exact configured `Origin` and `X-CatalogZip-Request: 1` on **every mutation**, including multipart uploads and cancellation. This header is the CSRF value; bootstrap intentionally has no JSON token body. Missing/null/foreign Origin or missing/wrong header yields 403 `CSRF_REJECTED`. No CORS access is enabled. Do not put credentials, CSRF headers or session cookies in URLs or logs.

Missing/expired session: 401 `SESSION_REQUIRED`; call bootstrap again. Valid-session requests for absent, foreign, deleted or expired resources return the same 404 `NOT_FOUND`. HTTP is rejected with 400 `HTTPS_REQUIRED`; there is no local security bypass.

## Resources

| Method and path | Behavior |
|---|---|
| GET `/api/session` | 204/no-store; set/reuse anonymous cookie |
| POST `/api/imports` | One multipart part named `file`; 201 + Location + preview |
| GET `/api/imports/{id}` | 200 preview; never fetches images |
| DELETE `/api/imports/{id}` | 204; 409 `IMPORT_IN_USE` until active job stops; absent/previously removed 404 |
| POST `/api/exports` | `{ "importId": "...", "productIds": ["..."] }` and UUID `Idempotency-Key`; 202 + Location + `{jobId,statusUrl}` |
| GET `/api/exports/{id}` | 200 state, counters, deadlines, terminal summary and download availability |
| POST `/api/exports/{id}/cancel` | 204; cancel queued/running, preserve status; terminal requests are no-ops |
| GET `/api/exports/{id}/download` | 200 ZIP attachment named `framepack-export-YYYY-MM-DD.zip` for owned completed, unexpired result; otherwise 404 |
| DELETE `/api/exports/{id}` | 204; immediately hide, cancel active work and request file cleanup; subsequent requests for deleted/expired resources return 404 |

Preview includes importId/expiresAt, parsedRecordCount/isPartial, catalogue counts, products (`productId`, handle, title, skus, hasImages) and diagnostics (severity/code/message/productId/sourceRecord). URLs and physical paths are omitted. Names and uploaded MIME types are ignored. File bytes are capped while reading at Core's default 5 MiB, plus a separate 64 KiB multipart envelope allowance; exactly one part, bounded boundary/headers and two concurrent readers. Raw CSV exists only in the bounded parse buffer and is discarded; normalized required fields persist. Invalid/malformed multipart is 400 `INVALID_UPLOAD`; CSV/encoding errors are 400 `INVALID_CSV`/`UNSUPPORTED_ENCODING`; record/byte overflow is 413 `LIMIT_EXCEEDED`.

Export selection contains server-issued IDs from that owned import. Unknown/empty selection: 400 `INVALID_SELECTION`; no permitted sources: 400 `NO_EXPORTABLE_IMAGES`; known Core limits: 400 `LIMIT_EXCEEDED`. Clients never supply download URLs, paths or a plan. Additional unknown JSON properties have no effect. A malformed JSON request is 400 `INVALID_REQUEST`; invalid/missing UUID key is 400 `INVALID_IDEMPOTENCY_KEY`.

Keys are session scoped; fingerprint is import ID plus sorted distinct product IDs. Concurrent matching requests create one row. Initial acceptance and matching replays **always** return 202 and the same Location, including terminal outcomes. Replay lookup precedes fresh-job validation (import expiry/deletion, active job, queue, rate or storage checks). Changed payload: 409 `IDEMPOTENCY_CONFLICT`; deleted/expired job: 404. Keep the same key for retries, new key for a new job. Keys remain as content-free metadata for seven days after completion.

Fresh acceptance can return 409 `ACTIVE_JOB`, 429 `QUEUE_FULL`, `RATE_LIMITED`, `STORAGE_LIMIT`, `IMPORT_LIMIT`, `UPLOAD_BUSY`, `SESSION_LIMIT` or `DOWNLOAD_LIMIT`. A rejected admission does not reserve its key or create a job. Capacity is five **queued** jobs plus one executing job globally, one nonterminal job per session. The HTTP response does not wait for export; disconnecting after admission does not cancel it.

## State, time and lifecycle

`queued → downloading → packaging → completed | completed_with_errors | failed | cancelled`. Only actual terminal source results count as processed; `failed = processed - succeeded`. No ETA. Poll every approximately two seconds; stop on terminal state. Progress is sampled, so fast phases may not appear in polling. `sourceCount`, processed/succeeded/failed, receivedBytes, createdAt/deadline/expiresAt, cancelRequested, downloadAvailable, errorCode and safe Core summary are returned. At least one image success permits a ZIP; zero successful images is failed `NO_IMAGES_DOWNLOADED`. Job-wide limits/deadline fail with `LIMIT_EXCEEDED`. Cancellation is `JOB_INTERRUPTED`; restart of interrupted work is failed `JOB_INTERRUPTED`. Download Core errors keep the codes in SPEC F06.

The durable summary describes the final lifecycle outcome, including cancellation, host interruption, deadline and missing-artifact overrides. Its outcome/errorCode agree with state/errorCode. Failed/cancelled outcomes have zero archive/manifest counts; source-result counters and received bytes remain historical work counters, without implying a downloadable ZIP. Startup repairs summaries written by earlier M4 versions without moving their existing expiry deadlines.

Deadline is ten minutes from acceptance, including queue wait. Each short metadata operation captures one clock timestamp and resolves overdue queued jobs to failed/LIMIT_EXCEEDED before admission/status decisions, independently of cleanup. Those jobs complete logically at their recorded deadline; reservation release is persisted once. Expired sessions/imports do not consume logical capacity (imports retained by running work still do). This does not reclaim physical disk bytes. Import expiry is one hour, with retention while a job is active. Every job has an independent plan, so terminal status/ZIP survives later import removal. Result access expires one hour after terminal completion, even before cleanup. Expiry is separate from the terminal state. DELETE hides resources immediately; cancellation preserves terminal status until its usual expiry. A cancel racing completion wins if its request flag is recorded before completion takes the lifecycle gate; a completed job is unaffected by later cancel. Both cancel and delete return 404 for deleted/expired resources; idempotent deletion describes its effect, not a repeated 204 response.

Cleanup runs every minute, plus after execution/delete. It removes content/snapshots after result expiry/delete, failed/cancelled workspace files, expired imports, seven-day terminal metadata and expired sessions. Missing files are harmless; transient delete failures remain eligible for retry. Active worker files are protected. A download acquires an atomic lease before opening the response, max eight globally. Existing responses may finish after expiry/delete, with a five-minute maximum; completion, disconnect, timeout and transport error dispose the stream and release the lease. New downloads return 404 immediately. No range/resume contract is provided.

Restart fails interrupted downloading/packaging jobs, clears process-local leases, removes managed partial/orphan files, and continues queued jobs only before their original deadline. Repeated recovery is safe. Missing completed artifacts are failed `ARTIFACT_MISSING` at startup. There is no guarantee of recovery from power loss or exports resuming halfway through.

## Full PowerShell flow

Start the HTTPS host using README, then run from the repository root. The cookie jar and result are private ignored local artifacts. No `--insecure` is needed with the trusted development certificate.

```powershell
$origin = 'https://localhost:7240'
$jar = '.artifacts/m4-cookies.txt'
New-Item -ItemType Directory -Force .artifacts | Out-Null
curl.exe --fail-with-body -c $jar "$origin/api/session"
$preview = curl.exe --fail-with-body -b $jar -H "Origin: $origin" -H 'X-CatalogZip-Request: 1' -F 'file=@tests/fixtures/synthetic/variants.csv' "$origin/api/imports" | ConvertFrom-Json
curl.exe --fail-with-body -b $jar "$origin/api/imports/$($preview.importId)"
$body = @{ importId = $preview.importId; productIds = @($preview.products.productId) } | ConvertTo-Json -Compress
[IO.File]::WriteAllText((Join-Path (Get-Location) '.artifacts/m4-request.json'), $body)
$key = [guid]::NewGuid().ToString()
$job = curl.exe --fail-with-body -b $jar -H "Origin: $origin" -H 'X-CatalogZip-Request: 1' -H "Idempotency-Key: $key" -H 'Content-Type: application/json' --data-binary '@.artifacts/m4-request.json' "$origin/api/exports" | ConvertFrom-Json
curl.exe --fail-with-body -b $jar "$origin$($job.statusUrl)"
# Repeat status every ~2s until terminal. Only completed states have a downloadable ZIP.
curl.exe --fail-with-body -b $jar -o .artifacts/m4-result.zip "$origin$($job.statusUrl)/download"
# Optional cancel instead of waiting:
# curl.exe --fail-with-body -b $jar -X POST -H "Origin: $origin" -H 'X-CatalogZip-Request: 1' "$origin$($job.statusUrl)/cancel"
curl.exe --fail-with-body -b $jar -X DELETE -H "Origin: $origin" -H 'X-CatalogZip-Request: 1' "$origin$($job.statusUrl)"
curl.exe --fail-with-body -b $jar -X DELETE -H "Origin: $origin" -H 'X-CatalogZip-Request: 1' "$origin/api/imports/$($preview.importId)"
```

That manual export uses real CDN requests if the synthetic URLs exist. The reproducible **offline local HTTPS smoke**, with controlled image responses and real Kestrel/SQLite/files/ZIP, is:

```powershell
dotnet test tests/CatalogZip.Api.Tests --no-build --no-restore --filter Local_HTTPS_smoke_upload_preview_export_status_download_delete
```

It trusts only its generated test certificate through a custom root store, retains hostname validation, and changes no production downloader policy. On Windows use a normal user process if the restricted sandbox blocks Schannel. No Internet or Shopify is needed by tests.
