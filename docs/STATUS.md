# CatalogZip / Framepack status

## Current milestone/task

Stabilization of the independent review of the last four M5 commits (`ad83be6..c777f55`). No M6, commit or deployment. Current HEAD remains `c777f55`; the task started with a clean working tree and index. See `docs/reviews/last-4-commits-fixes.md` for findings R001–R009 and H01.

## Completed behavior

- Import and result preview requests are bounded and cancellation-aware. Archive image reads reserve a reader slot for contents; import queue wait and fetch time have separate budgets. Transient failures are evicted from import single-flight; storage admission stays 429 `STORAGE_LIMIT`. Removed imports cannot recreate preview cache after a metadata/read race. Browser images request near the viewport, use four shared slots, bounded transient retries and manual result-thumbnail retry after exhaustion. Offscreen blob URLs are revoked.
- The result page keeps the primary Download ZIP action in keyboard order when the sticky action appears. Quick Look closes symmetrically in StrictMode, keeps Tab inside and restores focus. New upload CTAs open `/export` while a previous task remains reachable by link. Partial success states the missing-image outcome above the fold. The route stepper uses exact route shapes and is reset after delete or unavailable results.
- R008's sample-fetch error handling was already present and is now covered by a browser regression. The unused `ArchiveTree` component and its `.actual-tree` CSS were removed; its vacuous assertion was replaced with actual contents checks. The result gallery remains grouped by product folders without pagination or folder filters.

## Verification commands/results

Pinned .NET SDK 10.0.201 from `.artifacts/m5-redesign/dotnet/`, Node 20.19.5 and Chromium on Windows. Offline synthetic/controlled transports only.

| Check | Result |
|---|---|
| `dotnet restore CatalogZip.slnx --locked-mode` | PASS |
| `dotnet build CatalogZip.slnx --no-restore` | PASS, zero warnings/errors |
| `dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/review-last4-fixes-test-results` | PASS outside sandbox: 322 tests (226 Core/CLI + 96 API). Initial sandbox run failed two Windows certificate tests; the unsandboxed rerun passed. |
| `dotnet format CatalogZip.slnx --verify-no-changes --no-restore` | PASS after formatting the changed import preview file |
| `npm run typecheck`, `npm run lint`, `npm run build` | PASS; nonfatal upstream Vite `use client` notices |
| `npm test` | PASS: 47/47 UI tests, including the formerly failing sticky test, 24-image gallery at 390×844 and 1440×900, manual 429 retry and CTA after expiry/delete |
| `npm run test:e2e` | PASS: 5/5 real HTTPS backend E2E after making the download selector explicit for two accessible buttons |
| `npm run test:proxy` | PASS: 1/1 HTTPS Vite proxy |
| `git diff --check` | PASS after final documentation and UI follow-up |

Playwright exercised 24-image result galleries at 390×844 and 1440×900, import preview overload, 429 recovery, queued-request navigation, sticky keyboard access, Quick Look in StrictMode, terminal and active-task upload, partial success, delete/expiry and client-side 404 routing. Browser captures for both sizes: `.artifacts/review-last4-fixes/`. API TRX: `.artifacts/review-last4-fixes-test-results/`.

## Known gaps/blockers

H01's predicted browser-memory pressure at a full 1,000-image/500 MiB export remains unmeasured on constrained mobile hardware. Offscreen object URLs are released, but a device-level memory budget is not established. Physical mobile devices, screen readers, Firefox/WebKit, sustained concurrent load and public beta readiness remain outside this local verification. Browser-managed download completion is not asserted by the stepper. No live Shopify CDN test was run.

## Next concrete action

Request independent re-review of the stabilization report and captures. M6 requires a separate task.
