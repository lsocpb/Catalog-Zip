# CatalogZip / Framepack status

## Current milestone/task

M6 Oracle single-VM pilot packaging requested; implementation prepared, container and target verification pending. The operator reports `framepack.duckdns.org` points to `<vm-ip>`, the VM is aarch64, and Docker/Compose work via `sudo docker`; these reports have not been independently verified in this task. No deployment or commit performed. This task does not complete all M6 release-hardening criteria.

## Completed behavior

- Multi-stage frontend/API Dockerfile, single-instance Compose with Caddy, persistent private root and Caddy volumes, bounded logs and restart policy. The CLI and existing limits remain unchanged.
- Optional exact trusted proxy enables one forwarded scheme/client-IP hop before HTTPS and CSRF checks; default direct operation does not trust forwarded headers. A minimal HTTPS-only `/health` returns 204. Deployment/rollback/backup instructions and manual prerequisites are in `docs/deployment/oracle-pilot.md`; see ADR 0008.
- Existing lifecycle tests exercise SQLite restart, queued/running recovery, session ownership and cleanup. Local Windows process smoke served built SPA and API through simulated trusted forwarding and created SQLite in the private root; it did not exercise a container or real Caddy.

## Verification commands/results

- `dotnet test CatalogZip.slnx --no-restore`: PASS, 226 Core and 99 API tests. After extending proxy coverage, `dotnet test tests/CatalogZip.Api.Tests/CatalogZip.Api.Tests.csproj --no-restore --filter FullyQualifiedName~ProxyTests`: PASS, 3 tests including real Kestrel, trusted/untrusted scheme forwarding, forwarded IP, secure cookie and CSRF.
- From `web`: `npm run lint`, `npm run typecheck`, `npm run build`: PASS. Build reports nonfatal upstream `use client` notices.
- `dotnet publish src/CatalogZip.Api/CatalogZip.Api.csproj -c Release --no-restore -o .artifacts/oracle-publish`: PASS on Windows.
- `docker compose -p catalogzip --env-file .env.example config`: PASS on Windows with `https://framepack.duckdns.org` as the app origin. Earlier `docker compose --env-file .env.example build` failed because the local Docker daemon pipe was unavailable. Start Docker and repeat, then run the runbook's container checks.
- Local Windows smoke: compiled API with `CatalogZip__Origin=https://localhost`, `CatalogZip__TrustedProxy=127.0.0.1`, private `CatalogZip__DataRoot`, built `web/dist`, and HTTP loopback carrying `X-Forwarded-Proto: https`: PASS for SPA HTML, `/api/session`, `/health` and SQLite creation. This is not public HTTPS or a Docker test.

## Known gaps/blockers

- Image build, container persistence/restart and Caddy integration, Linux ARM64, OCI firewall and public HTTPS were not verified. Docker daemon is unavailable locally. No deployment was performed.
- M6 CI/offline E2E packaging, independent egress/firewall review, representative runtime/RAM/disk/load measurements, backup/restore rehearsal, beta access policy, cross-browser/accessibility checks and constrained-mobile memory ceiling remain open. No public-beta readiness is claimed. Backups retain private data outside automatic cleanup.

## Next concrete action

Start a Docker daemon and build/smoke-test the Compose stack, then review the remaining M6 security and capacity work. Before first VM start, confirm DNS, select a beta access policy and configure OCI/host firewall, private data directory and reviewed release as documented in the runbook.
