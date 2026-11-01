# CatalogZip / Framepack status

## Current milestone/task

Result-page refinement: compact download header, linked folder filters and paginated contained-image gallery with keyboard-accessible image dialog. The stable archive name uses the job's UTC creation date consistently in the UI, metadata and Content-Disposition. Typecheck, lint, build, 27 UI tests, 5 backend E2E and 13 API preview tests passed; Playwright MCP inspected 390x844, 768x1024, 1366x768, 1440x900 and 1920x1080. Screenshots: `.artifacts/result-page-refinement/` (before at 1440, after at all five sizes). Session, ownership, CSRF, Origin, lease and cleanup rules remain unchanged.

Upload help refinement: grouped sample and Shopify instructions, with retention details in the existing disclosure. Verified at 390x844 and 1440x900; frontend typecheck, lint, build and UI tests were run. Other M5 changes remain in the working tree.

**M5 redesign and approved owned previews implemented and verified locally; ready for review, not independently accepted.** See `docs/M5_REDESIGN.md`. No M6, commit, push or deployment. Working tree was clean at task start; index remains unchanged. Independent M4 R001-R006 re-review remains separate.

## Completed behavior

- Light folder/frame identity, self-hosted Inter, root 16/body 17px, task headings 32-40px, hero up to 64px and 48px controls. Landing demonstrates labelled CSV to folders to ZIP with reduced-motion-safe animation. Archive windows contain only files/folders and decorative dots; images live separately.
- Whole-zone click/drop/native upload and public synthetic sample through the regular API. Review shows actual filename, Core counts, protected lazy thumbnails, important warnings and no-image reasons. Search/page 10 preserve mixed selection. Top sticky actions reserve normal-flow space and keyboard clearance.
- Actual ZIP tree and separate paged gallery, native authenticated download, relative/browser-locale exact expiry, readable partial errors, cancel/delete/refresh/recovery.
- Minimal owned preview endpoints reuse M2 downloader before export and existing ZIP leases afterwards. Bounded cache/rates/bytes/time/concurrency/storage reservations; no arbitrary URLs/paths, direct source images, extraction or extra retained copies. Core/CLI and security behavior remain intact. Schema 1 to 2 adds safe upload basename.
- SPEC/plan/API/OpenAPI/README/PRODUCT/DESIGN and ADR 0007 document the approved scope change.

## Verification commands/results

Executed on Windows using pinned SDK 10.0.201 installed in ignored `.artifacts/m5-redesign/dotnet/`, Node 20.19.5/npm 10.8.2 and Chromium.

| Check | Result |
|---|---|
| `npm ci` | PASS; zero audit vulnerabilities |
| `npm run typecheck`, `npm run lint`, `npm run build` | PASS; upstream use-client notices nonfatal |
| `npm test` | 25 PASS, including axe and preview/selection/focus/recovery |
| `npm run test:e2e` | 5 PASS, actual HTTPS API/Core/SQLite/files/ZIP and metadata equality |
| `npm run test:visual` | 13 PASS, including five real-backend viewport matrices |
| `npm run test:proxy` | 1 PASS, real HTTPS Vite/cookie/Origin/CSRF |
| `dotnet restore CatalogZip.slnx --locked-mode` | PASS |
| `dotnet build CatalogZip.slnx --no-restore` | PASS; zero warnings/errors |
| `dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m5-redesign-test-results` | 317 PASS: 226 Core/CLI + 91 API, including 13 new preview cases |
| `dotnet format CatalogZip.slnx --verify-no-changes --no-restore` | PASS |
| Impeccable detector/hook | No deterministic findings; detector `[]` |
| `git diff --check` with local safe.directory option | PASS; index unchanged |

MCP and repeatable captures verified **390x844, 768x1024, 1366x768, 1440x900, 1920x1080**: landing, upload/error, review/details, processing/cancelled, full/partial result, dialog and Help. Zoom/visual scale 1, DPR about 1, loaded Inter/icons, no document overflow, visible sticky focus. Final MCP console: zero errors/warnings. Production refresh works; API misses remain problem JSON.

Evidence: `.artifacts/m5-redesign/before-*.png` (1440 baseline), `after/` (55 screenshots + five measurements), MCP console/network logs; backend TRX in `.artifacts/m5-redesign-test-results/`. Tests use synthetic data and controlled local image transport, without Shopify/Internet. Restart the isolated harness between repeated large matrices to avoid the unchanged hourly IP quota.

A separate Impeccable finish reviewer inspected all 55 captures, then reopened 30 affected captures and scored five fixes resolved: sticky obstruction, upload spacing, small supporting type, partial-error copy/count grammar and a capture focus artifact. Its SHIP verdict is limited to that internal correction pass; it is not independent acceptance.

## Known gaps/blockers

No implementation or verification blocker. Oversized/unavailable import previews use placeholders without affecting export. Result thumbnails stream original validated bytes without resizing/full-decoding promises. Native transfer completion and post-preflight failures remain browser-managed. New requests enforce server expiry/delete; previously received bytes cannot be revoked.

Physical devices, manual screen readers, Firefox/WebKit, Linux/macOS, sustained load and public-beta readiness remain unverified. Existing private-root/SQLite cleanup/forensic-erasure limits remain. No instant erasure claim or independent acceptance.

## Next concrete action

Review redesign evidence, ADR 0007/API bounds, cache/lease/storage paths and migration. Complete outstanding independent M4/M5 review before separately authorized M6 work. No automatic commit or deployment.
