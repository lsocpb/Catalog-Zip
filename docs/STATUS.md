# CatalogZip status

## Current milestone/task

**M2–M3 review fixes implemented and verified locally; stop before M4.** See `docs/reviews/M2-M3-fixes.md` for evidence, platform limitations and remaining race constraints. No commit or push was made. Ready for independent re-review of the fixes.

M0–M1 review was read and permits M2. No separate resolution record was found among the available repository files. The original ignored review was preserved. For M3, R001 is handled by filtering archive diagnostics to selected products plus global import warnings; accepted inspect/plan diagnostic scope remains as documented. R002 is handled by optional source URL metadata and an explicit URL-free inspect projection.

## Completed behavior

- M0–M1 parser/grouping/planner remain the sole implementation of product identity, selection, source deduplication, associations, paths and ordering. Added cooperative parser cancellation and diagnostic source identity only.
- M2: existing HTTPS/443/exact CDN URL policy rechecked before HTTP; DNS resolved inside ConnectCallback, entire answer vetted, socket connected directly to a vetted IP. Original hostname/SNI and standard certificate validation retained. Proxy, cookies, redirects, automatic decompression and credentials disabled; HTTP/1.1 fixed to this TCP connection boundary.
- Conservative special-purpose IPv4/IPv6 classification, including mapped IPv4, scoped addresses, CGNAT, metadata, NAT64, Teredo, 6to4, documentation/benchmarking/private/multicast ranges. Rebinding/mixed DNS answers cannot introduce an unvalidated connection.
- Streaming unchanged JPEG/PNG/WebP bytes to private temporary files; matching media type/signature, content-derived extensions, byte lengths and SHA-256. Invalid, empty, short or mismatched contents fail. Signature checks are not full decoding or malware scanning.
- Shared export deadline and concurrency-safe application response-body read budget, including failed attempts. Header-rejected bodies are not read; transport buffering is not counted. At most two complete downloads in flight and three attempts; bounded backoff/Retry-After. No retry for terminal HTTP errors such as 404, redirects, unsafe destinations, invalid contents or size limits.
- M3: `export --input <csv> --output <zip> [--product-id <id> ...] [--overwrite]`. Async bounded CSV read, known limits before network, deduplicated download, ZIP images plus manifest/errors/README. Exact gallery and per-record variant associations, stable index gaps, no_image records, spreadsheet-safe quoted CSV, selected/global diagnostic scope and disambiguated source URLs.
- Actual archive byte budget counts each successful product/source copy, not manifest rows. Additional documented 20 MiB uncompressed report budget prevents title/association amplification without reducing SPEC's 500 MiB image budget. All defaults and exit codes are in README.
- Streamed ZIP in a unique sibling temporary file, publication after complete closure, explicit overwrite, race protection, old-file preservation and cleanup after failures/cancellation. Bounded 64 KiB metadata adapter avoids synchronous disk writes from .NET 10 ZIP entry disposal and propagates cancellation through finalization.
- Safe CLI JSON distinguishes sources, processed/succeeded/failed sources, archived files and manifest associations/records. Exit codes: 0 completed, 4 partial/completed with cleanup warnings, 3 export failure, 130 cancellation, 2 CLI syntax. Import/no-image warnings remain visible without inventing image failures. Primary error and cleanup codes are separate, even without ZIP.
- Architectural rationale: `docs/decisions/0001-safe-local-export.md`. SPEC, milestone order, AGENTS and original review were not rewritten. No dependency versions changed; test lockfile gained the existing CLI project reference.

## Verification commands/results

Review-fix final run: locked restore and build PASS (0 warnings/errors); `dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m2-m3-fixes-test-results` PASS (225 passed, 0 skipped); format verification and diff check PASS. No new live smoke or Unix test was run.

Baseline executed: locked restore, build, tests and formatting all PASS; **73 tests**.

Final executed checks from repository root:

```powershell
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/m3-test-results
dotnet format CatalogZip.slnx --verify-no-changes --no-restore
git -c safe.directory=C:/Users/socik/Documents/catalogzip diff --check
```

Results: restore PASS; build PASS with **0 warnings, 0 errors**; **212 tests passed, 0 failed, 0 skipped**; formatting PASS; whitespace check PASS. M2 was gated before starting M3 with a passing build, formatting and 164 tests. Final tests include subsequent regressions found during M3/self-review.

Environment notes: Git needs a per-command safe.directory option for the sandbox user; global configuration was not changed. The sandbox Windows Schannel fails before TLS handshake with 0x8009030E; the full offline suite was run outside it using approved `dotnet test`, and the actual loopback TLS/SNI/untrusted-certificate test passes there. No public network is needed by tests. Adding the existing CLI test reference required `dotnet restore --force-evaluate`; the sandbox initially blocked NuGet audit, then the approved retry succeeded. Final locked restore passes. Temporary failing tests were corrected, including terminal response retry handling and synchronous ZIP metadata writes.

### Offline end-to-end

PASS: actual CSV parser/planner → controlled HTTP → temporary disk files → reopened ZIP. Verified entry names/order/counts, exact bytes and hashes, exact gallery/variant/source-record/SKU rows, shared source fetched once and copied to products, no-image mixed export, partial and total failure, formula/quotes/multiline cells, selection diagnostics, two blocked URLs on one record, unsafe/colliding/long handles, all local limits including product-copy and report amplification, output race/overwrite, cancellation/deadline during packaging and finalization, disk failure and no unfinished artifacts. CLI exit-code tests use the same export entry point with controlled transport; inspect/plan process regression tests remain offline.

### Explicit live smoke test (one export)

```powershell
dotnet run --project tools/CatalogZip.Cli --no-build -- export --input tests/fixtures/private/products_export.csv --output .artifacts/private-export-m3.zip
powershell -NoProfile -ExecutionPolicy Bypass -File .artifacts/verify-live.ps1
```

PASS: CLI exit 0, **18/18 successful sources, 18 JPEG image entries, 1,781,881 response/image bytes, 0 failed sources, no cleanup errors**. ZIP size **1,789,984 bytes**; **21 total entries**, **17 products**, **18 manifest image associations plus 1 no_image record**, and **1 warning row (NO_IMAGES)**. Opened the actual ZIP; all 18 image hashes/lengths/signatures, order against the existing plan, report/README counts, wax/complete/minimal acceptance cases, excluded source CSV and unchanged private-fixture digest were verified. No unfinished sibling archive remained.

Live ran outside the sandbox because of the observed Schannel restriction, retaining all production CDN/IP/TLS checks. The local PowerShell verifier needed a one-process execution-policy exception; no persistent policy change. Private ZIP, verification script and sanitized aggregate evidence `.artifacts/live-smoke-summary.json` are ignored. No private URLs, titles, SKUs or CSV contents were copied here. The live result is historical, not a guarantee of future CDN availability.

| Acceptance | Verified scope |
|---|---|
| F05, local F07; A10–A11 | Controlled HTTP/time, actual stream accounting/retries/concurrency/cleanup, resolver-to-socket boundary, mixed/rebinding DNS, full IP exclusions, production handler defaults, actual TLS SNI and certificate rejection |
| F06; A04–A05 | Exact no_image/gallery/variant report semantics and explicit row identity; no invented SKU-gallery assignments |
| A06–A09 | Partial/total failures, one download/multiple product copies, safe stable paths and formula-safe reports |
| A01–A04 live | 26 input records/17 products, 18 actual successful image sources, ordered acceptance products and no-image record |
| A10 archive | Actual duplicated image bytes, planned entry limits, report expansion and failed-result cleanup |
| Local cancellation part of A13 | Download/packaging/finalization cancellation, no incomplete published ZIP, earlier output retained |
| A12 and remaining A13/F07–F09 web lifecycle | Outside M2–M3; not implemented or claimed verified |

## Known gaps/blockers

Path preflight and publication are not atomic against concurrent filesystem changes. Windows symlink creation was denied by local privileges; Linux/macOS and their filesystem behavior were not tested. The byte counter measures application body reads, not transport buffering. No load/soak testing or full-size physical disk exhaustion test; abrupt process termination can leave artifacts.

This is a local prototype. No API, sessions/ownership, queue, SQLite, restart/expiry recovery, web rate limits, persistent/global disk quotas or public deployment isolation exists. These remain M4+; no production-ready claim. CSV input stays owned by the user and is not deleted. Reports/plans/ZIP contain private data and must remain private.

## Next concrete action

Independently review the M2–M3 fixes and their documented limitations. Do not begin M4 without a separate assignment.
