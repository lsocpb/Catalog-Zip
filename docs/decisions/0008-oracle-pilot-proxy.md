# Single-VM pilot proxy and storage

Date: 2026-11-03. Scope: deployment package, no actual deployment.

## Context

The app requires HTTPS, uses the client IP for admission limits and owns a single SQLite/private-files root. TLS must terminate on the VM while the existing API, worker, cleanup and same-origin UI remain one instance.

## Decision

Use Caddy as the only public ingress, with an explicitly addressed Compose network peer. Enable ASP.NET forwarded scheme and client IP for exactly that peer and one hop, only when `CatalogZip:TrustedProxy` is configured. Keep the exact HTTPS Origin, secure cookie and mutation checks. Caddy ignores client-supplied forwarding headers by default. The network must not be shared with untrusted containers; Docker host administrators can reach or modify it. The application remains able to make its validated outbound requests.

Bind-mount the existing private root at `/var/lib/framepack` and prepare it for UID 1654; SQLite, its WAL, private files and Data Protection keys share its lifecycle. Caddy has separate persistent named volumes. Keep release-tagged images locally for rollback, and back up the entire private root offline while the app is stopped.

## Consequences

This is single-instance infrastructure with manual backups and operating steps, not high availability. The fixed Compose subnet may need an operator-selected non-overlapping replacement; both the Caddy address and trusted-proxy setting must change together. Public HTTPS, ARM64, host firewall, real workload capacity and operational recovery still require tests on the target. Backups retain private data outside the application's automatic cleanup. The deployment package does not complete the other M6 release-hardening criteria or provide a private access gate.
