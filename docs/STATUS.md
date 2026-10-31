# CatalogZip status

## Current milestone/task

M0 and M1 completed and verified on 2026-10-31. Scope ends at local CSV inspection and deterministic JSON export planning. The initial repository contained documentation and an ignored private fixture, with no implementation or previous STATUS. Initial tracked working tree was clean.

## Completed behavior

- Minimal .NET 10 solution: Core, CLI and Core.Tests. Verified SDK 10.0.201/runtime 10.0.5 on Windows; `global.json` pins the SDK feature band, allows patch updates and excludes previews.
- Nullable references, SDK recommended .NET analyzers, xUnit analyzers, warnings as errors, `.editorconfig`, locked NuGet dependencies and exact CSV bytes through `.gitattributes`. CsvHelper 34.0.0 and template test packages restored and built on net10.0.
- Strict UTF-8 CSV through CsvHelper, explicit header aliases, canonical duplicate detection, field-count validation and sanitized fatal errors. Logical data-record numbering includes ignored empty records; multiline values remain one record. Configurable parsed-record limit defaults to 10,000.
- Ordinal trimmed-handle grouping, partial import for missing handles, first nonempty title, distinct nonempty SKUs and ordered diagnostics. Extra metadata is discarded. Whitespace-only values are treated as empty.
- Separate deduplicated gallery references and per-record explicit variant associations. F06 gallery/variant association literals and source-record/SKU rules represented in the plan without inventing gallery-to-SKU mappings.
- Selection by generated product ID; separate catalogue/selected counts; exact source deduplication with query strings/order intact; gallery ordering and variant-only ordering; blocked sources reserve indices. Local URL policy checks syntax, HTTPS/443, exact host, credentials and fragments without HTTP/DNS.
- Safe handle-derived folders with full-catalogue collision resolution, bounded SHA-256 suffixes and stable subset/reordering behavior. Extension remains null; only filename/path stems are planned.
- CLI `inspect --input` and `plan --input --output`, optional repeated `--product-id`, actual JSON output, visible partial imports and nonzero fatal error codes. Existing output files are refused. Preview identifies unselected and no-image products without printing image URLs, titles or SKUs.
- Private CSV remained byte-identical to its initial SHA-256. Hash and sanitized counts are saved locally in ignored `tests/fixtures/private/fixture-summary.json`; no private source URLs were copied into documentation. Synthetic fixtures and source/lockfiles are trackable.
- Self-review corrected empty-credential URL handling and preview visibility with subset selection, added regression tests, and split catalogue/product planning into smaller methods. SPEC and IMPLEMENTATION_PLAN were not changed.

## Verification commands/results

Executed successfully from repository root:

```powershell
dotnet restore CatalogZip.slnx --locked-mode
dotnet build CatalogZip.slnx --no-restore
dotnet test CatalogZip.slnx --no-build --no-restore --logger trx --results-directory .artifacts/test-results
dotnet format CatalogZip.slnx --verify-no-changes --no-restore
dotnet run --project tools/CatalogZip.Cli --no-build -- inspect --input tests/fixtures/private/products_export.csv
dotnet run --project tools/CatalogZip.Cli --no-build -- plan --input tests/fixtures/private/products_export.csv --output .artifacts/private-plan.json
dotnet run --project tools/CatalogZip.Cli --no-build -- plan --input tests/fixtures/synthetic/variants.csv --output .artifacts/synthetic-plan.json
```

Build: 0 warnings, 0 errors. Tests: **73 passed, 0 failed, 0 skipped**, including the real fixture and CLI process tests. Formatting: exit 0, no changes required. `dotnet list CatalogZip.slnx package --include-transitive` confirmed resolved versions. Initial sandbox network restrictions blocked CsvHelper acquisition; an approved NuGet retry succeeded, and locked restore subsequently passed.

CLI private inspection JSON and the written plan JSON were deserialized and their actual counts/paths/extensions checked: **26 records, 17 products, 18 unique gallery URLs, 0 explicit variant associations; wax 3 images in positions 1/2/3, complete snowboard 1, minimal snowboard 0 with NO_IMAGES**. `.artifacts/private-plan.json` is private and ignored. README's synthetic subset example was executed: 3 catalogue products versus 1 selected product/1 source; resulting JSON checked. Repeating an existing output path is tested to fail without changing its bytes. To repeat the manual plan commands, choose new output filenames.

Git checks: `diff --check` passed; `check-ignore` confirmed private CSV, local fixture summary and generated plans are ignored; synthetic CSV remains trackable; `check-attr text` confirmed CSV text conversion is disabled. No live image requests or download tests were performed.

| Acceptance | Executed coverage and result |
|---|---|
| F01–F03 | CsvInputTests, ExportPlanTests, ImageUrlPolicyTests: aliases, BOM, LF/CRLF, quotes/multiline, empty record indices/budget, malformed CSV, unsupported encoding, grouping, variants, ordering, queries, folders and blocked indices pass |
| F04, CLI | CliTests: all/selected counts, explicit selection flags, no-image preview, readable failures, JSON association literals/paths/extensions, output protection pass |
| A01–A04 | PrivateFixtureTests and actual CLI JSON verification pass for import/planning; A04 manifest output belongs to M3 |
| A05 | Exact planned gallery/variant associations pass, including repeated variant rows with duplicate/empty SKUs; manifest serialization remains M3 |
| A08–A09 | Shared source with distinct product paths, reserved/unsafe/long/colliding handles, collision-suffix extension, reordering/subsets and blocked indices pass for planning; ZIP entries and formula-safe CSV reports remain M3 |
| A06–A07, A10–A13 | Outside M0–M1; not implemented or claimed as verified |

## Known gaps/blockers

No current M0–M1 blocker. This remains a local prototype. DNS/destination validation, image downloads, byte/content-type detection, retries and BETA byte/selection/job limits are not implemented. Only the parsed-record input budget applies here. Plans include no-image and blocked references for preview; later enqueue/export must reject a selection with no permitted sources. No ZIP/reports, API, persistence, sessions, frontend or infrastructure exist. Source-policy acceptance does not establish link availability or valid image contents. Plans contain private catalogue data/full URLs and must be kept private.

## Next concrete action

Stop after M1. The next separately assigned task is M2: safe streaming downloader with connection-time destination restrictions, bounded retries/bytes and deterministic controlled-transport tests, reusing the existing URL policy and reserved plan indices.
