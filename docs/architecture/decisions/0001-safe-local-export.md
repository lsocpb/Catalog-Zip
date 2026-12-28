# Safe local download and archive boundaries

Date: 2026-10-31. Scope: M2–M3, local CLI only.

## Context

Checking DNS separately from HttpClient resolution allows rebinding. An injected response handler alone cannot demonstrate the connection policy. The existing planner already owns URL identity, paths, ordering and associations. Review R001/R002 identifies export diagnostic scope and source identity needs.

## Decision

Use SocketsHttpHandler.ConnectCallback to resolve the exact allowed hostname, reject the complete DNS result if any address is prohibited, and pass vetted IPAddress objects to a socket connector using IPEndPoint. The request URI and TLS hostname remain unchanged; default certificate validation stays enabled. Disable proxy, redirects, cookies, automatic decompression and ambient credentials. Force HTTP/1.1 so this TCP callback cannot be bypassed by another protocol. Conservatively block special-purpose IPv4 ranges and allow only ordinary IPv6 global unicast outside special-purpose ranges; classify mapped addresses by embedded IPv4 and reject scoped/transition addresses. Revalidate at each new connection; pooling reuses an already vetted connected socket.

Keep resolver and address connector internal injectable boundaries. Tests additionally use a test-only dialer to route an allowed public address to a local TLS server, leaving the production allowlist and TLS policy unchanged. Test SNI and rejection of an untrusted certificate through the actual handler. The production socket connector is also used in that local test.

One ExportContext owns the deadline, linked cancellation, response-body read accounting and safe source counters. Bounded parallel downloads preserve planner source order in results. Charge every application response stream read, including failed attempts; reject status and media type at headers without reading the body, and disable handler response draining. Transport buffering is not counted. Delete each unsuccessful attempt before retrying. Signature checks intentionally stop short of image decoding. The bounded CSV is read asynchronously into memory before using the existing synchronous parser; image and ZIP payloads stream to disk.

Archive reports project existing associations and filter diagnostics to selected product IDs plus global import diagnostics, without changing accepted planning semantics. Optional source URL metadata disambiguates diagnostics; the inspect projection explicitly excludes it. CSV formula protection prefixes dangerous cells with an apostrophe, including existing apostrophe prefixes for reversible recovery.

Write the ZIP to a uniquely named sibling file and publish with same-directory rename only after closure. Explicit overwrite is required; failure or cancellation leaves the previous target. Account for each product/source copy in the archive byte budget. Use .NET 10 async ZIP APIs, with a nonseekable adapter buffering at most 64 KiB of synchronous metadata writes and flushing them asynchronously. Runtime 10.0.5 still closes entry streams synchronously: OpenAsync alone does not avoid those writes. The adapter never buffers the complete image or ZIP, fails closed if its metadata buffer overflows, and applies job cancellation even to archive finalization calls without a token.

## Consequences and verification

Report expansion has a separate configurable 20 MiB uncompressed UTF-8 limit across manifest, errors and README. This is an additional local resource guard, not a change to SPEC's image-byte budget: one long title repeated by thousands of variant associations can otherwise create huge reports from an input below 5 MiB. Exceeding it fails with LIMIT_EXCEEDED and removes the unfinished ZIP; a regression test exercises that amplification with small limits.

No extra packages or platforms. The production policy is intentionally conservative and can reject otherwise routable special-purpose addresses. A fixed CDN allowlist is not broadened for tests or problematic files. Cleanup failures retain primary error codes and are separately visible. Temporary directories use the current user's temporary directory (owner-only on Unix); a local user must keep their output and temp locations private. Abrupt termination recovery, web ownership, persistent disk quotas and public beta infrastructure are M4+.

Offline tests cover rebinding/mixed DNS answers, direct address selection, real TLS rejection/SNI, byte budgets, time/retry boundaries, CSV associations and injection, archive duplication, publication races and interrupted packaging. Windows sandbox Schannel can fail with 0x8009030E before handshake; the local TLS test is run in an approved normal user process, without relaxing TLS checks.

References: [ConnectCallback](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler.connectcallback?view=net-10.0), [IANA IPv4](https://www.iana.org/assignments/iana-ipv4-special-registry), [IANA IPv6](https://www.iana.org/assignments/iana-ipv6-special-registry), [temporary-directory permissions](https://learn.microsoft.com/en-us/dotnet/api/system.io.directory.createtempsubdirectory?view=net-10.0), [.NET 10 ZIP source](https://github.com/dotnet/runtime/blob/v10.0.5/src/libraries/System.IO.Compression/src/System/IO/Compression/ZipCustomStreams.cs).
