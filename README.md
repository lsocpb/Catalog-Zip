# Framepack / CatalogZip

Framepack is the React interface for CatalogZip's CSV image exporter. Landing, Help and the complete upload → selection → export → download flow use the anonymous-session HTTPS API. Internal project and CLI names remain CatalogZip. CSV parsing is offline; the approved redesign adds bounded, owned lazy product thumbnails and a real archive tree/gallery. An Oracle single-VM pilot package is described in [the deployment runbook](docs/deployment/oracle-pilot.md); release hardening and pilot verification remain incomplete.

## Framepack frontend (M5)

Use Node **20.19+ in the 20.x line, or 22.12+**, and npm (verified: Node 20.19.5 / npm 10.8.2). Dependencies are pinned in one `web/package-lock.json`. Prepare HTTPS from the repository root:

The SDK version is pinned in `global.json` (currently **10.0.403**, latest patch roll-forward). If a matching private SDK is available under ignored `.artifacts/m5-redesign/dotnet/`, it can be selected in each PowerShell terminal:

```powershell
$env:DOTNET_ROOT = Join-Path (Get-Location) '.artifacts/m5-redesign/dotnet'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
dotnet --version
```

On a fresh checkout install the pinned SDK normally. The ignored local installation is not part of the repository.

```powershell
dotnet dev-certs https --trust
New-Item -ItemType Directory -Force .local/https | Out-Null
dotnet dev-certs https --export-path .local/https/localhost.pem --format PEM --no-password
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
Set-Location web
npm ci
Set-Location ..
```

Keep the ignored PEM/key private. npm launchers add this certificate to Node's trusted roots with `NODE_EXTRA_CA_CERTS`. Certificate verification remains enabled in the proxy and browser.

Run the development API from the root in one terminal:

```powershell
$env:CatalogZip__Origin = 'https://localhost:5173'
$env:CatalogZip__DataRoot = Join-Path (Get-Location) '.local/catalogzip'
dotnet run --project src/CatalogZip.Api --no-build --no-restore --no-launch-profile -- --urls https://localhost:7240
```

In a second terminal, run `cd web` then `npm run dev`. Open **https://localhost:5173**. Vite proxies `/api` to HTTPS 7240 with `secure: true` and preserves browser Origin. API Origin must be **5173** in this mode; cookie security and CSRF remain enforced, without CORS.

To serve the **production build locally**, stop the development API and run from the root:

```powershell
Set-Location web
npm run build
Set-Location ..
$env:CatalogZip__Origin = 'https://localhost:7240'
$env:CatalogZip__DataRoot = Join-Path (Get-Location) '.local/catalogzip'
$uiRoot = Join-Path (Get-Location) 'web/dist'
dotnet run --project src/CatalogZip.Api --no-build --no-restore --no-launch-profile -- --urls https://localhost:7240 --webroot $uiRoot
```

Open **https://localhost:7240**. Deep-route refresh works for Help, imports and jobs. Only known UI routes receive the SPA; API misses remain problem JSON. Private data is never served. This is local inspection, not deployment.

### Frontend checks and offline browser tests

Prepare the separate test executable from the root, then run in `web`:

```powershell
dotnet restore tests/e2e/Framepack.BrowserHost.csproj --locked-mode
Set-Location web
npm exec playwright install chromium
npm run typecheck
npm run lint
npm run build
npm test
npm run test:e2e
npm run test:visual
npm run test:proxy
npm audit
```

Playwright starts/reuses HTTPS host 7241. The proxy check starts/reuses API 7240 and Vite 5173; stop conflicting processes first. Tests require the trusted/exported certificate above. `npm test` uses controlled API responses and axe. `test:e2e` uses real API/Core/SQLite/files/sessions/CSRF/ZIP, replacing only outbound image transport inside the test executable. Synthetic sources supply success, 404 and cancellable delay; no public test endpoints or Internet. One test downloads and reads the real ZIP. `test:proxy` checks real browser Origin/cookies through Vite. Never run the browser test executable publicly.

Ignored artifacts: `.artifacts/m5/`; backend TRX: `.artifacts/m5-test-results/`. Captures cover 390×844, 768×1024, 1366×768 and 1440×900. [M5 report](docs/M5_REPORT.md) and [STATUS](docs/STATUS.md) record actual results and limitations.

Landing/review structures are explicitly **examples**. Finished results show actual ZIP entries and a separate image gallery. Per-product counts come from Core planned images; failures can reduce final files. Select all eligible applies to all catalogue products with references, independently of search. No-image products can be included for manifest records in mixed exports. Session storage holds only resource IDs, selected IDs and pending idempotent requests; no cookie/CSRF secret is read or stored. Closing a tab loses these hints; resource URLs still work within the same valid cookie session.

Downloads use a native authenticated transfer after a status check. The UI reports the request, not transfer completion; expiry/deletion can race the native request. Check browser downloads and refresh status if unavailable.

The M5 redesign uses a labelled animated CSV → folder → ZIP demonstration with no photographs in the archive window, ten-product pages and a sticky selection bar. Upload includes a public synthetic sample; provenance is in `web/public/SAMPLE.md`. Visible thumbnails use protected API routes, never direct source URLs. Defaults: 1 MiB/image, 32 MiB ephemeral shared cache, two source fetches, one attempt and ten seconds; failures use placeholders without disabling exports. Result gallery streams existing ZIP entries with leases, no extraction or extra retained copies. See [API limits](docs/API.md), [redesign report](docs/M5_REDESIGN.md) and [STATUS](docs/STATUS.md). Screenshots: ignored `.artifacts/m5-redesign/`; backend TRX: `.artifacts/m5-redesign-test-results/`. Schema 1→2 migration adds only the safe upload basename. SDK 10.0.201 is required by global.json; this task also verified a local install in ignored `.artifacts/m5-redesign/dotnet/` when the system SDK differed.

The last-four-commits stabilization separates import-preview queue wait (five seconds) from execution (ten seconds), preserves storage and transient error codes, and bounds browser image requests to four near-viewport images at a time. Transient previews have limited automatic retries; result thumbnails offer a manual retry after exhaustion. New upload actions open the upload page, with a separate link back to the previous task. Partial results state missing images above the fold. See the [stabilization report](docs/reviews/last-4-commits-fixes.md), [current API limits](docs/API.md) and captures in ignored `.artifacts/review-last4-fixes/`.

## Setup and checks

Install the stable .NET 10 SDK. `global.json` records the verified SDK 10.0.201 and permits later patches in that feature band, with previews disabled. Run from the repository root:

```powershell
dotnet --version
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
dotnet test CatalogZip.slnx --no-build --no-restore
dotnet format CatalogZip.slnx --verify-no-changes --no-restore
```

Dependencies are pinned in project files and `packages.lock.json`: CsvHelper 34.0.0, xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1, xunit.runner.visualstudio 3.1.4 and coverlet.collector 6.0.4. The SDK supplies the .NET analyzers; xUnit supplies its test analyzers. Nullable references and recommended .NET analysis are enabled, and warnings fail the build. Test-only style exceptions allow descriptive method names and inline expected arrays.

`dotnet format CatalogZip.slnx --no-restore` applies formatting fixes. CSV fixtures retain their exact bytes through Git attributes.

## Local HTTPS API (M4)

From the repository root, after building:

```powershell
dotnet dev-certs https --trust
$env:CatalogZip__Origin = 'https://localhost:7240'
$env:CatalogZip__DataRoot = Join-Path (Get-Location) '.local/catalogzip'
dotnet run --project src/CatalogZip.Api --no-build --no-launch-profile -- --urls https://localhost:7240
```

Trust the development certificate locally; do not disable TLS, cookie security or certificate validation. Listen only on localhost. `Origin` must be the exact HTTPS authority used by the client, without trailing slash. The API optionally serves Framepack's production build via `--webroot` and has no CORS access. [API.md](docs/API.md) includes the complete cookie/upload/select/export/poll/download/delete flow and [OpenAPI](docs/openapi.yaml). Bootstrap `GET /api/session` before uploading; mutations require `Origin` and `X-CatalogZip-Request: 1`; exports also require a UUID `Idempotency-Key`. Reuse that key on retries.

Configuration is under `CatalogZip` in ASP.NET configuration; use environment keys such as `CatalogZip__QueueCapacity=5`, `CatalogZip__StorageBudgetBytes=8589934592`, `CatalogZip__DownloadTimeout=00:05:00` and `CatalogZip__Export__MaximumDuration=00:10:00`. All Core limits below apply. Defaults: one worker, two concurrent downloads, five queued jobs globally, one active job/session, five starts/hour/session, twenty/IP/hour, sixty/global/hour, five imports/session, one hundred imports globally, one thousand sessions, eight download leases, two concurrent upload readers and 8 GiB managed storage. Limits are checked at startup and admission; storage reservations can reject before queue capacity is reached.

The private root contains `metadata.sqlite` (WAL), `jobs/<generated-id>/result.zip`, temporary work and persisted Data Protection keys. It is ignored by Git and must be accessible only to the host account; on Windows retain private directory ACLs. Do not place it in `wwwroot`, share it, change its links, or edit its database while the host is running. One host can own a root at a time. Schema v1 is created automatically with a recorded `user_version`; unknown versions fail startup. Future upgrades require an explicit transactional migration, described in [ADR 0002](docs/decisions/0002-single-process-web-lifecycle.md).

Sessions have a fixed 24-hour expiry. Imports last one hour (retained during active work); result access lasts one hour after completion. Expiry and queued deadlines apply to status/admission immediately, independently of physical cleanup. Cleanup runs every minute and retries transient errors. Content-free terminal metadata lasts seven days. DELETE immediately hides a job and cancels active work; subsequent cancel/delete requests return 404. Ongoing downloads may finish within five minutes before their lease is released and files are removed. Cancellation can instead preserve status through `/cancel`. Terminal summaries reflect the final lifecycle outcome while preserving historical source counters. Restart fails interrupted active work, preserves eligible queued jobs and cleans managed orphans. No power-loss or resumable-export guarantee. Backups and forensic erasure of SQLite/WAL/free pages are outside automatic cleanup; keep local volumes/backups private.

Offline HTTP/SQLite/storage tests include a real local Kestrel HTTPS smoke with controlled image sources:

```powershell
dotnet test tests/CatalogZip.Api.Tests --no-build --no-restore --filter Local_HTTPS_smoke_upload_preview_export_status_download_delete
dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m4-test-results
```

No test requires the Internet or Shopify. On restricted Windows sandboxes Schannel may require running tests in a normal user process. Dependency lockfiles include EF SQLite and MVC testing 10.0.5, TimeProvider.Testing 10.1.0 and the audited native SQLite bundle 3.0.5. [STATUS](docs/STATUS.md) records actual checks and review readiness. No public deployment or independent M4/M5 acceptance is claimed.

## CLI

```powershell
New-Item -ItemType Directory -Force .artifacts | Out-Null
dotnet run --project tools/CatalogZip.Cli --no-build -- inspect --input tests/fixtures/synthetic/variants.csv
dotnet run --project tools/CatalogZip.Cli --no-build -- plan --input tests/fixtures/synthetic/variants.csv --output .artifacts/synthetic-plan.json
dotnet run --project tools/CatalogZip.Cli --no-build -- export --input tests/fixtures/synthetic/variants.csv --output .artifacts/synthetic-export.zip
```

`inspect` prints JSON with catalogue and selected counts, product IDs, handles, selection flags, image availability and diagnostics. It does not print source URLs, titles or SKUs. Counts distinguish deduplicated gallery references, explicit variant associations and unique source strings; the image-reference count is gallery references plus variant associations. Unique-source counts include malformed and blocked references. A policy-allowed source has passed local syntax checks only; its availability and contents are unknown.

Both commands select all products by default, including products without images so their warnings stay visible. To choose a subset, copy product IDs from `inspect` and repeat `--product-id <id>` for each desired product. IDs are generated by Core from exact trimmed handles; handles, URLs and paths cannot substitute for IDs. For example, in PowerShell:

```powershell
$preview = dotnet run --project tools/CatalogZip.Cli --no-build -- inspect --input tests/fixtures/synthetic/variants.csv | ConvertFrom-Json
$id = ($preview.products | Where-Object handle -eq beta).product_id
dotnet run --project tools/CatalogZip.Cli --no-build -- plan --input tests/fixtures/synthetic/variants.csv --output .artifacts/beta-plan.json --product-id $id
```

Plans contain only selected product outputs and sources, while catalogue totals and import diagnostics describe the full import. Source-policy errors describe the selected plan. `inspect` continues to show all products and marks which are selected. Explicit empty or unknown selections are rejected by Core. Planning a product without images remains useful for preview; `export` rejects selections without any permitted sources before downloading. Archive reports include global import diagnostics and diagnostics for selected products only.

`plan` writes UTF-8 JSON with schema version 1, counts, products, ordered images, explicit associations, deduplicated sources and structured diagnostics. Existing output files are refused, protecting the input too. Use a new output path for another run. Exit codes: `0` for a completed inspection/plan (which can contain warnings or blocked sources), `2` for invalid arguments/CSV/encoding/record limit/selection, `3` for file access errors. A skipped nonempty record without a handle sets `is_partial_import`; malformed CSV fails the whole import and writes no plan. Input error codes are `INVALID_CSV`, `UNSUPPORTED_ENCODING` (invalid UTF-8 or NUL characters) and `LIMIT_EXCEEDED` (parsed-record budget); CLI argument/selection and filesystem failures use `INVALID_ARGUMENT` and `IO_ERROR`.

This actual image fragment from the synthetic `alpha` plan shows how one planned file preserves gallery and variant associations:

```json
{
  "index": 1,
  "file_name_stem": "alpha_01",
  "relative_path_stem": "products/alpha/alpha_01",
  "extension": null,
  "associations": [
    { "association_type": "gallery", "source_record": 1, "sku": null, "image_position": 1 },
    { "association_type": "variant", "source_record": 1, "sku": "DUP", "image_position": null },
    { "association_type": "variant", "source_record": 4, "sku": "LAST", "image_position": null }
  ]
}
```

The complete image object also contains `source_id`, referring to one `download_sources` entry. JSON uses `null` for absent SKU, position and extension. No filename extension or archive success status is guessed in the plan. The downloader determines the final extension from supported bytes and content type. Blocked/malformed sources keep their image indices; subsequent files keep their numbers. Plans may contain diagnostic `source_url` fields; `inspect` explicitly omits these private fields.

## Input and planning rules

The exact header aliases are listed in [SPEC F01](docs/SPEC.md). Headers are trimmed and matched without case sensitivity; duplicate aliases for the same canonical field fail. UTF-8 with or without BOM, LF/CRLF, quoted commas, escaped quotes and multiline fields are supported. Nonempty records must have the header's field count. Recognized values are trimmed; whitespace-only values count as empty. All-empty records, including records empty only after trimming, are ignored but consume a data-record index and the configurable record budget (10,000 by default, `CsvCatalogueReader.Read(..., maximumRecords: ...)`). Extra columns are discarded after determining record emptiness.

Products use ordinal trimmed-handle identity, first nonempty title and distinct nonempty SKUs. Gallery references are deduplicated per product; explicit variant references retain every source record and its possibly empty or repeated SKU. Gallery images are never assigned to SKUs automatically.

Positive gallery positions sort first, ties use first source record; unpositioned/invalid images follow, then variant-only images. Repeated gallery URLs retain their first source record and smallest valid position. A shared URL is one job source but a separate planned image in each applicable product. URL identity retains exact spelling, query values and query order after surrounding whitespace is trimmed.

Folders derive from handles, contain only ASCII letters/digits/hyphen/underscore, avoid Windows reserved names and stay within 80 characters including collision suffixes. Every colliding member receives a SHA-256 suffix. All catalogue products participate in collision resolution, even when only a subset is selected. Product and source IDs use full lowercase SHA-256 digests; they are deterministic local identities, not authorization tokens.

The URL policy requires HTTPS, port 443, exact host `cdn.shopify.com`, no credentials and no fragment. The downloader validates every address in the DNS answer at connection time, then connects directly to a vetted IP while retaining the original TLS hostname/SNI and normal certificate validation. Special-purpose, private, loopback, link-local, multicast, mapped-private and transition addresses are blocked. Proxy, cookies, redirects, automatic decompression and ambient credentials are disabled. JPEG, PNG and WebP require a matching media type and signature. This is not full image decoding or malware scanning.

## Export results and limits

```text
export --input <csv> --output <zip> [--product-id <id> ...] [--overwrite]
```

All products are selected by default. The export streams each exact unique source URL once (up to three attempts for transient failures), preserving query parameters. Downloads use a unique private directory in the current user's temporary directory, with owner-only permissions on Unix. Partial attempt files and working files are removed on completion, failure or cancellation. Cleanup errors are reported as `CLEANUP_FAILED`, separately from the original error. The local user's temp/output directories must be private; this CLI does not provide web sessions or filesystem encryption.

The ZIP contains `products/<folder>/<folder>_<index>.<extension>`, `manifest.csv`, `errors.csv` and `README.txt`. Source CSV is excluded. One source shared by products creates a file in each applicable folder. Explicit variant associations remain separate manifest rows; gallery images are not assigned to every SKU. Failed images leave index gaps. Selected products without images get `no_image` records in a mixed export.

Manifest columns are `product_id, handle, title, sku, association_type, source_record, image_position, source_url, archive_path, status, error_code, bytes, sha256`. Error columns are `severity, code, product_id, source_record, source_url, message`. CSV is UTF-8 with proper quoting and CRLF record separators. Potential spreadsheet formulas, including after whitespace/control prefixes, receive a leading apostrophe; an existing leading apostrophe is also prefixed, making recovery unambiguous. This applies to all report cells. See the archive README for the exact rule. Private reports deliberately include full URLs; ordinary CLI summaries do not.

ZIP image payloads are copied asynchronously from working files. A bounded 64 KiB buffer handles synchronous ZIP metadata writes in the .NET 10 library. The archive is written to `.catalogzip-<random>.tmp` beside the target, closed and then renamed into place. Existing output is refused by default, including a file created during export. `--overwrite` explicitly permits replacement after successful packaging. Failure/cancellation preserves an earlier file and removes the unfinished result. Input and output must differ. Press Ctrl+C for cooperative cancellation; abrupt process termination cannot guarantee cleanup (restart recovery is outside M3).

Existing path components are resolved to detect aliases conservatively, with case-insensitive comparison; on Windows the input is also held open without delete sharing until publication. Avoid changing paths, links or mount points while an export runs: path checks and publication do not provide complete protection against concurrent filesystem changes. Unix filesystem behavior has not been verified in this environment.

| Limit | Export default |
|---|---:|
| CSV input | 5 MiB |
| Parsed data records | 10,000 |
| Selected products | 100 |
| Unique selected URL strings, including blocked sources | 500 |
| Planned product/image archive entries, including blocked indices | 1,000 |
| Response body per attempt | 20 MiB |
| Response body bytes read by the application across the job, including failed attempts/retries | 250 MiB |
| Uncompressed archived image bytes, counting product copies | 500 MiB |
| Uncompressed reports combined (additional local expansion guard) | 20 MiB |
| Whole export duration, including parsing/retries/packaging | 10 minutes |
| Individual request/body attempt | 30 seconds |
| Concurrent downloads | 2 |
| Total attempts per source | 3 |

Limits are configurable through Core's `ExportLimits` for embedding and small deterministic tests; the CLI uses the defaults. `inspect`/`plan` retain their existing record limit and offline behavior. Actual stream reads enforce byte limits even when Content-Length is absent or incorrect; a read that crosses a limit is counted before cancellation, with at most one 64 KiB read per active download in flight. Image size violation is a per-source failure; aggregate/deadline/archive budget violations fail the whole export. The archive image budget excludes reports and does not multiply files by manifest association count.

Retry covers transport errors, per-attempt timeout, 429 and 500/502/503/504. Backoff starts at 250 ms and doubles; Retry-After dates/deltas are honored up to 10 seconds, always within the job deadline. There is no retry for 404, blocked destinations, invalid image contents or exceeded limits.

The separate report limit is an additional local resource guard: repeating long titles or URLs across many association rows must not create enormous CSV reports from a small input. It counts actual UTF-8 bytes of all three reports before compression and fails with `LIMIT_EXCEEDED`. It does not consume or reduce the SPEC image-byte budget.

| Export exit code | Meaning |
|---|---|
| `0` | All sources downloaded; ZIP published. Import/no-image warnings can still be present. |
| `4` | Partial success with ZIP, or a completed archive with cleanup warnings. |
| `3` | Export failed; no new ZIP published. Includes invalid CSV/selection, no exportable/successful source, I/O, aggregate budget or deadline. |
| `130` | Cancelled; no new ZIP published. |
| `2` | CLI argument syntax error, before starting export. |

The JSON summary distinguishes `source_count`, `processed_source_count`, `successful_source_count`, `failed_source_count`, `archive_image_count`, `manifest_association_count` and `manifest_record_count` (associations plus `no_image` rows). On a fatal interruption, processed counts include only sources with terminal results; in-flight/unstarted sources are not labelled failed. `received_bytes` counts bytes read from response bodies, including unsuccessful attempts; responses rejected by headers are disposed without reading their bodies. Transport-level buffering and protocol overhead are not counted. `is_partial_import` reveals skipped input records. `source_error_counts`, a job `error_code` and `cleanup_errors` remain available even without ZIP. No successes means `NO_IMAGES_DOWNLOADED`; no permitted selected sources means `NO_EXPORTABLE_IMAGES`. Other added codes are `OUTPUT_EXISTS`, `INVALID_ARCHIVE_PATH` and `CLEANUP_FAILED`; download/report codes follow SPEC F06. No full URLs, titles, SKUs or raw exception messages appear in export summaries.

## Fixtures and privacy

`tests/fixtures/synthetic/` contains invented, versioned fixtures, including variant associations absent from the real export. Tests also exercise generated small CSV inputs and the actual CLI process. No test needs a live CDN.

Place the optional real export, unchanged, at `tests/fixtures/private/products_export.csv`. That entire directory is ignored by Git. The real-fixture test runs when present and is explicitly skipped otherwise; synthetic tests still run. Acceptance expects 26 data records, 17 products, 18 unique gallery URLs, zero explicit variant associations, wax 3 images, complete snowboard 1 and minimal snowboard 0 with `NO_IMAGES`.

```powershell
dotnet run --project tools/CatalogZip.Cli --no-build -- inspect --input tests/fixtures/private/products_export.csv
dotnet run --project tools/CatalogZip.Cli --no-build -- plan --input tests/fixtures/private/products_export.csv --output .artifacts/private-plan.json
dotnet run --project tools/CatalogZip.Cli --no-build -- export --input tests/fixtures/private/products_export.csv --output .artifacts/private-export.zip
```

Plans deliberately contain private catalogue fields and full source URLs for traceability. Keep them under ignored `.artifacts/` or another private location; do not publish them or paste them into shared logs. Local fixture evidence is stored in ignored `tests/fixtures/private/fixture-summary.json`. Raw CSV content is never copied into project documentation.

Export commands above perform live downloads and are opt-in; no acceptance test requires public networking. On restricted Windows sandboxes Schannel can fail before TLS handshake with `0x8009030E`; run the offline test suite in a normal user process to exercise its local TLS test. Do not disable certificate validation. Use fresh output names or explicitly request `--overwrite` when repeating examples.

Module boundaries: Core owns CSV/catalogue/planning, outbound address/connection policy, streaming downloads, reports and shared CLI/plan export orchestration. CLI owns arguments, Ctrl+C and presentation. API owns HTTP/session checks, SQLite lifecycle, private files, admission, worker and leases. React owns interaction and presentation, with no duplicate planner. Core has no CLI, ASP.NET, SQLite or frontend dependency. Tests cover controlled HTTP/time/storage, the resolver-to-socket boundary, actual TLS and CLI/API/browser flows. See [docs/STATUS.md](docs/STATUS.md) for executed checks and remaining M6 work.
