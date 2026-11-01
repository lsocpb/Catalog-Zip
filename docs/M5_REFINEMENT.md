# Framepack — focused M5 UI refinement

2026-11-01. Local UI/UX refinement; no commit, deployment, API/security change or new backend endpoint. Initial tree was clean except the existing untracked `web/.local/`, left untouched. PRODUCT.md is absent in this checkout despite the older STATUS entry; searched directly and through Impeccable. Existing DESIGN, SPEC, API, STATUS, implementation and previous M5 captures supplied context. No replacement product specification was invented.

## Scale diagnosis and changes

At browser zoom 100%, root/body were already 16px; CSS zoom was1, transform none and visualViewport scale1. Initial hero was60px. The small appearance came from compact secondary roles, technical detail density, a1040px review column and twenty-row lists, not a global scale defect.

Final browser measurements at1440×900 and1920×1080: root/body16px, hero64px, row titles16px, handles/support14px, primary button labels15px and height48px; compact controls44px. Landing1200px, review1160px; upload720px and result760px remain focused. Neutral secondary text is #646464. Raw before/after computed styles are captured alongside the screenshots.

- Landing preserves its copy and light archive frame/shadow/decorative dots, but now shows three product photos connected to folders and a ZIP name. The tree is a secondary disclosure. All photos are local, explicitly illustrative and sourced under the [Pexels license](https://www.pexels.com/license/); photographer/source URLs and delivery changes are recorded in `web/public/demo/SOURCES.md`. Total JPEG payload is about91KB; no remote image request is needed at runtime.
- Upload keeps one primary action, clearer proportions and a folder icon consistent with result files. Main limits stay visible; detailed record/storage information moves to an accessible explanation and existing Help.
- Review paginates ten products, retains selection across filters/pages/reload and the real mixed checkbox. Repeated References present labels are removed; no-image badges remain. Source-record/variant/SKU information and select-all scope are available in disclosures. The export action is in normal flow above the list; a trial sticky bar was removed because it covered rows.
- Native details/summary now has one shared full-width header, aligned SVG chevron, count, separator, inset and focus treatment. FAQ, upload, catalogue/selection notes, example structure and result details share it. The compact example tree uses generic example names, not apparent current-import output paths.
- Results have one Your ZIP is ready heading, the real ZIP filename/image count, download and expiry before contents. Source counters are secondary. Partial success keeps download prominent and names the missing-source count. Actual output categories/reports are shown without fictional files or thumbnails. The permanent download-race disclaimer is removed; existing API preflight errors retain actionable recovery. Download initiation is never labelled transfer completion.

## API preview gap — inspected, not implemented

`ApiEndpoints.Preview` exposes catalogue totals, product IDs/title/handle/SKUs/hasImages, not per-product image counts. `JobRow.PlanJson` stores planned product folders, filename stems and references. `ExportResult` has actual aggregate archive counts and source errors, but no entry list. Final names/extensions come from successful downloads in ArchiveWriter, where entries are created from RelativePathStem plus the detected extension. The completed ZIP itself contains actual paths in its central directory. The stored plan alone cannot prove which files were included.

A minimal future extension could add a bounded, sanitized `contents` projection to the existing owned job status response: successful product folders and relative file paths/counts. Generate it from archive publication or read the ZIP central directory once server-side after success; do not infer success/extensions from the plan. Retain/purge it under the existing ownership, expiry/delete and cleanup lifecycle. No source URLs, physical paths, public storage access or image-serving endpoint are needed. This is a proposal only; no contract change was made in this round.

## Verification

- `npm run typecheck`, `npm run lint`, `npm run build`: PASS. Existing dependency use-client bundler notices remain nonfatal.
- `npm test`:22 PASS, including six new refinement regressions. Existing axe audit reports zero violations on landing/upload/Help/review/result/dialog. New coverage checks local photo loading, disclosure Enter/Space, ten-row pagination and scope, actual archive-vs-source count, expired download preflight and measured desktop scale.
- `npm run test:e2e`:5 PASS against real HTTPS API/Core/SQLite/files and ZIP, with the existing controlled image transport. Native download and actual ZIP reading remain covered.
- `npm run test:visual`:8 PASS (four refinement sizes plus four existing M5 sizes). Refinement covers390×844,1366×768,1440×900,1920×1080, with no full-page horizontal overflow.
- Impeccable detector: empty findings in `.artifacts/m5-refinement/impeccable-detect.json`. Independent read-only design and technical critique passes found no confirmed material issues; a mobile Back-button stretch was corrected. No independent M5 acceptance is claimed.
- `git diff --check`: PASS. API/Core/CLI/security files are unchanged.

Before/after: `.artifacts/m5-refinement/{before,after}/<view>-<width>.png`, with24 captures per phase: landing, upload, review, expanded review details, full success and expanded partial result. Computed measurements: `computed-<width>.json`. All four sizes were rendered in Chromium and inspected; Playwright MCP also reset zoom and checked actual styles/local image loading. Console evidence is in the same ignored directory.

The environment no longer has SDK10.0.201 required by global.json (installed10.0.403), so `dotnet run --project tests/e2e/Framepack.BrowserHost.csproj --no-restore --no-launch-profile` could not rebuild/start. The unchanged existing executable `tests/e2e/bin/Debug/net10.0/Framepack.BrowserHost.exe` ran successfully with installed runtime10.0.14, serving the freshly built frontend for browser/E2E checks. No SDK pin or TLS setting was changed. Full .NET build/tests were not rerun for this UI-only round;304 passing tests in the older M5 report are historical evidence.

## Workflow and limits

Used Impeccable context once for this task, craft floor before edits, and critique/typeset/layout/polish/adapt/audit guidance. Design and technical assessments were isolated read-only passes. Existing context/sidecar drift was reported by the launcher/hook; ignored .impeccable files were not silently repaired. DESIGN.md was updated only for visual changes made here.

No private merchant data, source thumbnails, generated mockups, legal placeholder pages, fabricated counts or runtime image-CDN dependence. Chromium/viewport emulation and axe are not physical-device or manual screen-reader validation. Native download failure after a successful preflight remains observable in browser downloads rather than fully interceptable in JS; this is a contract limitation, not a claim of detected completion.
