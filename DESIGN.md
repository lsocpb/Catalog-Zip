---
name: Framepack
description: A calm, precise visual system for clearly organized image exports.
colors:
    canvas: "#fafaf8"
    surface: "#fff"
    ink: "#1d1d1f"
    muted: "#646464"
    blue: "#0069df"
    blue-hover: "#0059bf"
    border: "#dfe2e9"
    success: "#21684b"
    warning: "#80520b"
    error: "#a42c32"
    neutral-hover: "#eef0f4"
    tree: "#fafbf9"
    fine-border: "#eceef2"
    notice-background: "#edf4ff"
    error-background: "#fff3f3"
typography:
    display:
        fontFamily: '"Inter Variable", Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Arial, sans-serif'
        fontSize: "clamp(2.75rem, 4.5vw, 4rem)"
        fontWeight: 600
        lineHeight: 1.07
        letterSpacing: "-0.035em"
    headline:
        fontSize: "clamp(2rem, 3vw, 2.5rem)"
        fontWeight: 600
        lineHeight: 1.18
        letterSpacing: "-0.025em"
    section:
        fontSize: "1.75rem"
        fontWeight: 600
        lineHeight: 1.18
        letterSpacing: "-0.025em"
    title:
        fontSize: "1.0625rem"
        fontWeight: 600
        lineHeight: 1.18
        letterSpacing: "-0.01em"
    lead:
        fontSize: "1.125rem"
        fontWeight: 400
        lineHeight: 1.6
    body:
        fontFamily: '"Inter Variable", Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Arial, sans-serif'
        fontSize: "1.0625rem"
        fontWeight: 400
        lineHeight: 1.6
    label:
        fontSize: "1rem"
        fontWeight: 500
        lineHeight: 1.5
    small:
        fontSize: "0.875rem"
        fontWeight: 400
        lineHeight: 1.6
    mono:
        fontFamily: "ui-monospace, SFMono-Regular, Menlo, Consolas, monospace"
        fontSize: "0.875rem"
        lineHeight: 1.6
rounded:
    tag: "4px"
    control: "8px"
    surface: "16px"
spacing:
    space-1: "4px"
    space-2: "8px"
    space-3: "12px"
    space-4: "16px"
    space-6: "24px"
    space-8: "32px"
    space-12: "48px"
    space-16: "64px"
    space-20: "80px"
components:
    button-primary:
        backgroundColor: "{colors.blue}"
        textColor: "{colors.surface}"
        typography: "{typography.label}"
        rounded: "{rounded.control}"
        padding: "10px 20px"
        height: "48px"
    button-primary-hover:
        backgroundColor: "{colors.blue-hover}"
    button-secondary:
        backgroundColor: "{colors.surface}"
        textColor: "{colors.ink}"
        typography: "{typography.label}"
        rounded: "{rounded.control}"
        padding: "10px 20px"
        height: "48px"
    button-secondary-hover:
        backgroundColor: "{colors.neutral-hover}"
    button-danger:
        backgroundColor: "{colors.error}"
        textColor: "{colors.surface}"
        typography: "{typography.label}"
        rounded: "{rounded.control}"
        padding: "10px 20px"
        height: "48px"
    text-button:
        textColor: "{colors.blue}"
        typography: "{typography.small}"
        padding: "10px 0"
    panel:
        backgroundColor: "{colors.surface}"
        rounded: "{rounded.surface}"
    tag:
        backgroundColor: "{colors.canvas}"
        textColor: "{colors.muted}"
        rounded: "{rounded.tag}"
        padding: "2px 6px"
    archive:
        backgroundColor: "{colors.surface}"
        rounded: "{rounded.surface}"
        padding: "0"
---

# Design System: Framepack

## Overview

**Creative North Star: "Product folders. Traceable files."**

A calm, precise system makes the export mechanism visible through a light archive, clear hierarchy and restrained blue actions. White framed surfaces sit on an almost-white neutral canvas; graphite text, fine borders and whitespace carry most of the structure.

The folder and archive frame form the recurring identity. An archive window contains folders, file names and reports; product images appear in catalogue thumbnails and a separate result gallery. The landing demonstrates a CSV becoming organized files through a short, once-only animation. Preserve Inter, the light graphite-gray-blue palette and the three decorative archive dots when extending the system.

This record extracts the shipped cascade in `web/src/styles.css` followed by `web/src/redesign.css`, and the shared React components. Product semantics and preview contracts belong to [SPEC](docs/SPEC.md) and [API](docs/API.md); this file defines their visual expression. Route modes and composition remain in surface briefs.

**Key Characteristics:**

- Almost-white neutral canvas and white surfaces.
- Controlled blue for actions, focus and active state.
- Self-hosted Inter Variable with quiet monospace for technical content.
- Fine borders, soft archive elevation and visibly labelled examples.
- Real product previews outside folder-and-file archive windows.
- Responsive reflow with native controls and visible keyboard focus.

## Colors

Graphite neutrals pair with one action accent. Frontmatter preserves source CSS color values; the sidecar's generated tonal ramps are panel aids, not additional shipped palette tokens.

### Primary

**Action Blue** (`blue`) marks primary buttons, links, folder icons, focus and current progress. **Pressed-depth Blue** (`blue-hover`) is its hover state.

### Neutral

**Neutral Canvas** (`canvas`) is the page ground. **White Surface** (`surface`) forms header, footer, panels, controls and archive frame. **Graphite Ink** (`ink`) carries headings and primary text; **Secondary Graphite** (`muted`) carries supporting prose, metadata and inactive navigation.

**Fine Border** (`border`) defines surfaces and controls; **Subtle Divider** (`fine-border`) separates product rows. **Neutral Hover** (`neutral-hover`) fills secondary-button hover. **Tree Paper** (`tree`) keeps example and actual archive trees light. Selected product rows receive a pale blue tint. Preview placeholders and image tiles use quiet neutral fills taken from their component styles.

### Named Rules

**The State Color Rule.** Use success, warning and error colors for their corresponding outcomes, accompanied by readable text or iconography. Informational and error backgrounds support notices; color alone never explains the state.

The archive's three small red, amber and green window dots are decorative, not export-status indicators. Preserve their source styles within the archive rather than expanding them into an action palette.

## Typography

**Display and Body Font:** Inter Variable, self-hosted through `@fontsource-variable/inter` in `web/src/main.tsx`, with the frontmatter's sans-serif fallbacks.

**Label/Mono Font:** the native monospace stack for file paths, catalogue handles, report filenames and codes.

Inter provides one consistent voice from headings to controls. Headings balance line breaks and use moderately tight tracking; body copy uses open leading. There is no imposed modular scale: the roles are extracted from the implementation.

### Hierarchy

- **Display:** fluid hero heading, reaching 64px on wide screens; mobile override `clamp(2.75rem, 8vw, 3.5rem)` reaches 44px at the 390px viewport. Its second phrase is muted graphite.
- **Headline:** fluid application heading (32–40px), semibold with balanced wrapping.
- **Section / Title:** section headings use 28px; Help and actual-result section headings use 24px; workflow titles use 19px; upload drop-zone headings use 22px. Compact subheadings follow the frontmatter title role.
- **Lead / Body:** root size stays 16px; body is 17px with 1.6 leading. Hero lead is 18px with 1.65 leading, becoming 17px on narrow screens. Help article measure is at most `70ch`.
- **Label / Small:** standard button labels use 16px with 500 weight; meaningful support, handles, error text and image captions use 14px. Product titles use 16px with 550 weight. Review's mobile primary button uses 15px. Secondary illustrative captions may use 12–13px; EXAMPLE remains a compact 10px label.
- **Mono:** file names and archive paths use 14px in the main trees and result gallery. The narrow landing demonstration uses 12px paths; generic inline technical strings retain the base 13px style. Product handles use Inter for continuity with their titles.

**The Technical Mono Rule.** Use monospace to clarify technical strings; keep navigation, prose and ordinary control labels in Inter.

## Layout

The reused spacing rhythm is recorded in frontmatter. Container maxima are `1200px` for landing/general pages, `1160px` for review, `740px` for upload and `1120px` for completed results. Processing jobs retain a focused `760px` maximum; result introduction and download block use `720px`. General containers leave at least `32px` on each side on wide screens and `20px` on narrow screens. Upload's narrow wrapper uses `24px` wide-screen side clearance.

Review reserves the action bar in the DOM before the product list. It sticks `12px` from the viewport top (`8px` on mobile), with an opaque white background, border and restrained shadow. Its minimum height is `82px`; interactive review elements have `scroll-margin-block: 160px 24px` to protect keyboard focus. The mobile bar keeps the selection count and primary action on one row; the file-replacement action remains above it.

At `1000px`, gaps reduce, the review toolbar wraps and result galleries change from three to two columns. At `760px`, major columns stack, export progress gets its own header row, search gets a full row and product rows stack image counts beneath the product label. The result tree sits above a two-column gallery. Long titles, handles, paths and diagnostics wrap; the tree scrolls internally with a `480px` maximum height (`380px` on mobile). Footer content remains in document flow.

**The Reflow Rule.** Preserve readable content and operable controls by stacking at narrow widths. Keep the sticky review bar in its reserved position above the list and preserve focus scroll clearance.

## Elevation & Depth

White-on-canvas tonal separation and fine borders provide most depth. Archive and confirmation dialog share a restrained downward shadow. The sticky review bar receives a distinct shallow lift to distinguish it while scrolling; the current progress step gets a smaller lift. Ordinary panels remain flat, and result content sits directly on the canvas.

### Shadow Vocabulary

- **Archive / Dialog:** `0 4px 8px rgb(29 29 31 / 3%), 0 18px 28px rgb(29 29 31 / 6%)`.
- **Current Step:** `0 1px 3px #00000010`.
- **Sticky Review Bar:** `0 6px 24px rgb(29 29 31 / 8%)`.
- **Modal Backdrop:** `rgb(25 32 46 / 30%)`.

**The Flat Panel Rule.** Use borders for ordinary panels. Reserve elevation for archive, confirmation dialog, sticky review bar and the current progress step.

## Shapes

Surface and control radii are the principal corner language. Tags use the smaller radius; native checkboxes retain browser geometry. The product list uses `12px`, sticky bar `10px`, CSV ticket `9px`, and logo/thumbnail `7px` corners. Circular step indicators, outcome icons and decorative archive dots are deliberate exceptions. Progress navigation uses a `30px` outer radius and `24px` current-step radius.

Borders are predominantly one pixel. Lucide SVG strokes use `1.75`, with recurring icon sizes approximately `14–20px`. Decorative icons and archive dots do not replace labels.

## Components

### Buttons

Primary actions are blue with white text; secondary actions are white and bordered; destructive confirmation uses the error color. Standard controls have `48px` minimum height; compact buttons have `44px` minimum height and `8px 14px` padding. Checkboxes are 20px inside labelled hit areas.

Primary hover deepens blue; secondary hover changes its neutral fill; disabled buttons reduce opacity to `0.55`. Destructive buttons retain their red hover fill. Unfilled blue text buttons underline on hover.

### Inputs / Fields

Search wraps a transparent native input in a subtly tinted bordered field with an inline SVG. It uses control corners, a `48px` minimum height and `12px` horizontal inset; its native input is 15px. Its focus-within outline is `2px` blue with `2px` offset. Other controls use a `3px` focus-visible outline with `4px` offset. Native checkboxes support the mixed state and sit within labelled rows.

The upload drop zone is a large white bordered panel. Hover and focus-within turn its border blue and lightly tint the surface; dragging adds the dashed blue border and inset stroke. Support below it is an explicit centered grid: sample action, help link, guidance and a secondary limits/privacy disclosure.

### Cards / Containers

White panels use surface corners and fine borders without default elevation. Padding is contextual: the review toolbar uses `20px 24px`, product rows `18px 24px`, and processing-job cards `32px`; narrow layouts reduce toolbar/row insets to `16px` and job padding to `24px 20px`. Import summaries, landing mapping and completed-result containers use whitespace and separators instead of nested cards.

### Navigation

The white header places the wordmark opposite quiet links and a primary action where applicable. Export progress is an ordered four-step list: current step has a white inset capsule and blue text; completed steps use SVG checks. The footer repeats the quiet white surface and border.

### Tags and Notices

Tags are compact bordered canvas labels. EXAMPLE identifies illustrative archive content; it is not a page eyebrow. Information and error notices pair text with an SVG information icon and matching soft fill. Long messages wrap.

### Signature Archive

The white framed ZIP window has a compact title bar and three decorative dots. Its contents are folders, file names and reports; folder icons are blue and file icons neutral. The landing labels its demonstration EXAMPLE, places a separate CSV ticket above it and ends the frame with a quiet ready line. Review uses one compact example tree directly in its disclosure, without another card or merchant-specific names.

Completed results use a compact heading and download row. The real folder/file tree occupies about 35% of the preview on desktop; its sibling gallery occupies the remainder and comes first on mobile. Folder chevrons expand file lists separately from folder-name filters. Actual names and counts come from the contents service. See SPEC and API for ownership, availability and failure semantics.

### Product Previews and Result Gallery

Review rows combine a native checkbox, owned representative thumbnail, title, quieter handle and image count. The thumbnail reserves `64px × 72px` (`48px × 60px` on mobile), with `object-fit: contain`, a neutral background and a stable icon placeholder when unavailable. Selected rows use a pale blue fill. Long content wraps without shifting the checkbox or image.

The actual-result gallery uses square contained images without cropping or enlarging small source images, quiet neutral backgrounds, 8px corners and separate product/file captions. Product names are limited to two lines and filenames to one; an accessible image dialog reveals complete names and a contained image. It shows three columns on wide screens and two at the compact breakpoints. Pagination shows the current filtered range. Both contexts use the shared lazy image component and same-origin owned API image paths; browser sources never come from catalogue URLs.

### Disclosures

Use the shared native details/summary component for FAQ, upload explanations, catalogue/selection notes, example structure and export details. The entire 15–16px header is interactive, with an aligned chevron, optional count, separator, predictable inset and visible focus. Enter/Space retain native behavior. Secondary data stays folded by default.

### Focus, Motion and Confirmation

Button color transitions last `0.15s`; upload hover/drag transitions use `0.18s`; disclosure chevrons use `0.16s ease-out`. Loading uses a `1.2s` linear spinner. The landing runs its CSV ticket (`0.5s`), folder reveals (`0.55s`), file arrivals (`0.6s`) and ready line (`0.5s` after a `1s` delay) once. Ticket, folder and file motion use `cubic-bezier(0.16, 1, 0.3, 1)`; there is no repeating decorative loop. Reduced-motion preference removes animation and transitions and disables smooth scrolling, leaving the full demonstration visible. Native confirmation dialogs use the surface corners, shared shadow, dimmed backdrop and explicit keep/delete actions.

## Do's and Don'ts

### Do:

- **Do** preserve the light white-framed archive with three decorative dots.
- **Do** use blue consistently for primary action, links, focus and active progress.
- **Do** wrap long content and use monospace selectively for technical strings.
- **Do** show visible keyboard focus and preserve reduced-motion behavior.
- **Do** distinguish illustrative archive content from live catalogue data.
- **Do** keep product images outside archive windows, in owned thumbnails or the actual-result gallery.
- **Do** reserve the sticky review action bar before the list and preserve keyboard focus clearance.

### Don't:

- **Don't** replace the pinned light tree with a dark panel.
- **Don't** introduce decorative gradients or an unrelated accent palette.
- **Don't** turn EXAMPLE tags into a general page-eyebrow pattern.
- **Don't** shrink a desktop product table to fit a narrow screen.
- **Don't** add fabricated counts, timings or claims as visual proof.
- **Don't** use catalogue source URLs as browser image sources or replace actual archive entries with a fabricated plan.
