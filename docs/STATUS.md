# CatalogZip / Framepack status

## Current milestone/task

M5 shared visual system and application-screen alignment with the current landing. No M6, deployment or commit. Existing user changes, including `global.json` and reference screenshots, were preserved.

## Completed behavior

- Shared Inter, cool canvas, ink, cobalt, surface and layer tokens now cover the application and marketing header. The common floating sticky header has a compact mobile stepper; the review action bar sticks below it with focus clearance.
- Upload retains drop and file-picker behavior, with clearer retention copy. Review shows no-image counts, SKUs and image-link counts without implying verified downloads; selection rules and retry protections are unchanged.
- Processing distinguishes queued, downloading, packaging and cancellation. Only actual source progress is determinate; the folder indicator respects reduced motion. Polling stage changes do not reset route focus or scroll.
- Result groups retain protected lazy previews and Quick Look, with metadata beside images on desktop and stacked on mobile. Partial success, report contents, expiry and download state continue to follow API data. Dates use English formatting.

## Verification commands/results

- `npm run lint`, `npm run typecheck`, `npm run build`: PASS; Vite emits nonfatal upstream `use client` notices.
- `npm test`: PASS, 53 UI tests including axe, keyboard, sticky controls, 24-image lazy loading and retry, Quick Look, partial/failure/cancellation/expiry, long names, and polling focus regression.
- `npm run test:e2e`: PASS, 5 real local HTTPS API tests, including native ZIP download, partial result, cancellation and deletion, using controlled synthetic transports.
- `npm run test:visual -- redesign.visual.spec.ts`: PASS, 5 real local flow captures at 390×844, 768×1024, 1366×768, 1440×900 and 1920×1080. Earlier visual runs exposed a stale single-gallery selector; it was updated for grouped results. Captures in `.artifacts/unified-ui/real/`; mocked state and sticky captures in `.artifacts/unified-ui/`.
- `git diff --check`: PASS. Impeccable detector on changed app surfaces: no findings.

## Known gaps/blockers

No physical device, physical screen reader, Firefox/WebKit, live Shopify CDN or sustained-load verification in this task. The 1,000-image / 500 MiB constrained-mobile memory ceiling remains unmeasured. This local prototype is not a public-beta readiness claim.

## Next concrete action

Review the desktop and mobile captures and run cross-browser and assistive-technology checks before release; M6 requires a separate task.
