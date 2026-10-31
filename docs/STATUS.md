# CatalogZip status

## Current milestone/task

**M4 review fixes R001–R006 implemented and verified locally; ready for independent re-review, not independently accepted.** See `docs/reviews/M4-fixes.md`. Starting HEAD was `0dd9ea2`, with a clean working tree/index. M0–M3 acceptance remains recorded in `docs/reviews/M2-M3-review-02.md`. No stage, commit, push, deployment, original-review edits or private-fixture edits. Stop before M5.

## Completed behavior

The M4 HTTPS API, secure anonymous sessions/CSRF/ownership, SQLite queue, Core-based exporter, cancellation, private downloads/leases, expiry, cleanup and restart recovery remain implemented. CLI behavior and M2–M3 safety boundaries are retained.

- R001: private storage scan tolerates disappearing managed job files/directories at both metadata and enumeration boundaries; permission/other disk errors and missing durable roots still fail. Conservative reservations remain in force; the scan is not an atomic quota.
- R002: malformed/truncated multipart is 400 INVALID_UPLOAD within a request-read-only IO boundary; persistence failures remain server errors. Failed uploads release buffers/slots and leave no accepted resources.
- R003: persisted terminal summary and worker logging reflect final lifecycle outcome after cancellation/host-stop/deadline/artifact checks. Failed/cancelled archive counts are zero; actual source counters remain historical. Startup also repairs old inconsistent terminal summaries without shifting their existing deadlines.
- R004: status/cancel/delete share ownership and availability rules. Deleted/expired/foreign resources return 404, including repeated DELETE; internal cleanup remains separate.
- R005: one timestamp per short metadata operation, durable overdue-queued resolution before status/admission, immediate logical capacity for expired sessions/imports, reservation release once. Running work retains imports/reservations; physical files, including leased files, continue to count until removed.
- R006: public storage path checks normalize ending separators including filesystem roots; Core ExportAsync rejects null inputPath explicitly.

API/OpenAPI/README and ADR 0002 document the actual fixes. SPEC/IMPLEMENTATION_PLAN/AGENTS and dependencies/lockfiles are unchanged. The sanitized fixes report is trackable through a narrow ignore exception; original review reports remain ignored.

## Verification commands/results

Executed from repository root on Windows, SDK 10.0.201 / runtime 10.0.5:

```powershell
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m4-fixes-test-results
dotnet format CatalogZip.slnx --verify-no-changes --no-restore
git -c safe.directory=C:/Users/socik/Documents/catalogzip diff --check
dotnet test tests/CatalogZip.Api.Tests --no-build --no-restore --filter Local_HTTPS_smoke_upload_preview_export_status_download_delete
```

PASS: locked restore; build (0 warnings/errors); **304 tests, 0 failed/skipped: 226 Core/CLI + 78 API**; format verification; whitespace check. TRX: ignored `.artifacts/m4-fixes-test-results/`. Separate Kestrel/HTTPS smoke PASS (1/1), also included in the full suite. No Internet/Shopify downloads: real HTTP/TLS/SQLite/files/ZIP with controlled image transport. Approved normal-user test execution avoids the sandbox Schannel restriction; Git uses per-command safe.directory only.

| Acceptance / review guarantee | Executed evidence |
|---|---|
| F07/F09, R001 | Controlled file and directory removal during scan, exact retained byte sum, propagated IO/permission faults, HTTP import/export admission races |
| F01/F07, R002 | Empty/no-boundary/truncated multipart through HTTP: RED before fix, 400/code/no leftovers/slot recovery after fix; disk failure stays 500; existing upload limits PASS |
| F08/A13, R003 | Full HTTP status + durable summary for success/partial/cancel/host stop/deadline/missing ZIP/recovery/legacy metadata; real host stop and SQLite reopen checked through original-session HTTP |
| A12/A13, R004 | Cancel/delete/status of expired/deleted resources and foreign sessions, without depending on physical cleanup |
| F07/F08/A13, R005 | Session/import/active-job/queue capacity, import deletion/status at deadline without cleanup, concurrent deadline barrier, retained disk bytes and active worker reservation |
| R006 | Public-root ending-separator/filesystem-root checks and null Core input guard; original cases RED before fix |
| Existing A01–A13 / CLI | Prior parser/planner/downloader/ZIP/CLI, ownership/CSRF, lease finish/error/disconnect/timeout and restart tests all PASS; offline real Kestrel HTTPS flow PASS |

35 new cases supplement the previous 269 tests. Targeted RED/GREEN evidence and test-fixture disposal corrections are recorded in the fixes report; no failed final check is hidden.

## Known gaps/blockers

No current implementation blocker; independent re-review remains outstanding. Local single-instance prototype only, without M5 UI or public hosting. No Linux/macOS, load/soak, full physical disk exhaustion, abrupt process-kill or power-loss/fsync verification. The scan plus reservations is conservative application admission, not an OS quota against other processes. Private root ownership/ACLs and the existing CLI filesystem limitations remain necessary.

SQLite/WAL deletion is logical, not guaranteed forensic erasure or backup removal. Operator backups/log-provider retention remain M6 concerns. Schema v1 is unchanged; future schema updates still require explicit transactional migrations. Running work and active leases protect files until acknowledgement/response closure. Tests verify controlled race boundaries, not every possible filesystem scheduling pattern.

## Next concrete action

Independently re-review R001–R006 against `docs/reviews/M4-fixes.md`, SPEC F07–F09 and A12–A13. Address concrete findings before a separately authorized M5 task. Do not deploy publicly from this milestone.
