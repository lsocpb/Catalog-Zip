# Framepack M5 redesign and owned previews

Status: implemented and verified locally; ready for review. This is not independent acceptance, M6 or deployment.

## Scope and design

The approved redesign deliberately supersedes the old no-image-fetch preview restriction. SPEC F04, the M5 plan, API/OpenAPI and ADR 0007 record that change. CSV parsing itself remains offline. Core/CLI algorithms and session/CSRF/Origin/security rules are unchanged.

Typography uses self-hosted Inter: root 16px, body 17px, controls 16px/48px height, task headings 32–40px, hero up to 64px. Landing/review retain approximately 1200/1160px widths. Upload remains focused; finished results expand to 1120px to show content. The bright-blue headline and photo-filled archive were replaced with graphite/gray type and an explicitly labelled CSV→folder→ZIP sequence. The three dots remain decorative; the archive contains only file/folder rows. Images appear in selection and a separate result gallery.

Upload supports click/drop/native input and a public synthetic sample through the regular API. Review shows the true filename, Core image count, lazy owned thumbnail, name/handle, no-image reasons, search, ten-row pages and persistent selection/mixed catalogue-wide select-all. Important warnings remain immediate; detailed diagnostics stay expandable. A top sticky action row occupies its normal layout slot and has keyboard scroll clearance. Result has one heading, actual image-file count, native ZIP action, relative and browser-locale exact expiry, real tree/gallery and readable partial-error details.

## Preview architecture, bounds and retention

Import previews select a representative allowed Core source by product ID and use the existing M2 downloader. No arbitrary URL endpoint, browser source URL, decoder/resizer or new dependency. Defaults: 1 MiB/source, 10 seconds, one attempt, two downloads, 16 responses, 100 sources/import, 120 starts/session/hour, 600 global/hour and 32 MiB shared positive/negative memory cache. Cache capacity reserves in-flight bytes. Existing disk admission includes preview-limit + 64 KiB reservations. Temporary private workspace bytes remain counted until removed; deletion failures are retried. Cleanup invalidates/cancels expired or deleted imports; restart removes ephemeral cache/workspaces. Preview failure never changes eligibility or starts an export.

Finished previews read the actual ZIP central directory and correlate existing entries with Core's retained plan. Opaque entry IDs stream only archived images under ownership/expiry/delete/download leases. No source refetch, extracted copy, physical path or whole-ZIP browser buffer. Two ZIP readers, 16 image request slots, 10-second queue wait, 20-second image stream, 64 KiB buffers; eight shared archive leases. Existing 20 MiB per-image and 1,000 entries + 3 reports bounds still apply. Images are original validated bytes displayed at thumbnail size; no conversion or full decode guarantee is added. Galleries mount 12 images/page. All responses are no-store/nosniff. Already-open reads may finish within their lease timeout after delete/expiry; future access is denied.

Upload filename is a bounded safe basename. SQLite schema 1→2 adds this column transactionally; old imports receive a neutral fallback name. No extra persistent image copies or storage multiplier. See API.md for configurable limits and exact JSON.

## Verification evidence

- Frontend `npm ci` (zero audit vulnerabilities), typecheck, lint and production build passed; upstream `use client` bundler notices remain nonfatal.
- 25 UI tests passed, including axe, mixed selection, search/page persistence, sample upload, lazy/failed images, sticky keyboard access, uncertain idempotent acceptance, cancel, expiry and delete.
- 5 real HTTPS backend E2E passed, including landing→upload→review→export→native download→ZIP byte/manifest read, actual metadata-vs-ZIP equality and loaded owned images.
- Full .NET locked restore, build, 317 tests (226 Core/CLI + 91 API) and format verification passed with the pinned SDK 10.0.201 installed locally in ignored `.artifacts/m5-redesign/dotnet/`. 13 new API cases cover ownership, policy, limits, deduplication, error isolation, expiry/delete, concurrent cleanup/leases, rate limits, restart/schema migration and ZIP metadata consistency.
- 13 visual checks passed, including five real-backend state/viewport matrices. The HTTPS Vite proxy test also passed, preserving cookie/Origin/CSRF rules. Production-build deep-route refresh and API error separation passed in E2E. `git diff --check` passed and the index remains unchanged.
- Impeccable context and applicable new-work/typeset/layout/animate/adapt/polish/critique/audit guidance were used directly in code. Detector returned `[]`. A separate finish reviewer inspected 55 state/viewport captures, requested five targeted fixes, then reopened 30 affected captures and scored all five resolved (SHIP at correction-pass scope). No new mockups or generated raster assets. This internal verdict does not constitute independent acceptance.
- Playwright MCP inspected actual review, expanded details, galleries, loaded font/icons and focus across390×844,768×1024,1366×768,1440×900,1920×1080. Browser zoom/visual scale1, deviceScaleFactor≈1, no CSS zoom/transform scale. Final screenshot test matrix covers landing, upload/error, review/details, processing/cancelled, complete/partial results, dialog and Help. No document horizontal overflow. MCP console/network evidence is saved beside screenshots.

Before evidence: `.artifacts/m5-redesign/before-*.png` (1440×900 baseline). After evidence: `.artifacts/m5-redesign/after/` (55 screenshots and five computed-style JSON files). Earlier exploratory captures are labelled `first-*`. Backend TRX: `.artifacts/m5-redesign-test-results/`. These ignored artifacts contain synthetic data only. The test executable replaces outbound HTTP with local licensed photos; public sample provenance and that distinction are in `web/public/SAMPLE.md` and `demo/SOURCES.md`.

An initial visual test correctly waited on an offscreen lazy image; its driver now scrolls the row into view. Repeated real-export test runs against one reused host eventually hit the real hourly IP quota; restarting the isolated harness with fresh temporary data resolved this without changing security or production limits. Restart the harness between repeated large E2E matrices. Initial bottom-sticky evidence revealed row obstruction; the corrected top action bar and support spacing/type/error copy are recaptured.

## Remaining limits and reviewer focus

No API gap remains for the requested real preview. Oversized/unavailable import previews deliberately show placeholders; cache/rate limits do not promise every preview. Result thumbnails stream original entries rather than resized copies. Native transfer completion and failures after a successful preflight remain browser-managed; the UI reports only that download was requested. The server remains authoritative about availability.

Manual screen-reader, physical-device, Firefox/WebKit, Linux/macOS, long-duration/load and public-beta validation are not claimed. Review the new cache/lease/storage paths and additive migration before acceptance. Existing M4 review follow-ups remain separate; no independent acceptance is recorded. No commit, push or deployment was performed.

Run instructions are in README. Prepare the pinned .NET SDK, trusted/exported localhost certificate and `npm ci`, run API7240 with Origin5173 plus `npm run dev` in `web`, then open https://localhost:5173. For production-build inspection use README's same-origin7240 command. Tests use the separate controlled HTTPS7241 harness.
