# Owned previews from bounded source fetches and existing archives

## Context

The approved M5 redesign intentionally replaces the earlier no-image-fetch preview rule. Product selection needs representative images; results need actual paths and image bytes. Core already owns safe downloading, planning and ZIP output. Security, ownership, cleanup and finite local resources must apply equally to previews.

## Decision

Import thumbnails use one policy-allowed representative source from Core's plan via a session-owned product-ID route. Reuse ImageDownloader/SafeHttpClient, one attempt, explicit byte/time/rate/concurrency limits and a process-local positive/negative cache. Reserve temporary disk bytes through Lifecycle admission. No decoder/resizer or new dependency: validated original bytes are served within the smaller preview limit. Cache is ephemeral and cleared on deletion/expiry/cleanup/restart.

Completed metadata inspects the actual ZIP central directory under an existing download lease, matching entries to the retained plan. Opaque image IDs resolve only to actual planned image entries. Stream one ZIP entry under bounded read slots; do not extract, retain additional copies or fetch sources again. No paths or URLs are accepted from clients. Same cookie, ownership, expiry, delete and no-store rules apply on every request.

Persist only the safe upload basename with an additive transactional SQLite schema-1→2 migration. Existing normalized catalogues and queued jobs remain usable. No Core/CLI semantics change. API.md records exact bounds.

## Consequences

Preview can fail independently (including oversized image, exhausted cache or rate limit) while export remains available. No server image decode guarantee is added; images render using the browser decoder. The memory cache does not evict/refetch during an import and rates reset with process restart. Archive metadata costs a bounded central-directory read per request; two readers cap concurrent cost. Already leased reads may finish after deletion while new access is denied. No persistent storage multiplier or image conversion library/license is introduced.
