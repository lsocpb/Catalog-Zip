# M5 — Framepack report

Implemented and locally verified; ready for independent review, not independently accepted. No stage/commit/reset/stash/push, deployment or M6 work.

## Delivered scope

React/TypeScript/Vite in `web/`, with one pinned npm lockfile. Landing, Help, native/drop CSV upload, catalogue diagnostics/search/pagination/selection, all job phases, full/partial/failed/cancelled/unavailable/deleted outcomes and confirmation dialog. Local Inter Variable and lucide SVGs follow the latest Stitch references; the light archive is the signature component. Core and CLI remain unchanged.

API transport, flow views and common presentation live in separate modules. The backend remains the only parser/planner/downloader/ZIP implementation. Selected IDs survive filters/pages/refresh; Select all eligible applies across the whole catalogue to products with references. No-image products can be explicitly included in a mixed export for their manifest record.

Bootstrap precedes upload; cookies remain HttpOnly/Secure/SameSite. Mutations preserve Origin/custom-header checks. One sequential abortable polling loop stops on terminal state/network error; terminal expiry schedules a separate availability check. Cancellation waits for server outcome; disconnect does not cancel a job. A pending UUID and exact ID payload support explicit same-key replay after uncertain acceptance, with selection frozen. No automatic mutation retry or ZIP buffering in JS.

API changes are limited to optional static hosting of an explicit webroot, named SPA routes (API misses retain problem JSON), and attachment name `Framepack.zip`. No new preview contract, broad CORS, security bypass or domain refactor. ADR 0003 records integration/test boundaries.

## Executed checks

Verified: Windows, SDK 10.0.201/runtime 10.0.5, Node 20.19.5/npm 10.8.2, Chromium/Playwright 1.64.1.

| Check | Final result |
|---|---|
| npm ci | PASS |
| typecheck / lint / production build | PASS |
| npm test | 16 PASS, controlled API; axe reports zero violations on landing/upload/Help/review/result/dialog |
| npm run test:e2e | 5 PASS, real HTTPS API/Core/SQLite/files/ZIP, controlled outbound images |
| npm run test:visual | 4 PASS; 32 captures |
| npm run test:proxy | 1 PASS; actual Vite HTTPS Origin/cookie checks |
| npm audit | 0 vulnerabilities; minimatch 11.0.1 tooling override |
| Locked solution restore / build / test / format | PASS; 0 build warnings/errors; 304 tests, 0 failed/skipped (226 Core/CLI, 78 API) |
| Browser-host locked restore / format | PASS |
| git diff --check (per-command safe.directory) | PASS |

Executed backend commands:

```powershell
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m5-test-results
dotnet format CatalogZip.slnx --verify-no-changes --no-restore
```

README contains HTTPS installation/run and exact frontend commands. The browser test executable pins MVC testing 10.0.5 and replaces only the existing outbound HttpClient seam; it exposes no test-control endpoints. Tests need neither Shopify nor public Internet.

| Boundary / acceptance | Evidence |
|---|---|
| Landing → upload → review → export → ZIP | Real native download, PNG signature, actual archive entries/manifest and final attachment filename |
| F01/F04 input | Invalid CSV, same-file retry, wrong format, oversized file, drop, zero thumbnail requests |
| F04/A04 selection | Filter/page/refresh persistence, catalogue-wide mixed checkbox, no-image-only disabled, real mixed ZIP no_image record |
| A06/A07 outcomes | Real good image + 404 ZIP/errors; controlled total failure; cleanup-only warning preserves download without claiming missing sources |
| F08 admission | Lost response, double click and refresh retain exact key/payload; explicit replay only |
| A13 lifecycle | Real cancellation/refresh/deletion; waiting confirmation; missing/session-expired context cleared; delete error/retry and focus return |
| F08/F09 security | Real secure cookie inaccessible to JS; exact browser Origin through Vite; foreign Origin rejected; API misses remain problem JSON |
| F10 | axe, keyboard checkbox/dialog trap/Escape/return, long-name/handle mobile stress and viewport overflow checks |
| Existing A01–A13 / CLI | 304-test .NET regression suite PASS |

## Browser evidence and Impeccable

MCP was available and used alongside local Playwright. Landing, upload, review with expanded archive, progress, partial result, dialog, failure and Help were captured and inspected at **390×844, 768×1024, 1366×768, 1440×900**. Files: `.artifacts/m5/screenshots/<view>-<width>.png`. Dialogs use viewport capture; other views use settled full-page capture. Font loading and SVGs checked; no external font/icon service.

MCP also exercised real partial export and native download: loaded Inter, no overflow, zero console warnings/errors. Extra synthetic evidence: `.artifacts/m5/mcp-real-*.png`, `mcp-real-example.zip` and aggregate request listing. All artifacts stay ignored; no private CSV or signed URLs used. TRX: `.artifacts/m5-test-results/`; Playwright report/traces: `.artifacts/m5/` (HTML report represents the latest main-project run).

Workflow: context launcher once; direct code from pinned references, without new mockups or redundant interview per the user's complete brief. Init/new-work context and typeset/layout/adapt/harden/polish/critique/audit guidance applied. Craft floor read before UI edits. Detector: `[]`. Fresh finish reviewer inspected all 32 captures and returned **ship**, no material fixes, explicitly for design finish. Separate documenter extracted normative tokens/sidecar. Neither is independent acceptance of all M5 functionality.

## Intentional reference corrections and resolved failures

- Review archive stays light as explicitly requested. API exposes no exact plan, per-product image counts or selected-source totals, so the tree is labelled example; no invented paths/variant mapping/queue positions/ETA/packaging percentage.
- Real indeterminate/cross-filter selection, multiple SKUs and no-image manifest selection replace decorative reference behavior. Mobile rows/actions reflow. Unsupported historical claims and dead legal links omitted.
- First capture run found mobile step overflow; fixed, all sizes pass. Smooth scroll briefly put the offscreen fixed skip link into full-page captures; instant scroll/reduced motion removed that capture artifact. Dialog captures use the viewport.
- Axe found zero violations on tested surfaces. Keyboard testing exposed the dialog focus boundary; explicit wrapping and StrictMode-safe focus cleanup fixed it. A controlled cancel test race was fixed by waiting for the mutation response before changing server state.
- Sandbox blocked NuGet audit; approved normal execution passed without disabling audit. Windows native-module/API file locks blocked intermediate install/build attempts; only identified session processes were stopped. Final npm ci and backend checks pass. Node explicitly trusts the exported local certificate; HTTPS verification/security checks stay enabled.
- Vite reports upstream `use client` directive notices while bundling browser dependencies; build succeeds. The initial minimatch advisory was resolved with a pinned override and clean audit.

## Remaining reviewer points

Local prototype, no CDN smoke or public hosting. Firefox/WebKit, physical mobile devices, Linux/macOS, manual screen-reader, load/soak and beta operations remain unverified. Automated axe/viewport emulation do not prove complete accessibility conformance.

Native status preflight cannot eliminate later expiry/deletion; UI reports download initiation and directs users to browser downloads/status. Denied session storage loses selection/pending-request hints; canonical URLs still work with the valid cookie. A separate tab needs the original job URL because M4 offers no job list. Existing cleanup/SQLite forensic-erasure/private-root limits remain documented.

Next: independent M5 review plus outstanding M4 R001–R006 re-review. Do not start M6 or publish without a separate task.
