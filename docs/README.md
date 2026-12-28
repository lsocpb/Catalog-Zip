# Documentation

Everything about Framepack / CatalogZip is organized by purpose below.

## [`product/`](product/) — Requirements & planning
- [PRODUCT.md](product/PRODUCT.md) — Product context, target users, and principles
- [SPEC.md](product/SPEC.md) — Functional requirements, CSV/URL rules, security policy, and acceptance criteria
- [IMPLEMENTATION_PLAN.md](product/IMPLEMENTATION_PLAN.md) — Milestone delivery plan (M0–M6)
- [STATUS.md](product/STATUS.md) — Current project status, verification summary, and remaining M6 work

## [`architecture/`](architecture/) — Design & ADRs
- [DESIGN.md](architecture/DESIGN.md) — Visual system, typography, tokens, and UI component rules
- [`decisions/`](architecture/decisions/) — Architecture Decision Records (ADRs)
  - [0001 — Safe local export](architecture/decisions/0001-safe-local-export.md)
  - [0002 — Single-process web lifecycle](architecture/decisions/0002-single-process-web-lifecycle.md)
  - [0003 — Framepack same-origin UI](architecture/decisions/0003-framepack-same-origin-ui.md)
  - [0007 — Owned image previews](architecture/decisions/0007-owned-image-previews.md)
  - [0008 — Oracle pilot proxy](architecture/decisions/0008-oracle-pilot-proxy.md)

## [`api/`](api/) — HTTP contract
- [API.md](api/API.md) — Endpoint reference, session/CSRF flow, limits, and error codes
- [openapi.yaml](api/openapi.yaml) — OpenAPI 3 specification

## [`deployment/`](deployment/) — Operations
- [oracle-pilot.md](deployment/oracle-pilot.md) — Single-VM Docker + Caddy deployment, backup, and rollback runbook

## [`reports/`](reports/) — Milestone engineering reports
- [M5_REPORT.md](reports/M5_REPORT.md) — Initial Framepack frontend implementation report
- [M5_REDESIGN.md](reports/M5_REDESIGN.md) — Redesign, owned image previews, and archive gallery report
- [M5_REFINEMENT.md](reports/M5_REFINEMENT.md) — UI/UX refinement and accessibility pass report
