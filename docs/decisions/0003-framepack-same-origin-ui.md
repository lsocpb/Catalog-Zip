# Framepack same-origin UI and offline browser harness

Date: 2026-10-31. Scope: local M5, no public deployment.

## Context

M4 requires exact HTTPS Origin, a Secure HttpOnly host cookie and the custom mutation header. A plain HTTP Vite server or a proxy that rewrites Origin would undermine this contract. The existing API has no exact-plan preview endpoint. Browser acceptance must exercise real ZIP creation without accessing Shopify or exposing test controls.

## Decision

Build React/TypeScript with Vite and npm. Vite uses the trusted ASP.NET development certificate and forwards `/api` over verified HTTPS without changing Origin. Local launch scripts explicitly trust that exported certificate in Node, which does not otherwise necessarily share the Windows certificate store. Production-build inspection serves `web/dist` through the existing API's optional webroot. Only known UI routes map to index.html; API misses remain problem JSON. Private storage validation still checks the actual webroot.

Keep the wire contract and Core unchanged. Display server catalogue totals and selected product IDs; the archive tree is a labelled static example. Final naming, associations, collision handling and source validation remain backend responsibilities. A session-scoped pending request retains its UUID and exact ID payload for explicit retry after uncertain acceptance; no mutation auto-retry. Cookies remain inaccessible to JS. Resource URLs recover a job; session storage only helps navigation and selection.

Use a separate local test executable with WebApplicationFactory/Kestrel, real HTTPS/SQLite/files/worker, injecting only the existing outbound HttpClient seam. Fixed synthetic source paths return PNG, 404 or a cancellable delay. No test-control endpoint or production security switch. Playwright UI tests intercept API independently; backend tests download and inspect actual ZIP bytes. Native download avoids JS archive buffering; status preflight cannot eliminate a subsequent expiry race.

## Consequences

Development and production origins differ and must be configured explicitly. Browser tests need the trusted/exported local certificate. The test executable is not part of the public app or solution release surface. Test data and browser artifacts stay under ignored .artifacts/m5. No live CDN check, additional backend contract, distributed service or M6 hosting is introduced. A new tab without a recovery hint can hit ACTIVE_JOB and must return to the original job URL; the API offers no job-list endpoint.
