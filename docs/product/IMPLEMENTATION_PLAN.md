# CatalogZip — Implementation plan for Codex

Version 1.1 · 2026-10-31. Read SPEC.md first. This file defines HOW and in what order to implement. Initial assignment: M0 and M1 only. Subsequent milestones are explicit next tasks, not permission to deploy or publish.

## 1. Working agreement

- Inspect the actual repository and AGENTS.md before edits. Preserve unrelated changes. Do not create a worktree or initialize a repository unnecessarily.
- Complete the requested milestone end-to-end: code, meaningful tests and reproducible run instructions. Do not stop at scaffolding.
- Keep progress in docs/STATUS.md: completed milestones, actual checks/results, known gaps, next task. Never mark a test passed if tools/runtime/network were unavailable.
- SPEC.md is authoritative. Resolve ordinary implementation details autonomously; document material changes instead of silently inventing product behavior.
- Do not introduce billing, AI, Shopify OAuth, additional ecosystems, microservices or agent orchestration. No automated outreach, public deployment or publication in this task.
- Keep local-only harness clearly labelled. Security omissions cannot be hidden behind a working demo.
- Do not commit the supplied merchant CSV or downloaded images to a public repository. Synthetic tests must not depend on its absolute path.

## 2. Proposed stack and repository

Backend: .NET 10, ASP.NET Core Minimal APIs, CsvHelper, System.IO.Compression, SQLite/EF Core for beta metadata. Frontend: React + TypeScript + Vite. Tests: xUnit, API integration tests and Playwright for a small E2E flow. Verify SDK and compatible package availability, pin versions and lock frontend dependencies during M0; do not invent package versions or use preview releases to bypass incompatibility.

Use one Core library, one API host, one developer CLI and focused tests:

```text
docs/SPEC.md
docs/IMPLEMENTATION_PLAN.md
docs/STATUS.md
src/CatalogZip.Core/
src/CatalogZip.Api/
tools/CatalogZip.Cli/
web/
tests/CatalogZip.Core.Tests/
tests/CatalogZip.Api.Tests/
tests/e2e/
tests/fixtures/synthetic/
tests/fixtures/private/       # gitignored
```

Simple classes by responsibility, not mandatory clean-architecture layers. Avoid MediatR, generic repositories and service abstractions without a testability need. Add boundaries for outbound network, clock and artifact storage where necessary. Docker is for packaging after the local flow works.

## 3. Milestones

### M0 — Baseline and reproducible input
Depends on: nothing. Covers: SPEC §2.

Tasks:
1. Inspect repository/runtime. Ensure .gitignore excludes only tests/fixtures/private/ within tests, not test projects or synthetic fixtures; use UTF-8 for documentation and .gitattributes to preserve exact CSV bytes across Windows checkouts. If empty, create minimal solution, Core, CLI and Core.Tests only; no web scaffolding yet.
2. Copy supplied products_export.csv to tests/fixtures/private/products_export.csv if present. Record SHA-256 and a sanitized fixture summary locally. If absent, use synthetic input and report real-fixture checks pending; do not block all work.
3. Create synthetic examples for aliases, multiline fields, gallery, variant image, duplicate URL, no-image and malformed header cases.
4. Add README and STATUS explaining commands, milestone boundary and fixture policy.

DoD: solution restores/builds, synthetic test project executes, private data ignored, tests/synthetic fixtures trackable, CSV bytes preserved by Git attributes, runtime recorded. No downloader or UI required yet.

### M1 — Parser, catalogue and deterministic export plan
Depends on: M0. Covers: F01–F04, A01–A05 and path-planning part of A08–A09.

Tasks:
1. Implement header normalization and CSV parsing with F01 record-number diagnostics: first data record is 1, ignored empty records consume indices, multiline fields do not.
2. Implement catalogue models keeping product identity, SKU lists, source-row associations and gallery/variant roles separate. Apply F06 association deduplication/literals now so M3 does not reinterpret the model.
3. Build deterministic export plan: selection, URL deduplication, order, safe product folders, image indices and stable diagnostic codes. Apply F05 URL syntax/host policy without DNS or HTTP; blocked references keep their indices. Resolve folders against the full catalogue, suffix all colliding handles and include suffixes within the 80-character cap. Extension can remain unknown until download; no fake file type based on URL suffix.
4. Add local CLI `inspect --input <csv>` and `plan --input <csv> --output <json>`. Keep interface parsing explicit and validate arguments.
5. Test exact synthetic outputs, including empty-record numbering, repeated gallery/variant references, blocked-URL index gaps and collision stability across reordering/selection; run private-fixture acceptance when available. Check selected-subset counts separately from catalogue totals.

DoD: real fixture reports 17 products/26 records/18 URLs/0 variant-image references. wax produces 3 planned images, complete snowboard 1, minimal snowboard no-image warning. Plan output reveals no unsafe paths or guessed SKU association. Tests and commands documented. No network calls are performed during inspect/plan.

Milestone delivery should include model/plan JSON example, changed files, executed test commands and remaining limitations. STOP this initial assignment here; next assignment is M2.

### M2 — Safe streaming downloader
Depends on: M1. Covers: F05, F07, A10–A11.

Tasks:
1. Reuse M1 URL policy and implement connection-time destination restriction with [SocketsHttpHandler.ConnectCallback](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler.connectcallback?view=net-10.0): resolve/classify addresses there, reject prohibited DNS results, then connect a socket directly to a vetted IPAddress. Keep the original hostname URI and normal TLS SNI/certificate validation. Set AllowAutoRedirect, UseProxy and UseCookies to false. Use a reviewed IP classification approach covering F05 mapped/transition/special-use cases; naive string prefixes are not sufficient.
2. Implement streamed temporary files, file signatures/content-type matching, timeouts, cancellation and byte budgets. Synchronize shared response-byte accounting across both concurrent downloads; crossing the aggregate limit cancels the whole job. Count bytes read even from failed/retried responses.
3. Bounded retry with cleanup; aggregate byte accounting includes failed attempts. Job deadline bounds retries/backoff.
4. Introduce controlled HTTP fixtures and connection-policy tests. Fake response tests alone do not validate DNS rebinding protection; test the connector/address selection seam too.

DoD: valid JPEG/PNG/WebP succeeds unchanged; HTML masquerading as JPEG fails; 404 not retried; capped transient retries; missing Content-Length cannot bypass limits; redirect/host/IP bypasses fail. Concurrency and disk usage bounded. Network smoke test optional and separately reported.

### M3 — Archive, reports and local vertical slice
Depends on: M2. Covers: F06, partial-failure semantics, A06–A09.

Tasks:
1. Implement archive writer using planned product paths and detected extensions. Download once per source; materialize once per applicable product. Before writing entries, sum successful file sizes multiplied by product-output counts and enforce F07's archive byte budget; association rows do not multiply files. Packaging can remain sequential; no second concurrent byte-counter system is needed.
2. Write stable manifest, errors and README using F06's exact association/status/severity rules and codes; preserve explicit associations and safe CSV cells. Failed rows have no archive_path, bytes or hash.
3. CLI `export --input <csv> --output <zip>` runs complete local flow and prints truthful summary. No overwrite without an explicit flag. Delete temporary data on success/failure/cancellation.
4. Add offline E2E that opens ZIP and checks entry names, bytes/hashes, exact manifest associations and error records. Cover a source shared across enough products to exceed the archive budget while staying below download limits.
5. If real fixture/network available, opt-in live export. Do not include remote example images in distributable source bundles.

DoD: local input→ZIP works; same URL across products downloaded once; partial success visible; zero success does not produce a success archive. Optional live run expects 18 successful JPEG outputs for the supplied fixture only if URLs still work. Provide measured results, not assumed ones.

Decision checkpoint: user can inspect a real ZIP. Product correctness takes priority over UI polish.

### M4 — API, sessions and persisted job lifecycle
Depends on: M3. Covers: F07–F09, A12–A13.

Contract, to document in OpenAPI:
| Endpoint | Input/result |
|---|---|
| GET /api/session | Create session cookie if absent; 204, Cache-Control: no-store; frontend calls before upload |
| POST /api/imports | Multipart CSV; 201 with importId, counts, products and diagnostics; raw CSV discarded after parse |
| GET /api/imports/{id} | Same-session normalized preview; 404 for absent/foreign/expired |
| DELETE /api/imports/{id} | Delete unused import; 409 if retained by active job |
| POST /api/exports | JSON {importId, productIds}; required Idempotency-Key header; 202 with {jobId, statusUrl} and Location on acceptance/replay, including terminal jobs; reject empty/unknown selection for new jobs |
| GET /api/exports/{id} | State, counters, terminal summary, expiresAt and downloadAvailable |
| GET /api/exports/{id}/download | Owned, completed, unexpired archive only |
| DELETE /api/exports/{id} | Cancel active work or delete output; idempotent |

No arbitrary image URLs accepted by export API. One active session job. Apply SPEC F08 idempotency/replay rules. Creating a new job, reserving its key and retaining its import must be atomic; concurrent matching requests return one job. Use problem-details with stable codes: INVALID_CSV, LIMIT_EXCEEDED, NO_EXPORTABLE_IMAGES, IDEMPOTENCY_CONFLICT, QUEUE_FULL, JOB_EXPIRED and others as needed. 400 invalid input, 413 upload too large, 403 CSRF/origin rejection, 409 state conflict, 429 rate/queue limits. Ownership concealment always wins over detailed error disclosure.

Tasks:
1. Minimal API, SQLite schema/migrations, filesystem artifact store outside static web root.
2. Persist session ownership, import expiry, job state and a self-contained server-calculated plan snapshot; no full unneeded CSV metadata. Atomically check/retain imports during job creation. No cascading import deletion or dependency on a live import in job status/download queries; discard snapshot content with expired/deleted results.
3. One BackgroundService worker, bounded persistent queue, startup recovery, cancellation and idempotent cleanup.
4. Implement session bootstrap and F08's exact Origin plus X-CatalogZip-Request: 1 checks for every mutation, including multipart uploads; secure session cookie, rate limits and storage budgets. Explicit development-only cookie configuration for HTTP localhost, never production fallback.
5. Acquire download leases atomically with availability checks. Hide expired/deleted outputs immediately; defer physical removal until streams close and all leases release. Enforce a maximum response duration and release leases on completion, disconnect and timeout; test Windows file-in-use behavior.
6. Add ownership, first-upload/forged-multipart CSRF, concurrent idempotent replay (including terminal jobs and expired imports), import-creation/cleanup races, cancellation, queue-overflow, restart and active-download cleanup tests with controllable clock.

DoD: complete API flow tested with two separate sessions; foreign requests fail; restart and expiry tested; no raw CSV in logs or public files. Server process does not treat queue completion as export success.

### M5 — Functional React interface
Depends on: M4. Covers: F04, F10.

Tasks:
1. Per the explicit M5 brief, add Framepack landing and Help alongside upload/instructions, preview/selection, progress and result. English first. Complete GET /api/session before upload; send the mutation header, and reuse the export UUID header for request retries. Use the returned statusUrl for recovery/polling.
2. Explicit warnings for no-image products and blocked URLs; safe default selects products with image references. Approved M5 redesign extends import DTO with safe upload basename and Core-derived per-product image count, plus bounded owned representative-image endpoints. Review preserves selection through search/pages and provides an accessible sticky action bar. Counts are planned entries, not download promises.
3. Approved preview extension: an ephemeral bounded import cache uses M2 downloader safeguards and storage reservations. Completed previews inspect actual ZIP entries under download leases, with opaque image IDs and bounded streaming; no additional retained copies or frontend planner. Test ownership, expiry/delete, traversal/URL rejection, limits/deduplication, failure isolation, cleanup/restart and ZIP/index consistency. Update SPEC/API/ADR and verify all five requested viewport sizes. Earlier no-thumbnail/no-content-preview restriction is superseded only by this approved scope.
4. Poll job endpoint and stop on terminal states; show partial and total failure correctly; provide cancel, download and delete actions.
5. Accessible focus/error/status behaviors; loading/empty/network failure states. No fabricated ETA or direct source-image requests in the browser.
6. Playwright E2E using deterministic local transport fixtures, plus manual inspection at desktop and narrow viewport.

DoD: clean start → upload → selection → valid ZIP; partial failure and expiry visible without devtools. No frontend-only ownership, limit or payment enforcement.

### M6 — Release hardening and private beta package
Depends on: M5. Public-deployment prerequisite, not authorization to deploy.

Tasks:
1. Single-instance container serving frontend and API on same origin; persistent SQLite/data/key volume; no automatic horizontal scaling.
2. HTTPS/reverse-proxy configuration, correct forwarded headers, egress restrictions, disk budget, cleanup and health checks. Do not put secrets in images/Git.
3. CI builds/tests Core, CLI, API and frontend plus one offline E2E; explicit opt-in workflow for external smoke tests.
4. Measure runtime, RAM, temp disk, downloaded bytes and ZIP bytes for representative inputs. Respect provider storage/egress constraints; no fabricated hosting price.
5. README deployment/runbook: restart, removal, expiry, backup/log retention, private fixture handling and known limitations. Verify privacy copy matches code.

DoD: reviewable container and runbook, checks pass, security cases tested. Before anyone uploads real private CSVs, owner chooses hosting and beta access. Never expose an incomplete downloader to the public internet.

### M7 — User validation, not more engineering
Depends on: M6 for hosted tests; local assisted demo possible after M3.

Prepare sample ZIP, 45-second demo and a short feedback form. Owner contacts potential users; agent drafts or researches if asked, never sends outreach by default. Seek two independent real exports. Record task, previous workaround, result, missing features, cost and price reaction. Do not equate downloads, compliments or mock checkout clicks with revenue.

No payment implementation until owner requests it after reviewing evidence. Payment-provider decision, refund semantics, price and legal texts require a separate spec extension. Proposed $9/export is a hypothesis only.

## 4. Acceptance matrix and test strategy

| Test layer | Main responsibility |
|---|---|
| Core unit tests | CSV identity, grouping, ordering, variants, aliases, path collisions, selected subsets |
| Network policy tests | Destination validation, redirects, resolution/connection coupling, streaming bounds and retries |
| Archive integration | Real ZIP entries, image bytes, association reports, partial failures |
| API integration | Ownership, CSRF, rate/queue limits, idempotency, lifecycle, cleanup and restart |
| Browser E2E | Actual user flow and truthful failure/result UI |
| Opt-in live smoke | Confirm one genuine Shopify export still works against CDN |

Map tests to SPEC A01–A13 in a short table in docs/STATUS.md. Use small, checked-in synthetic image bytes with known hashes, not external test-image websites. If a tool is unavailable, state which verification remains pending and provide the exact reproduction command.

## 5. Estimated effort and checkpoints

M0–M1: 5–8 h; M2–M3: 8–14 h; M4: 8–12 h; M5: 5–8 h; M6: 4–8 h. Total indicative engineering effort 30–50 h, excluding user-response wait and commercial release. Re-estimate after M3. These estimates are uncertain, not deadlines; do not skip acceptance/security checks to fit them.

## 6. Initial prompt for a coding agent

Read docs/SPEC.md and docs/IMPLEMENTATION_PLAN.md. Inspect the repository and applicable AGENTS.md. Implement M0 and M1 only, completing parser, catalogue model, deterministic export plan, developer inspect/plan commands and meaningful tests. Use the supplied products_export.csv as a private local fixture if available; do not commit it publicly. Validate the expected 26 records, 17 products and 18 distinct gallery URLs. Add synthetic tests for variant image associations because the real fixture has none. Do not implement HTTP downloads, API, frontend, billing or deployment yet. Update docs/STATUS.md with actual commands/results and deliver a brief report of behavior, checks and remaining gaps. If SDK or dependencies are unavailable, explain the limitation honestly and retain reproducible instructions. Do not ask about ordinary reversible implementation choices already settled in these documents.

## 7. How to continue

After M1 review, assign M2; after M2 assign M3. At every milestone request working behavior and test evidence, not a generated plan alone. Continue through API and frontend only after inspecting the local archive result. The owner may explicitly authorize a larger span later; initial scope remains M0–M1.
