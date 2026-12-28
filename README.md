# Framepack (CatalogZip)

Turn a Shopify product CSV into a clean, organized ZIP of product image folders, with manifest and error reports — no Shopify login, OAuth app, or browser-side CORS hacks required.

**Live demo:** [https://framepack.duckdns.org/](https://framepack.duckdns.org/)

> **Naming:** **Framepack** is the web application and UI brand. **CatalogZip** is the internal solution, library, API, and CLI name.

---

## What it does

1. **Upload** — Drop a UTF-8 Shopify product CSV (up to 5 MiB / 10,000 parsed records) or try the built-in synthetic sample.
2. **Review** — Inspect products, handles, SKUs, image counts, and catalogue diagnostics. Search, paginate, select products (including no-image products for `no_image` manifest entries), and view bounded, server-proxied thumbnails.
3. **Export** — Queue an asynchronous background export job. Track real server progress (`queued → downloading → packaging → completed / completed_with_errors`), cancel safely, or refresh and return in the same browser session.
4. **Download** — Browse the actual contents of the generated ZIP grouped by product folder, inspect individual images in Quick Look, review `errors.csv` details for partial results, download the archive, or delete it immediately.

Every ZIP contains:
- `products/<safe-folder>/<safe-folder>_<index>.<ext>` — deduplicated images ordered by gallery position, then unpositioned and variant-only images
- `manifest.csv` — mapping of every product/image association, status, error code, byte count, and SHA-256 hash
- `errors.csv` — structured import and download diagnostics
- `README.txt` — archive summary, naming notes, and CSV formula-protection rules

---

## Architecture

CatalogZip is designed as a **single-process modular monolith** with strict boundaries between domain logic, HTTP/lifecycle management, CLI tooling, and the React UI.

```mermaid
flowchart LR
    Browser["Browser<br/>React 19 + TypeScript + Vite"]
    Proxy["Caddy<br/>HTTPS / TLS"]
    API["CatalogZip.Api<br/>ASP.NET Core 10"]
    Worker["Background Worker<br/>& Cleanup Loop"]
    DB[("SQLite (WAL)<br/>+ Private Temp Storage")]
    Core["CatalogZip.Core<br/>Parser · Planner · Downloader · ZIP"]
    CDN["cdn.shopify.com:443<br/>HTTPS only, vetted IP"]
    CLI["CatalogZip.Cli<br/>inspect · plan · export"]

    Browser -->|"Same-origin HTTPS<br/>HttpOnly cookie + CSRF"| Proxy
    Proxy -->|"Trusted proxy hop"| API
    API --> Core
    API --> DB
    API --> Worker
    Worker --> Core
    Worker --> DB
    Core -->|"DNS-to-socket check<br/>No redirects / no proxy"| CDN
    CLI --> Core
```

### Module boundaries

| Path | Responsibility | Dependencies |
| :--- | :--- | :--- |
| `src/CatalogZip.Core/` | Offline CSV parsing, deterministic catalogue grouping, folder/filename planning, SSRF-safe outbound connection policy, streaming downloads, archive writer, and CSV/README reports. | Pure .NET library — **no** CLI, ASP.NET, SQLite, or frontend dependencies. |
| `src/CatalogZip.Api/` | Same-origin HTTPS API, anonymous session cookies, CSRF enforcement, admission limits, SQLite WAL lifecycle, background export worker, download leases, and bounded owned image preview services. Optionally serves built `web/dist`. | `CatalogZip.Core`, ASP.NET Core, EF Core SQLite |
| `tools/CatalogZip.Cli/` | Standalone CLI for local `inspect`, `plan`, and `export` workflows with cooperative Ctrl+C cancellation and structured JSON summaries. | `CatalogZip.Core` |
| `web/` | Framepack SPA: landing page, upload, review, live job tracking, archive gallery, Quick Look dialog, help, and error/expiry states. No duplicate planner logic. | React 19, TypeScript, Vite, React Router, Lucide, Inter Variable |
| `tests/` | Unit, integration, Kestrel HTTPS smoke, proxy header, offline Playwright browser host (`Framepack.BrowserHost`), and synthetic CSV fixtures. | xUnit, Playwright |

---

## Key engineering & security highlights

- **SSRF & network safety:** Strict allowlist (`https://cdn.shopify.com:443` only, no credentials/fragments/redirects/proxies). Every DNS result is validated at connection time and connected to by vetted IP while preserving original TLS hostname/SNI and certificate validation.
- **Content verification:** Downloaded payloads require both a matching `Content-Type` and magic-byte signature (JPEG, PNG, WebP). Extensions are never guessed from URLs.
- **Streaming & hard resource bounds:** Actual stream reads enforce byte limits even when `Content-Length` is missing or spoofed. Archives are written to temporary files and atomically renamed on success.
- **Safe owned image previews:** Browser `<img>` elements never hotlink untrusted CSV URLs. Thumbnails and archive previews are served via session-owned API endpoints with bounded concurrency (`4` near-viewport requests), a `1 MiB`/image limit, ephemeral cache, and ZIP download leases.
- **Session & request security:** Anonymous `__Host-CatalogZip` cookies (`HttpOnly`, `Secure`, `SameSite=Lax`, 24h lifetime), exact `Origin` + `X-CatalogZip-Request: 1` CSRF checks on mutations, UUID `Idempotency-Key` on export creation, and no CORS.
- **Spreadsheet-safe reports:** All cells in `manifest.csv` and `errors.csv` neutralize potential spreadsheet formulas (including after whitespace/control prefixes) with a leading apostrophe.
- **Offline deterministic tests:** The full backend and browser test suite runs without Internet access or live Shopify CDNs using controlled HTTP transports and synthetic fixtures.

---

## Tech stack

| Layer | Technology |
| :--- | :--- |
| **Backend** | .NET 10 (pinned via `global.json`: `10.0.403`), ASP.NET Core Minimal APIs, CsvHelper 34.0.0 |
| **Persistence** | SQLite (WAL mode) via EF Core SQLite + private managed temp filesystem |
| **Frontend** | React 19, TypeScript 6, Vite 7, React Router 7, Inter Variable, Lucide icons |
| **Testing** | xUnit 2.9.3, Microsoft.AspNetCore.Mvc.Testing, Playwright 1.64.1, `@axe-core/playwright` |
| **Deployment** | Multi-stage Dockerfile, Docker Compose, Caddy (automatic HTTPS) |

---

## Repository structure

```text
.
├── src/
│   ├── CatalogZip.Core/      # Domain logic: CSV, planning, downloads, ZIP writer
│   └── CatalogZip.Api/       # HTTPS API, sessions, SQLite lifecycle, worker, previews
├── tools/
│   └── CatalogZip.Cli/       # Standalone CLI (inspect, plan, export)
├── web/                      # Framepack React/TypeScript/Vite frontend
├── tests/
│   ├── CatalogZip.Core.Tests/
│   ├── CatalogZip.Api.Tests/
│   ├── e2e/                  # Offline BrowserHost for Playwright E2E
│   └── fixtures/synthetic/   # Versioned synthetic CSV fixtures
├── docs/
│   ├── README.md             # Documentation index
│   ├── product/              # PRODUCT, SPEC, IMPLEMENTATION_PLAN, STATUS
│   ├── architecture/         # DESIGN.md & ADRs (decisions/)
│   ├── api/                  # API.md & openapi.yaml
│   ├── deployment/           # Oracle single-VM pilot runbook
│   └── reports/              # Milestone UI & engineering reports
├── Dockerfile
├── compose.yaml
├── Caddyfile
└── .env.example
```

---

## Local development

### Prerequisites
- **.NET 10 SDK** (pinned in `global.json`: `10.0.403`, `latestPatch` roll-forward)
- **Node.js** `20.19+` (20.x) or `22.12+` with npm

### 1. Setup & HTTPS certificate

From the repository root:

```powershell
dotnet dev-certs https --trust
New-Item -ItemType Directory -Force .local/https | Out-Null
dotnet dev-certs https --export-path .local/https/localhost.pem --format PEM --no-password
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore

Set-Location web
npm ci
Set-Location ..
```

### 2. Run API + Vite dev server

Terminal 1 (API on `https://localhost:7240`):

```powershell
$env:CatalogZip__Origin = 'https://localhost:5173'
$env:CatalogZip__DataRoot = Join-Path (Get-Location) '.local/catalogzip'
dotnet run --project src/CatalogZip.Api --no-build --no-restore --no-launch-profile -- --urls https://localhost:7240
```

Terminal 2 (Frontend on `https://localhost:5173`):

```powershell
Set-Location web
npm run dev
```

Open **`https://localhost:5173`**. Vite proxies `/api` to `https://localhost:7240` with certificate verification enabled and preserves browser `Origin`.

### 3. Serve the production build locally

```powershell
Set-Location web
npm run build
Set-Location ..

$env:CatalogZip__Origin = 'https://localhost:7240'
$env:CatalogZip__DataRoot = Join-Path (Get-Location) '.local/catalogzip'
$uiRoot = Join-Path (Get-Location) 'web/dist'
dotnet run --project src/CatalogZip.Api --no-build --no-restore --no-launch-profile -- --urls https://localhost:7240 --webroot $uiRoot
```

Open **`https://localhost:7240`**.

---

## Testing & checks

### Backend (.NET)

```powershell
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
dotnet test CatalogZip.slnx --no-build --no-restore
dotnet format CatalogZip.slnx --verify-no-changes --no-restore
```

### Frontend & offline browser E2E (Playwright)

```powershell
dotnet restore tests/e2e/Framepack.BrowserHost.csproj --locked-mode
Set-Location web
npm exec playwright install chromium
npm run typecheck
npm run lint
npm run build
npm test          # UI + accessibility (axe-core) with controlled API responses
npm run test:e2e  # Real API/Core/SQLite/ZIP flow with controlled outbound images
npm run test:proxy
npm run test:visual
```

All tests run completely offline — no Internet or live Shopify store is required.

---

## CLI usage

```powershell
New-Item -ItemType Directory -Force .artifacts | Out-Null

# Inspect catalogue structure and get deterministic product IDs (no URLs/titles/SKUs printed)
dotnet run --project tools/CatalogZip.Cli --no-build -- inspect --input tests/fixtures/synthetic/variants.csv

# Generate a deterministic JSON export plan
dotnet run --project tools/CatalogZip.Cli --no-build -- plan --input tests/fixtures/synthetic/variants.csv --output .artifacts/synthetic-plan.json

# Download images and package the ZIP archive (add --product-id <id> to filter, --overwrite to replace)
dotnet run --project tools/CatalogZip.Cli --no-build -- export --input tests/fixtures/synthetic/variants.csv --output .artifacts/synthetic-export.zip
```

**Export exit codes:** `0` full success · `4` partial success (ZIP published with warnings/failures) · `3` export failed (no ZIP published) · `130` cancelled · `2` invalid CLI arguments.

---

## Default limits & retention

| Category | Limit |
| :--- | :--- |
| CSV input | 5 MiB · 10,000 parsed records |
| Per export | 100 selected products · 500 unique source URLs · 1,000 planned archive entries |
| Images | 20 MiB per attempt · 250 MiB total read bytes (incl. retries) |
| Archive | 500 MiB uncompressed image bytes · 20 MiB combined reports |
| Timing | 10 min job deadline · 30 s per attempt · 2 concurrent downloads · up to 3 attempts |
| Previews | 1 MiB per thumbnail · 32 MiB ephemeral shared cache · 4 concurrent browser requests |
| Retention | 1h imports (or while active) · 1h completed ZIPs · 24h anonymous sessions · 7d content-free job metadata |

Full limit configuration and error codes are documented in [docs/api/API.md](docs/api/API.md) and [docs/product/SPEC.md](docs/product/SPEC.md).

---

## Deployment

The project includes a multi-stage `Dockerfile`, `compose.yaml`, `Caddyfile`, and `.env.example` for single-VM deployment behind Caddy with automatic TLS and one exact trusted proxy hop. Operational instructions, backup/rollback notes, and security prerequisites live in [docs/deployment/oracle-pilot.md](docs/deployment/oracle-pilot.md).

---

## Documentation

Browse the full documentation index in [docs/README.md](docs/README.md):

| Section | Contents |
| :--- | :--- |
| [docs/product/](docs/product/) | [PRODUCT.md](docs/product/PRODUCT.md), [SPEC.md](docs/product/SPEC.md), [IMPLEMENTATION_PLAN.md](docs/product/IMPLEMENTATION_PLAN.md), [STATUS.md](docs/product/STATUS.md) |
| [docs/architecture/](docs/architecture/) | [DESIGN.md](docs/architecture/DESIGN.md) and [Architecture Decision Records (ADRs)](docs/architecture/decisions/) (`0001`, `0002`, `0003`, `0007`, `0008`) |
| [docs/api/](docs/api/) | [API.md](docs/api/API.md) and [openapi.yaml](docs/api/openapi.yaml) |
| [docs/deployment/](docs/deployment/) | [oracle-pilot.md](docs/deployment/oracle-pilot.md) |
| [docs/reports/](docs/reports/) | [M5_REPORT.md](docs/reports/M5_REPORT.md), [M5_REDESIGN.md](docs/reports/M5_REDESIGN.md), [M5_REFINEMENT.md](docs/reports/M5_REFINEMENT.md) |
