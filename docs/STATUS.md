# CatalogZip / Framepack status

## Current milestone/task

**M5 implemented and verified locally; ready for independent review, not independently accepted.** Framepack is the UI brand. No M6, hosting, release, commit, stage or push. M0–M4 remain the base; M4 R001–R006 evidence remains in `docs/reviews/M4-fixes.md`, with independent re-review outstanding.

## Completed behavior

- React/TypeScript/Vite landing, Help and upload/review/job/result flow. Local Inter, consistent SVGs, light archive example, responsive rows, mixed selection and accessible delete dialog/focus return.
- Real API bootstrap/CSRF/session integration; input/drop/size/format errors; diagnostics, search, pagination, saved selected IDs and catalogue-wide select all. Optional no-image selection in mixed exports.
- Sequential polling and all phases/outcomes; cancellation waits for server confirmation. Route/refresh recovery, explicit same-key retry after uncertain acceptance, no automatic mutation retries. Native download, availability/deletion/error states and new export.
- Verified HTTPS Vite proxy and optional API hosting of production build; known UI deep routes refresh, API misses remain problem JSON. Download attachment: `Framepack.zip`. Core/CLI/parser/planner/downloader/archive semantics unchanged.
- Controlled-API tests, separate real Kestrel/SQLite/files/ZIP browser harness, axe, viewport captures and Vite security check; no CDN/Internet needed.
- PRODUCT/DESIGN/sidecar, ADR 0003, README/run commands and `docs/M5_REPORT.md`. Existing user changes in `.gitignore`, `.codex/` and `docs/design/` preserved.

## Verification commands/results

Windows, SDK 10.0.201/runtime 10.0.5; Node 20.19.5/npm 10.8.2. Executed:

| Check | Result |
|---|---|
| `npm ci` in web | PASS after stopping Windows processes holding native modules |
| `npm run typecheck`, `npm run lint`, `npm run build` | PASS; upstream `use client` notices, no build failure |
| `npm test` | PASS: 16 UI tests, including axe with zero reported violations on tested pages/dialog |
| `npm run test:e2e` | PASS: 5 real-backend tests, including actual ZIP download/read and final filename |
| `npm run test:visual` | PASS: 4 viewport tests, 32 captures, no full-page overflow |
| `npm run test:proxy` | PASS: exact Origin/secure cookie through verified HTTPS; foreign Origin rejected |
| `npm audit` | PASS: 0 vulnerabilities; pinned minimatch 11.0.1 tooling override |
| `dotnet restore CatalogZip.slnx --locked-mode` | PASS |
| `dotnet build CatalogZip.slnx --no-restore` | PASS: 0 warnings/errors |
| `dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m5-test-results` | PASS: 304 (226 Core/CLI + 78 API), 0 failed/skipped |
| `dotnet format CatalogZip.slnx --verify-no-changes --no-restore` | PASS |
| Browser-host locked restore and format verification | PASS |
| `git -c safe.directory=C:/Users/socik/Documents/catalogzip diff --check` | PASS |
| Impeccable detector | `[]`; `.artifacts/m5/impeccable-detect.json` |

Chromium/Playwright tests and MCP: landing/upload/review/progress/partial result/dialog/failure/Help at **390×844, 768×1024, 1366×768, 1440×900**, captured and inspected. Screenshots: `.artifacts/m5/screenshots/`. MCP exercised real upload→partial result→native download, loaded Inter, no overflow and zero console warnings/errors. Backend TRX: `.artifacts/m5-test-results/`. Impeccable finish review: **ship for design finish only**, no material fixes. Separate documenter recorded source-derived tokens.

Acceptance map: F04/F10 preview/selection/a11y; A04 no-image manifest; A06/A07 partial/total failure; A12 session boundary retained; A13 refresh/cancel/delete/unavailable. Existing A01–A13/Core/CLI coverage passes. Details and resolved transient failures: M5_REPORT.

## Known gaps/blockers

No current implementation blocker. Local prototype only. Independent M5 review and M4 re-review remain outstanding. No live CDN smoke, Linux/macOS, Firefox/WebKit, physical touch device, manual screen-reader or beta/load verification.

M4 preview exposes no exact plan, per-product image counts or selected-source totals: UI uses catalogue totals, selected-ID counts and a labelled example. Native preflight cannot eliminate later expiry/deletion; UI reports initiation only. A new tab without hints needs the original resource URL (no API job list). Storage denial loses selection/pending-request hints but permits route recovery. M4 cleanup/SQLite forensic-erasure/private-root caveats remain unchanged.

## Next concrete action

Independently review M5 against the brief, SPEC F04/F10, API, `docs/M5_REPORT.md` and captures. Re-review M4 R001–R006. Fix concrete findings before a separately authorized M6 task. No automatic deployment or commit.
