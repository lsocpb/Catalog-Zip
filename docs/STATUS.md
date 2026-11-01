# CatalogZip / Framepack status

## Current milestone/task

**Focused M5 UI/UX refinement implemented and verified locally; ready for review, not independently accepted.** Scope and evidence: `docs/M5_REFINEMENT.md`. No API/security/Core/CLI changes, M6, commit or deployment. The initial untracked `web/.local/` remains untouched. Independent M4 R001–R006 re-review remains outstanding.

## Completed behavior

- Existing M5 flow/session/CSRF/ownership/idempotency/native download/cancel/delete/recovery remains functional. No second parser/planner or image-serving endpoint.
- Measured scale at browser zoom100%: root/body16px, hero64px, rows16px, support14px, primary controls48px, compact44px. Landing1200px/review1160px; focused upload/result720/760px. No CSS zoom/scale.
- Landing shows local licensed illustrative product photos connected to folders and ZIP inside the light archive signature. Secondary compact tree; provenance in `web/public/demo/SOURCES.md`.
- Upload keeps one main action, refined proportions and shared folder icon; secondary limits/privacy fold into an explanation. Review uses ten rows/page, preserved selection/mixed checkbox, quieter rows, folded source/SKU notes and catalogue-wide select-all explanation. Main action stays in flow above the list.
- One accessible native disclosure component for FAQ/upload/catalogue/selection/example/result details. Result prioritizes actual archive image count, ZIP/download/deadline and guaranteed content/report categories. Source counters are secondary; no fictional entry list or permanent technical download disclaimer.
- DESIGN/README updated. Before/after evidence and API-preview proposal are in `docs/M5_REFINEMENT.md`. PRODUCT.md is absent in the current checkout despite the historical M5 status claim; it was searched for, not recreated as a competing specification.

## Verification commands/results

Executed for this refinement on Windows, with unchanged existing browser-host binary and runtime10.0.14:

| Check | Result |
|---|---|
| `npm run typecheck` / `npm run lint` / `npm run build` | PASS; known upstream use-client notices remain nonfatal |
| `npm test` |22 PASS; includes six new refinement regressions and axe with zero reported violations on tested pages/dialog |
| `npm run test:e2e` |5 PASS, actual HTTPS API/Core/SQLite/files/ZIP with controlled source transport |
| `npm run test:visual` |8 PASS: four refinement sizes plus four original M5 sizes |
| Refinement before/after capture |24 screenshots per phase, plus computed-style JSON; no horizontal overflow |
| Impeccable detector |`[]`, `.artifacts/m5-refinement/impeccable-detect.json` |
| Isolated design/technical critique |No confirmed material findings; mobile Back-button height corrected |
| `git -c safe.directory=C:/Users/socik/Documents/catalogzip diff --check` |PASS; index unchanged |

Chromium/Playwright inspected landing, upload, review, expanded details, full and partial result at390×844,1366×768,1440×900,1920×1080. MCP reset zoom and checked computed sizes, loaded local photos/font and console. Evidence: `.artifacts/m5-refinement/{before,after}/`. Keyboard disclosures, selection, missing download preflight, actual archive-vs-source counts and desktop scale have repeatable tests.

**Environment limitation:** global.json requires SDK10.0.201; only10.0.403 is installed in its major line. A fresh dotnet run/build could not use the pinned SDK. The existing `tests/e2e/bin/Debug/net10.0/Framepack.BrowserHost.exe` successfully served the newly built frontend without changing SDK/security settings. Full .NET checks were not rerun for this UI-only task. Historical M5 baseline:304 passing .NET tests (226Core/CLI+78API), locked restore/build/format, npm ci/audit/proxy checks; see `docs/M5_REPORT.md` and M4 fixes report. Do not treat those historical checks as new executions.

## Known gaps/blockers

No UI implementation blocker. A fresh backend build needs the pinned SDK installed. Manual screen-reader, physical-device, Firefox/WebKit, Linux/macOS and beta/load validation remain unverified.

M4 API exposes no per-product image count, exact plan or actual archive entry list. UI uses honest summary data and an explicitly labelled example. Internal PlanJson lacks final downloaded extensions/successes; a bounded owned content index generated at publication or from the server-side ZIP directory is proposed only in the refinement report. No source URLs or private storage are exposed.

Native download errors after a successful preflight remain browser-managed; the UI never claims transfer completion. Existing session-storage/new-tab recovery, private-root and SQLite/cleanup/forensic-erasure limitations remain unchanged. Launcher/hook reported existing context/sidecar drift; ignored .impeccable files were not silently repaired.

## Next concrete action

Review the focused changes and before/after evidence against `docs/M5_REFINEMENT.md`; decide separately whether exact output contents warrant the proposed API extension. Finish outstanding independent M5/M4 reviews before any separately authorized M6 work. No automatic commit or deployment.
