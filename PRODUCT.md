# Framepack

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users and purpose

Framepack helps Shopify merchants and people working on their catalogues turn a product CSV into a ZIP of organized image folders. Success means choosing the required products, understanding missing images and downloading the available result. Product behavior is defined in `docs/SPEC.md`; this record is context, not another functional specification.

## Operating context

Anonymous browser sessions, no Shopify login or app installation. React/TypeScript/Vite uses the existing .NET API and Core parser, planner, downloader and archive writer over HTTPS and same origin. Landing explains, the export flow operates, Help supports reading.

## Capabilities and constraints

Upload, product selection, search, pagination, asynchronous export, cancellation, partial results, temporary download and deletion. The approved redesign adds bounded, owned import thumbnails and previews from actual completed archives. Browser images always use authenticated API routes; source URLs never become browser image sources. Backend data determines counts, paths, extensions, progress and availability. No payments, accounts, new export formats, deployment or invented claims.

## Brand commitments

Framepack is the UI brand; CatalogZip code identifiers remain. Calm, clear, precise language. A light archive window with three decorative dots presents folders and files only. Galleries live outside it. Neutral light surfaces, graphite text and controlled blue actions are explicitly pinned by the user. Design and verification happen directly in code, without new mockups.

## Evidence on hand

Synthetic test catalogues, local Stitch references, working API and browser captures. No testimonials, certification, performance guarantees or legal documents are supplied.

## Product principles

- Make the task and its output understandable before technical details.
- Show real server outcomes, including useful partial success.
- Keep resource ownership and temporary availability consistent across downloads and previews.
- Support keyboard use, small screens, long names and reduced motion.

## Open decisions

Public hosting and independent acceptance remain outside this task. No unconfirmed product claims are introduced.
