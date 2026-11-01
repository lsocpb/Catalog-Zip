# CatalogZip — Specification

Version: 1.1 · 2026-10-31 · Status: implementation-ready for a local prototype, not approved for public launch.

This document defines WHAT the product must do. IMPLEMENTATION_PLAN.md defines delivery order and technical tasks. Requirements here take precedence over examples and task notes. Record changes explicitly; do not silently expand scope. Per the explicit M5 brief, Framepack is the user-visible name; CatalogZip remains the internal project name. No brand clearance is claimed.

## 1. Product and release boundaries

A standalone web utility that turns a Shopify product CSV into product-organized image files in a ZIP archive. Users do not connect their Shopify account or install an app in their store. They upload a CSV, inspect products, select products, start export and download the result.

Primary use case: a merchant or agency needs actual product image files for a catalogue, creative work or migration. The commercial hypothesis is convenience and structured output, not a unique invention. Demand for this particular product remains unvalidated.

Release scopes:
- LOCAL: import, plan, download, archive and reports through a developer CLI; no public HTTP surface.
- BETA: complete web flow with sessions, job ownership, hard limits, safe outbound requests and expiry. Small, invited audience.
- COMMERCIAL: separately scoped after user validation. No checkout or billing in LOCAL/BETA.

Non-goals: mobile/desktop application, Shopify API/OAuth, full shop backup, arbitrary URL downloader, video/3D/HTML assets, image editing, generated alt text, AI API integration, automatic store migration, organization accounts, subscriptions or marketplace submission.

## 2. Evidence already available

User supplied products_export.csv from their dev store. Prior inspection and one live download test established:
- 26 data records, 17 distinct nonempty Handle values.
- 18 distinct nonempty Image Src URLs, all on cdn.shopify.com.
- 18 successful HTTP 200 JPEG downloads, total 1,781,881 bytes at the time of testing.
- All Variant Image cells empty; this input does NOT validate variant-image associations.
- selling-plans-ski-wax has 3 gallery images.
- the-complete-snowboard has 5 CSV records but 1 gallery image.
- the-minimal-snowboard has no image.

Treat network observations as historical, not permanent guarantees. Preserve the original fixture unmodified and calculate its SHA-256 when adding it locally. Keep this private fixture outside public Git by default. A synthetic fixture covers variant-image cases and must be described as synthetic.

## 3. Functional requirements

### F01 — Input
Accept UTF-8 CSV, with or without BOM; correctly handle quoted commas, embedded line breaks, CRLF/LF and empty cells. Use a maintained CSV parser, never string splitting. Ignore fully empty records. Reject malformed CSV, unsupported encoding, ambiguous duplicate canonical headers and files lacking a handle or any recognized image URL column. Extra columns are ignored; do not retain descriptions, prices or metafields unnecessarily.

Header aliases, matched after trimming and case-insensitive comparison:
| Canonical field | Supported aliases |
|---|---|
| productHandle | Handle; URL handle |
| title | Title |
| sku | Variant SKU; SKU |
| imageUrl | Image Src; Product image URL |
| imagePosition | Image Position |
| variantImageUrl | Variant Image; Variant image URL |

These aliases are an explicit compatibility contract; newer names need synthetic tests until verified against another real export. No fuzzy header guessing. source_record is the 1-based data-record index, excluding the header. Fully empty records (including blank lines) are ignored for catalogue construction but consume an index and count toward the parsed-record limit; the next record is not renumbered. A quoted multiline field remains one record. Do not use physical line numbers or the parser's header-inclusive row number directly.

### F02 — Catalogue model
Group rows by nonempty, trimmed handle using ordinal identity. Never assign a blank-handle row to the preceding product. Such a nonempty row is skipped with MISSING_HANDLE, making the import partial but explicit.

Use first nonempty title per group; conflicting nonempty titles generate a warning. Collect distinct nonempty SKUs without inventing missing ones. A variant is not identified by SKU alone: empty and duplicate SKUs are possible. Preserve source record identity for explicit variant associations.

Maintain separate product, image reference, variant association and download source concepts. Product gallery images are not automatically images of every SKU. Include explicit Variant Image references even if absent from the gallery; preserve their source-record/SKU association.

### F03 — Duplicates, ordering, paths
Deduplicate downloads across the job by exact absolute URL, preserving query strings and their order. Do not remove version or transform parameters. Within a product, a gallery/variant reference to the same URL produces one output image with all associations retained. Across products, a shared URL is downloaded once but written into each applicable product folder.

Ordering within product: positive gallery positions ascending, ties by first record occurrence. Missing/invalid positions follow positioned images in first-occurrence order and generate diagnostics. Variant-only images follow the gallery in first-occurrence order. Conflicting positions for a duplicate URL use the smallest valid position and a warning.

Product folders use safe slugs derived from handle, not guessed SKU. Limit the entire folder name to 80 characters, including any collision suffix; allow ASCII letters/digits/hyphen/underscore and normalize other characters to separators; fallback to product. Resolve collisions, including case-insensitive collisions, by suffixing every member of a collision group with _ plus the first 8 lowercase hex characters of SHA-256 of its UTF-8 trimmed handle. Shorten the base to fit; extend the suffix if needed to resolve further collisions. Calculate folders against the full catalogue so selection and input order do not change a product's folder. No absolute paths, traversal components, trailing dot/space or Windows reserved names.

Image filenames: <folder>_01.jpg, incrementing per product. Assign indices to all distinct nonempty image references in the ordering above, including malformed or policy-blocked URLs; failures leave index gaps and never renumber later images. URL syntax/host policy checks need no network access and run during planning; destination-IP checks wait until download. Final extension comes from recognized bytes and validated content type.

### F04 — Preview
Display product count, reference count, unique download-source count, no-image products, selected products and diagnostics. Selection uses server-issued product IDs, not client-submitted URLs or filesystem paths. Selected products and zero-image products are clearly identified.

**Approved M5 redesign scope change (2026-11-01):** parsing/import metadata remains offline, but product selection may lazily request one representative image per visible product through an owned same-origin API endpoint. Counts come from Core's distinct planned images per product, including blocked reserved indices; they are not successful-download counts. The endpoint chooses an allowed source from the existing model, never accepts a URL, and uses all F05 network/type safeguards. Bound requests, bytes, time, cache and concurrency; cache failures and deduplicate shared sources. Preview failure does not change product eligibility or create an export. Invalidate access on import expiry/deletion; clear ephemeral previews on restart.

Completed exports expose actual folder/file metadata and individual existing image entries under the same session ownership, expiry, deletion and lease rules as ZIP download. Never expose physical paths or accept client archive paths/URLs. No source re-downloads, extra persistent copies or whole-ZIP browser buffering. The result groups protected image entries by their actual product folders, with searchable names and reports listed separately. Original validated JPEG/PNG/WebP bytes may be displayed without server resizing or decoding; no new conversion capability is implied. Defaults and precise resource bounds are in API.md.

### F05 — Download
Support JPEG, PNG and WebP bytes unchanged. Validate supported media type and matching file signature; reject HTML, SVG, empty or mismatched bodies with an error. Signature checking is not a full image-decoding guarantee; do not claim malware scanning or original-resolution recovery.

Only HTTPS on port 443, exact allowed host cdn.shopify.com initially, no embedded credentials or fragment. Reject unsupported sources with diagnostics, never silently widen the allowlist. Disable redirects for v0.1. Any future redirect support requires the same validation on every hop.

Resolve and validate destinations at connection time; prevent private, loopback, link-local, multicast and special-use IPv4/IPv6 targets. Classify IPv4-mapped IPv6 by its embedded IPv4 address; conservatively reject NAT64, 6to4 and Teredo ranges in v0.1. Cover CGNAT, metadata/link-local, unique-local, benchmarking and 0.0.0.0/8 ranges in tests. Reject a DNS result containing any prohibited address. Connect only to a vetted resolved address while keeping the original hostname for TLS SNI and certificate validation. Do not perform an unrelated second DNS lookup after validation, rewrite the request URI to an IP, or bypass certificate validation. Disable automatic proxy and cookie use. Do not send user authorization or Shopify credentials.

Stream response to temporary disk storage with actual byte accounting. Retry at most twice after the first attempt for transport failures, timeout, 429 and selected transient 5xx; bounded backoff honors a bounded Retry-After. No retries for 404, unsafe source, invalid type or size violations. Delete partial attempt files; retry traffic counts toward total downloaded-byte budget.

### F06 — Output
ZIP contents: products/<folder>/<filename>, manifest.csv, errors.csv, README.txt. No empty product folders are required.

manifest.csv contains one record per product/image association (gallery or explicit variant association), plus a no-image record for selected products without images. Columns: product_id, handle, title, sku, association_type, source_record, image_position, source_url, archive_path, status, error_code, bytes, sha256. Exact association_type values are gallery and variant; no_image records use an empty association_type.

Emit one gallery association per product/URL, using the first gallery source_record and smallest valid gallery image_position, with empty sku. Emit one variant association per source record with a nonempty Variant Image, preserving that row's sku even if empty or duplicated. If one row uses the same URL in both image columns, emit both associations pointing to one file. Repeated gallery URLs do not add manifest rows; repeated explicit variant references on different records do. A variant association's image_position is empty. Within each product, order by planned image index, gallery before variants, then source_record.

Exact status values are downloaded, failed and no_image. Only downloaded records have archive_path, bytes and sha256; their error_code is empty. Failed records have a stable error_code and no archive_path, even if an index was reserved. For no_image, sku and all image/source fields are empty and error_code is NO_IMAGES. No expired or unvalidated source is labelled downloaded.

errors.csv columns: severity, code, product_id, source_record, source_url, message. Exact severity values are warning and error. Include relevant import diagnostics and per-image errors. CSV output has stable ordering, proper quoting and spreadsheet-formula-injection protection for untrusted fields. Explain any protective text prefix in README. Full URLs may be included in the user's private archive for traceability, never in analytics or ordinary application logs.

Use stable codes across plan, archive and API: MISSING_HANDLE, CONFLICTING_TITLE, MISSING_IMAGE_POSITION, INVALID_IMAGE_POSITION, CONFLICTING_IMAGE_POSITION and NO_IMAGES for import/planning warnings; INVALID_IMAGE_URL for malformed URLs and UNSUPPORTED_SOURCE for URL-policy rejections. Download errors use UNSAFE_DESTINATION, REDIRECT_BLOCKED, HTTP_ERROR, DOWNLOAD_TIMEOUT, DOWNLOAD_FAILED, INVALID_IMAGE_TYPE or IMAGE_TOO_LARGE as applicable. Job-wide budget violations use LIMIT_EXCEEDED; interrupted jobs use JOB_INTERRUPTED. Additional distinct cases may add documented codes with tests; consumers must not parse message text.

README explains naming, counts, ordering, scope, missing-image handling and that images were not converted. Results are the same for the same input/configuration except execution metadata and ZIP timestamps; binary-identical ZIPs are not required.

### F07 — Limits and partial failures
Configurable BETA defaults: input 5 MiB, 10,000 parsed records, 100 selected products, 500 unique selected URLs, 20 MiB per download attempt, 250 MiB total response-body bytes per job including retries, 10 minutes maximum job duration including queue wait. Limit total planned archive image entries to 1,000 and total uncompressed archive image bytes to 500 MiB to account for cross-product duplication.

Validate known limits before enqueue. Enforce response-body limits while streaming, even without Content-Length, using concurrency-safe job-wide accounting that includes failed attempts and retries. The archive-image byte budget counts each successful product/URL output once, not each downloaded source or manifest association; check actual file sizes including cross-product copies before writing archive entries. A 15 MiB source shared by 40 products needs 600 MiB of archive image bytes and fails the 500 MiB limit despite using only 15 MiB of download budget.

A per-image failure may yield completed_with_errors if at least one image succeeded. Exceeding job-wide byte/entry/disk/time budgets fails the job and removes incomplete output. A job with zero successful images is failed and has no downloadable success ZIP. Selecting only products without valid sources is rejected before enqueue. Source-image failure never becomes a fake blank image.

### F08 — Web jobs and ownership
Imports: validated → expired/deleted. Jobs: queued → downloading → packaging → completed/completed_with_errors/failed/cancelled. Completed jobs may expire or be deleted. Expiry is an artifact lifecycle condition; retain terminal outcome separately for debugging without source content.

One export worker, bounded queue, at most 2 outbound downloads concurrently. Default 1 nonterminal job/session, 5 queued jobs globally, 5 export starts/hour/session, plus configurable IP/global limits. API returns honest processed/succeeded/failed counts; no guessed ETA. Monotonic state transitions, no cross-session access.

Session ownership via random opaque token stored in Secure HttpOnly SameSite=Lax cookie; no accounts. The frontend first calls GET /api/session, which creates a session cookie if absent and returns 204 with Cache-Control: no-store. This bootstrap must finish before uploading. Every mutation requires an existing session, an Origin matching the configured application origin and X-CatalogZip-Request: 1; reject missing/null/foreign Origin or missing custom header with 403, including multipart uploads. Same-origin deployment only; no cross-origin credentialed API access. Job IDs alone are not authorization. Missing/foreign resources return non-disclosing 404. Poll every approximately 2 seconds and stop at terminal states.

POST /api/exports takes JSON {importId, productIds} and a required Idempotency-Key header (a client-generated UUID), never a body idempotency key. Scope keys to the session and fingerprint the import ID plus the sorted distinct product IDs. Initial acceptance and matching replays both return 202 with {jobId, statusUrl} and Location pointing to statusUrl, even for terminal jobs; GET statusUrl gives current state. A changed fingerprint returns 409 IDEMPOTENCY_CONFLICT. Look up replays before fresh-job checks such as import expiry or queue limits; a replay never starts another job. For an expired/deleted job return 404 instead. Retain the key mapping with content-free job metadata for 7 days; the frontend reuses a key for retries and uses a new key for a new export.

Imports expire after 1 hour, unless retained by a nonterminal job. Export creation must atomically validate and retain its import against concurrent expiry/deletion. Each accepted job owns a self-contained plan snapshot; later import deletion must neither cascade to the job nor break its status/download endpoints. Delete snapshots with expired/deleted results, retaining only content-free terminal metadata.

Files/results expire 1 hour after terminal completion; cleanup runs every minute. Acquire a bounded download lease atomically with the availability check. Expiry/deletion immediately blocks new downloads with 404; an existing transfer may finish within its configured maximum response duration. On completion, disconnect or timeout, dispose its stream and release the lease; defer physical deletion until all leases are released. Cleanup must not delete an open response file, including on Windows. Provide cancellation/deletion and handle it during transfer or packaging. On restart, mark interrupted downloading/packaging jobs failed with JOB_INTERRUPTED, release queue state and clean orphan files. No resume guarantee.

### F09 — Privacy and operations
Store only normalized fields needed for export. Delete raw CSV after parsing; retain normalized import until expiry. Never log CSV body, full source URLs/query strings, titles, SKUs, session secrets or cookie values. Output is private, not placed under public wwwroot. Cleanup includes failed, cancelled, deleted and startup-orphan artifacts.

Log request/job IDs, error codes, durations and aggregate byte/count metrics. Proposed metadata/log retention: 7 days without catalogue content, followed by deletion; document actual backup/log-provider exceptions before release. Persist Data Protection keys and SQLite/files on a single-instance persistent volume. Data loss/restart must not leak another session's jobs.

Check disk capacity before starting jobs and enforce a global storage budget. Public deployment must have verified outbound-request isolation, HTTPS, rate limiting, session ownership and cleanup; a local prototype is not a public beta.

### F10 — UX
English copy, desktop-first, usable on a small screen; accessible form labels, keyboard operation, error summaries and statuses independent of color. Four steps: Upload → Preview → Export → Download. Explain no Shopify login, temporary server processing, limits, unsupported sources and partial success. No AI branding, fabricated reviews or claims about sales/backup completeness.

## 4. Acceptance scenarios

| ID | Given / action | Expected |
|---|---|---|
| A01 | Real user fixture imported | 26 records, 17 products, 18 unique image URLs, no variant-image associations |
| A02 | selling-plans-ski-wax selected | 3 correctly ordered planned images |
| A03 | the-complete-snowboard selected | 1 image, not 5 duplicated images |
| A04 | the-minimal-snowboard | Preview warning; manifest no_image when part of a mixed export |
| A05 | Synthetic shared gallery + explicit variant image, including repeated rows and the same URL in both columns | Exact F06 association rows, no invented gallery-to-SKU mappings |
| A06 | One successful JPEG and one 404 | completed_with_errors; valid image and error report in ZIP |
| A07 | All sources fail | failed; no success archive |
| A08 | Same URL in two products | One download, two correctly named ZIP image entries |
| A09 | Colliding/unsafe/long handles, blocked URL, reordered input/subset selection, formula-like title | Stable unique folders of at most 80 characters, blocked references retain indices, safe spreadsheet output |
| A10 | Chunked oversized stream, concurrent retries, source shared across many products | Enforce attempt, aggregate download and duplicated archive byte limits; remove incomplete output |
| A11 | Disallowed host, redirect, private IPv6 or rebinding attempt | No connection to prohibited destination; explicit failure |
| A12 | Session B requests A's import/job/archive | 404, no metadata or content disclosed |
| A13 | Cancel/restart/expiry, active download deletion, import expiry racing export creation | Consistent terminal state and eventual deletion; no new download after deletion, completed job survives import expiry |

Acceptance tests run offline with controlled transport by default. A real CDN smoke test is opt-in and is not the definition of unit-test correctness. No promises of 18 live successes forever.

## 5. Future commercial boundary

After two independent users complete real exports, test a clearly limited paid export, tentatively $9. Do not build payments, fake checkout, lifetime unlimited transfer, subscriptions or artificial pricing promises now. Open-source publication, hosting provider, legal terms and commercial licensing remain separate decisions.

## 6. Sources and provenance

Shopify CSV: https://help.shopify.com/en/manual/products/import-export/using-csv
Shopify exports: https://help.shopify.com/en/manual/products/import-export/export-products
Dev stores: https://shopify.dev/docs/apps/build/stores/development-stores

Source documentation was consulted in the planning conversation; actual fixture counts were observed on 2026-10-31. Limits, architecture and acceptance rules are project decisions. This spec supersedes the older brainstorming plan for implementation details, including its ambiguous byte units and lifecycle notation.

v1.1 clarifies record numbering, paths/indices, association/report literals, byte accounting, connection policy, session bootstrap, idempotency and cleanup races following plan review. Release scope and milestone order are unchanged.
