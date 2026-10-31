# CatalogZip status

## Current milestone/task

**M4 implemented and verified locally; ready for independent review, not independently accepted.** M0–M3 acceptance is recorded in the existing `docs/reviews/M2-M3-review-02.md`. Work stops before M5. No stage, commit, push, deployment or private-fixture edits were performed.

## Completed behavior

- `src/CatalogZip.Api`: ASP.NET Core Minimal APIs for session bootstrap, multipart CSV upload, URL-free preview, owned export admission/status/cancel/download/delete and import removal. CLI contracts and existing parser/planner/downloader/ZIP behavior remain in Core; the API uses a server-created plan snapshot through the shared export orchestration.
- Fixed 24-hour anonymous sessions: cryptographic 256-bit cookie secret, hash persisted in SQLite, Secure/HttpOnly/SameSite=Lax/host-only cookie. Every mutation requires an existing session, configured HTTPS Origin and `X-CatalogZip-Request: 1` as specified in F08. Bootstrap retains the specified GET/204 exception; no separate secret CSRF body token. No HTTP security fallback, broad CORS or public storage.
- SQLite/EF schema v1 and version gate; one private filesystem root, single-host lock, short serialized lifecycle operations. One transaction accepts the idempotency key/fingerprint, retains the import through an active job and stores a self-contained plan/queue row. No HTTP or packaging inside a transaction. Matching concurrent/terminal replays return the same 202/Location; changed payload is 409; deleted/expired replay is concealed 404.
- Bounded persistent queue (five waiting plus one worker), one nonterminal job/session, session/IP/global start limits, import/session/read/lease capacity and conservative global disk reservations. Core limits are validated before admission and enforced during execution. Upload limits count actual CSV and multipart bytes, including unknown-length streams; raw CSV is never saved to disk.
- Durable enqueue-time deadline, downloading/packaging phases, sampled source-result progress and honest final counters. Full/partial/zero-success outcomes, queued/running cancellation and host-stop cancellation. Delete immediately hides and requests cancellation; completion rechecks cancellation/deadline before making a result available.
- Hour-long import/result retention, minute cleanup, seven-day content-free terminal metadata, expired-session removal. Atomic download-open/lease boundary; at most eight responses and five-minute transfer duration. Existing transfer can finish after delete/expiry; new transfers are blocked immediately. Success/failure/disconnect/timeout all release the lease. Active worker files are protected, filesystem failures retried, absent files tolerated, managed orphans retried during maintenance.
- Startup fails interrupted downloading/packaging with JOB_INTERRUPTED, validates existing completed artifacts, preserves eligible queued work, removes managed partial/orphan files and clears process-local leases. Recovery is repeatable. Complete ZIP publication remains Core's closed-file rename; a partial file is never adopted as success.
- README local HTTPS/configuration/storage instructions, full flow in `docs/API.md`, `docs/openapi.yaml`, rationale and operational constraints in `docs/decisions/0002-single-process-web-lifecycle.md`. SPEC/plan/AGENTS were not rewritten.

## Verification commands/results

Executed from repository root, SDK 10.0.201 / runtime 10.0.5 on Windows:

```powershell
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m4-test-results
dotnet format CatalogZip.slnx --verify-no-changes --no-restore
git -c safe.directory=C:/Users/socik/Documents/catalogzip diff --check
```

Final results: locked restore PASS; build PASS (0 warnings/errors); **269 passed, 0 failed, 0 skipped: 225 Core/CLI + 44 API**; format verification PASS; whitespace check PASS. Final TRX files are in ignored `.artifacts/m4-test-results/`. No live CDN smoke was run for M4.

Offline local HTTPS smoke PASS: `dotnet test tests/CatalogZip.Api.Tests --no-build --no-restore --filter Local_HTTPS_smoke_upload_preview_export_status_download_delete`. The same smoke runs in the full suite: real loopback Kestrel/TLS, session cookie, multipart upload, preview, durable enqueue/poll, controlled HTTP image adapter, actual SQLite/files, downloaded ZIP opened and inspected, then deletion. It trusts only its generated test certificate with hostname verification, without changing production source/TLS policy.

| Acceptance / guarantee | Executed evidence |
|---|---|
| F01/F04, existing A01–A05 | Core regression suite; HTTP upload/preview make zero image requests, invalid/oversized/unknown-length input, forged multipart |
| F05–F07, A06–A11 | Existing 225 Core/CLI checks plus HTTP full/partial/all-failed exports and actual downloaded ZIP bytes/report entries |
| A12, F08 | Separate sessions A/B cannot preview/status/download/cancel/delete/export foreign resources; secure cookie and Origin/header/session checks |
| F07/F08 admission | Concurrent idempotent requests create/download once; terminal replay survives import deletion; conflict/deleted/expired replay; queue overflow creates no row/key; session/IP/global/admission/storage limits |
| A13 work lifecycle | Queued/running cancel, concurrent cancel/completion, running delete, host stop, queue deadline, active import retention and expiry/enqueue race |
| A13 file lifecycle | Access expiry before physical cleanup; HTTP response blocked while delete/cleanup runs; lease release on finish/failure/disconnect/timeout; lease capacity; Windows file-in-use retry and missing-file cleanup |
| A13 restart | Repeated recovery, real SQLite reopen, queued execution after recovery, interrupted/overdue jobs, partial/orphan removal |

NuGet dependency resolution was explicit and lockfiles retained. The original native SQLite 2.1.11 dependency failed audit; resolved bundle 3.0.5 supplies SQLite 3.53.4. TimeProvider.Testing resolved to 10.1.0 and was pinned. Audit remains enabled. Initial development checks exposed transport-error response handling and Windows ephemeral server-key issues; corrected and covered by the final passing checks. Real TLS tests require a normal user process because restricted Windows Schannel can fail before handshake; final full tests ran through the approved `dotnet test` escalation. Git uses a per-command safe.directory option, with no global Git configuration change.

## Known gaps/blockers

No current implementation blocker. Independent M4 review is outstanding. This remains a **local single-instance prototype**, without UI, hosting, public-beta isolation, load/soak tests, full-size physical disk exhaustion, abrupt-process-kill/power-loss durability testing or Linux/macOS execution. Restart tests reconstruct durable interrupted states and reopen the real database; they do not prove fsync/power-loss guarantees.

The lifecycle gate and root lock apply to cooperating application code; the host account must own a private root. External filesystem/link/disk changes are outside its isolation. Storage admission reserves worst-case application work and counts actual usage; it is not an OS quota against other processes. SQLite/WAL deletion is logical, not guaranteed forensic erasure or backup removal. Local operator backups/log-provider retention must be addressed before M6. Schema v1 creation/version rejection is implemented; future schema upgrades require explicit transactional migrations before accepting a new version. The OpenAPI file is documentation; no Swagger UI is included.

Reviewer focus: atomic admission/replay/import retention, cancellation versus completion, availability/open/delete lease boundary, cleanup retry/restart ordering, storage reservation accounting and narrow Core integration. Existing CLI filesystem/TLS limitations from ADR 0001 still apply.

## Next concrete action

Independently review M4 against SPEC F07–F09 and A12–A13, using the API integration suite and local HTTPS flow. Address concrete review findings before a separately authorized M5 task. Do not deploy publicly from this milestone.
