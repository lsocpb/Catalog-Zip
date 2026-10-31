# Single-process web lifecycle

Date: 2026-10-31. Scope: M4 local API; no public deployment.

## Context

M4 needs durable admission, ownership, cancellation and safe file deletion without adding distributed infrastructure. Core already implements the catalogue, plan, downloader and complete archive publication. SPEC F08 defines session bootstrap, the Origin/custom-header CSRF protocol and idempotent export admission.

## Decision

Use one ASP.NET Core host with EF Core/SQLite and a private local root. An exclusive root lock prevents a second cooperating host from opening the same store. A singleton lifecycle gate serializes short database operations and the availability/open/lease/delete boundary. Contexts are short lived, pooling is disabled, SQLite uses WAL with a busy timeout. Export admission has one transaction containing the key, fingerprint, plan snapshot and queued row. The database itself is the bounded queue; worker polling every 200 ms avoids a database/channel dual-write gap. There is one export loop and a concurrent minute maintenance loop in the same BackgroundService. No gate or database transaction spans image HTTP, packaging or response streaming.

Keep session tokens only in Secure HttpOnly SameSite=Lax host cookies; persist SHA-256 token hashes with fixed 24-hour expiry. Bootstrap is the SPEC exception: GET /api/session may create a cookie and always returns 204/no-store. Every other mutation requires the existing session, exact configured HTTPS Origin and X-CatalogZip-Request: 1. This is the specified CSRF protocol, not a secret token returned in the body: an off-origin browser cannot add the header without a preflight, and the host enables no CORS. There is no HTTP cookie fallback. Anonymous resource IDs never authorize access.

Persist normalized catalogues and self-contained Core plan snapshots as JSON in SQLite, not CSV or downloaded payloads. Product IDs are Core's catalogue identities; selection is validated against the owned import. Imports have no cascading relationship to jobs. A cancelled running job remains active until Core returns; its import cannot be deleted in that interval. DELETE jobs hides immediately and requests cancellation. Explicit POST cancel retains status; terminal cancel is a no-op. Whichever operation takes the gate first determines whether cancellation was requested before completion; completion rechecks that flag before publishing an available outcome.

Core gains a plan entry point and source-result/phase progress callback while sharing the existing CLI orchestration. The callback only replaces an in-memory progress sample; the worker persists changes at most every 200 ms and writes final counters once. Intermediate phases can finish between polls. Core still owns every domain limit, image decision and ZIP/report rule. Remaining duration is calculated from the durable enqueue-time deadline, so waiting consumes the same ten minutes.

Open the ZIP and acquire an in-memory counted lease under the lifecycle gate. Response disposal releases the lease exactly once after success, disconnect, timeout or error. At most eight transfers, each at most five minutes by default. Delete/expiry block new opens immediately; current responses may finish within that bound. Cleanup defers result deletion while any lease is held, and never removes active worker files. Restart clears process-local leases, fails interrupted downloading/packaging jobs with JOB_INTERRUPTED, preserves eligible queued rows and removes managed orphan directories. No partial ZIP is adopted as completed.

Schema v1 is created from the explicit EF model with EnsureCreated; PRAGMA user_version records the version. Startup accepts only 0 (create/recover creation) and 1. Future schema changes must add a reviewed transactional version-to-version migration before raising that accepted version; replacing a live database or invoking EnsureDeleted is not an upgrade. This milestone has no earlier web schema to migrate.

Admission reserves worst-case response bytes + duplicated archive image bytes + report bytes + 16 MiB filesystem overhead, plus three times UTF-8 plan size for SQLite/WAL growth. Imports reserve three times normalized JSON size plus 1 MiB before saving, respecting outstanding job reservations. Actual managed usage and drive free space are checked. These reservations deliberately overcount already written active data, preferring rejection to oversubscription. External processes must not modify or fill the private root or disk; this is not an OS disk quota. Default managed budget is 8 GiB, with bounded imports/sessions/hourly starts as further metadata bounds.

## Consequences

SQLite is the durable truth; a crash after admission needs no channel repair. A completed row is written only after Core closes and renames the complete ZIP. Crash after rename and before terminal commit fails that interrupted job on restart. There is no power-loss/fsync or resumable-export guarantee. The private root must be accessible only to the host account (Unix root mode 0700; on Windows use a private account directory/ACL). No protection against a hostile process running as that account is claimed.

Content is removed after expiry/delete, with transient filesystem failures retried each maintenance pass, including startup orphans. Terminal rows retain only aggregate outcome, opaque ownership/import identifiers, key/fingerprint and timestamps for seven days; expired sessions are removed. SQLite deletion reclaims logical rows, not guaranteed forensic erasure of WAL/free pages or backups. Local data volume, keys and any operator backups are private; backups are outside automatic cleanup. This must be revisited before M6 release. Logs contain only request/job IDs, stable codes and aggregate counts; request/body logging and broad CORS are not enabled.

EF SQLite 10.0.5 and MVC testing 10.0.5 match net10.0. NuGet resolution selected SQLitePCLRaw.bundle_e_sqlite3 3.0.5 / SQLite 3.53.4 to avoid the audited vulnerable 2.1.11 native dependency, and TimeProvider.Testing 10.1.0. Versions and transitive dependencies are locked. Review package upgrades separately; audit remains enabled.
