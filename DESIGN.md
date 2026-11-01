---
name: Framepack
description: A calm, precise visual system for clearly organized image exports.
colors:
    canvas: "#f5f5f7"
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
    tree: "#f8f9fb"
    fine-border: "#eceef2"
    notice-background: "#edf4ff"
    error-background: "#fff3f3"
typography:
    display:
        fontFamily: '"Inter Variable", Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Arial, sans-serif'
        fontSize: "clamp(2.5rem, 4.6vw, 4rem)"
        fontWeight: 600
        lineHeight: 1.08
        letterSpacing: "-0.035em"
    headline:
        fontSize: "clamp(2rem, 3.5vw, 2.5rem)"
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
        fontSize: "1rem"
        fontWeight: 400
        lineHeight: 1.6
    label:
        fontSize: "0.9375rem"
        fontWeight: 500
        lineHeight: 1.5
    small:
        fontSize: "0.875rem"
        fontWeight: 400
        lineHeight: 1.6
    mono:
        fontFamily: "ui-monospace, SFMono-Regular, Menlo, Consolas, monospace"
        fontSize: "0.8125rem"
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
    button-primary-hover:
        backgroundColor: "{colors.blue-hover}"
    button-secondary:
        backgroundColor: "{colors.surface}"
        textColor: "{colors.ink}"
        typography: "{typography.label}"
        rounded: "{rounded.control}"
        padding: "10px 20px"
    button-secondary-hover:
        backgroundColor: "{colors.neutral-hover}"
    button-danger:
        backgroundColor: "{colors.error}"
        textColor: "{colors.surface}"
        typography: "{typography.label}"
        rounded: "{rounded.control}"
        padding: "10px 20px"
    text-button:
        textColor: "{colors.blue}"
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

A calm, precise system makes the export mechanism visible through a light archive, clear hierarchy and restrained blue actions. White framed surfaces sit on a cool neutral canvas; graphite text and fine borders carry most of the structure.

The authority is the explicit M5 refinement brief, informed by the existing light Stitch world and verified in the browser. The archive remains light; the landing now leads with illustrative product photography rather than a technical tree. Preserve the established identity when extending it. Route composition and visitor modes live in the surface briefs rather than becoming product-wide requirements.

**Key Characteristics:**

- Cool neutral canvas and white surfaces.
- Controlled blue for actions, focus and active state.
- Self-hosted Inter Variable with quiet monospace for technical content.
- Fine borders, soft archive elevation and visibly labelled examples.
- Responsive reflow with native controls and visible keyboard focus.

## Colors

Graphite neutrals pair with one action accent. Frontmatter preserves source CSS color values; the sidecar's generated tonal ramps are panel aids, not additional shipped palette tokens.

### Primary

**Action Blue** (`blue`) marks primary buttons, links, folder icons, focus and current progress. **Pressed-depth Blue** (`blue-hover`) is its hover state.

### Neutral

**Cool Canvas** (`canvas`) is the page ground. **White Surface** (`surface`) forms header, footer, panels, controls and archive frame. **Graphite Ink** (`ink`) carries headings and primary text; **Secondary Graphite** (`muted`) carries supporting prose, metadata and inactive navigation.

**Fine Border** (`border`) defines surfaces and controls; **Subtle Divider** (`fine-border`) separates tree and product rows. **Neutral Hover** (`neutral-hover`) fills secondary-button hover. **Tree Paper** (`tree`) keeps technical examples light.

### Named Rules

**The State Color Rule.** Use success, warning and error colors for their corresponding outcomes, accompanied by readable text or iconography. Informational and error backgrounds support notices; color alone never explains the state.

The archive's three small red, amber and green window dots are decorative, not export-status indicators. Preserve their source styles within the archive rather than expanding them into an action palette.

## Typography

**Display and Body Font:** Inter Variable, self-hosted through `@fontsource-variable/inter` in `web/src/main.tsx`, with the frontmatter's sans-serif fallbacks.

**Label/Mono Font:** the native monospace stack for file paths, catalogue handles, report filenames and codes.

Inter provides one consistent voice from headings to controls. Headings balance line breaks and use moderately tight tracking; body copy uses open leading. There is no imposed modular scale: the roles are extracted from the implementation.

### Hierarchy

- **Display:** fluid hero heading; mobile override `clamp(2.5rem, 7vw, 3.25rem)`.
- **Headline:** fluid application heading, with semibold weight and balanced wrapping.
- **Section / Title:** section headings and compact subheadings. Help section headings use `1.5rem`; upload and empty-state headings use `1.25rem`.
- **Lead / Body:** introductory and continuous reading. Lead falls to body size on narrow screens. Help article measure is at most `70ch`.
- **Label / Small:** primary button labels use 15px; supporting text and product handles use 14px. Product titles use 16px. Archive photo captions and paths have compact secondary roles; detailed example paths use 14px. Disclosure headers use 15–16px.

**The Technical Mono Rule.** Use monospace to clarify technical strings; keep navigation, prose and ordinary control labels in Inter.

## Layout

The reused spacing rhythm is recorded in frontmatter. Container maxima are `1200px` for general pages, `1160px` for review, `720px` for upload and `760px` for jobs/results. General containers leave at least `32px` on each side on wide screens and `20px` on narrow screens. Review has ten products per page. Its action row stays in normal flow above the list; no sticky element covers rows or keyboard focus.

At `1000px`, gaps reduce and the toolbar wraps. At `760px`, major columns stack, export progress gets its own header row, search gets a full row and product rows become stacked content. Long titles, handles and diagnostics wrap. Footer and review actions remain in document flow.

**The Reflow Rule.** Preserve readable content and operable controls by stacking at narrow widths. Do not scale down the desktop table or float actions over its content.

## Elevation & Depth

White-on-canvas tonal separation and fine borders provide most depth. Archive and confirmation dialog share a restrained downward shadow; the nested review archive removes it. The current progress step gets a smaller lift. Ordinary panels remain flat.

### Shadow Vocabulary

- **Archive / Dialog:** `0 4px 8px rgb(29 29 31 / 3%), 0 18px 28px rgb(29 29 31 / 6%)`.
- **Current Step:** `0 1px 3px #00000010`.
- **Modal Backdrop:** `rgb(25 32 46 / 30%)`.

**The Flat Panel Rule.** Use borders for ordinary panels. Reserve the shared ambient shadow for archive and modal, with the existing small step-state exception.

## Shapes

Surface and control radii are the principal corner language. Tags use the smaller radius; native checkboxes retain browser geometry. Circular step indicators, outcome icons and decorative archive dots are deliberate exceptions. Progress navigation uses a `30px` outer radius and `24px` current-step radius.

Borders are predominantly one pixel. Lucide SVG strokes use `1.75`, with recurring icon sizes approximately `14–20px`. Decorative icons and archive dots do not replace labels.

## Components

### Buttons

Primary actions are blue with white text; secondary actions are white and bordered; destructive confirmation uses the error color. Standard controls have `48px` minimum height; compact buttons have `44px` minimum height and `8px 14px` padding. Checkboxes are 20px inside labelled hit areas.

Primary hover deepens blue; secondary hover changes its neutral fill; disabled buttons reduce opacity to `0.55`. Destructive buttons retain their red hover fill. Unfilled blue text buttons underline on hover.

### Inputs / Fields

Search wraps a transparent native input in a subtly tinted bordered field with an inline SVG. It uses control corners and `12px` horizontal inset. Its focus-within outline is `2px` blue with `2px` offset. Other controls use a `3px` focus-visible outline with `4px` offset. Native checkboxes support the mixed state and sit within labelled rows.

### Cards / Containers

White panels use surface corners and fine borders without default elevation. Padding is contextual: review summaries and toolbar use approximately `16–20px`; job cards use `32px`, reducing to `24px 20px` on narrow screens.

### Navigation

The white header places the wordmark opposite quiet links and a primary action where applicable. Export progress is an ordered four-step list: current step has a white inset capsule and blue text; completed steps use SVG checks. The footer repeats the quiet white surface and border.

### Tags and Notices

Tags are compact bordered canvas labels. EXAMPLE identifies illustrative archive content; it is not a page eyebrow. Information and error notices pair text with an SVG information icon and matching soft fill. Long messages wrap.

### Signature Archive

The landing's white framed ZIP example has a compact title bar, three decorative dots, an EXAMPLE tag and three locally served product photos connected to folder labels. A shared disclosure holds the compact example tree as secondary information. Folder icons are blue; files are neutral. Review uses one compact tree directly in its disclosure, without another card or merchant-specific example names. Actual results expose their archive image count and guaranteed report categories, with source counters in details. Never imply an exact output plan the API does not expose.

### Disclosures

Use the shared native details/summary component for FAQ, upload explanations, catalogue/selection notes, example structure and export details. The entire 15–16px header is interactive, with an aligned chevron, optional count, separator, predictable inset and visible focus. Enter/Space retain native behavior. Secondary data stays folded by default.

### Focus, Motion and Confirmation

Color transitions last `0.15s`; loading uses a `1.2s` linear spinner. Reduced-motion preference removes animation and transitions and disables smooth scrolling. Native confirmation dialogs use the surface corners, shared shadow, dimmed backdrop and explicit keep/delete actions.

## Do's and Don'ts

### Do:

- **Do** preserve the light white-framed archive with three decorative dots.
- **Do** use blue consistently for primary action, links, focus and active progress.
- **Do** wrap long content and use monospace selectively for technical strings.
- **Do** show visible keyboard focus and preserve reduced-motion behavior.
- **Do** distinguish illustrative archive content from live catalogue data.

### Don't:

- **Don't** replace the pinned light tree with a dark panel.
- **Don't** introduce decorative gradients or an unrelated accent palette.
- **Don't** turn EXAMPLE tags into a general page-eyebrow pattern.
- **Don't** shrink a desktop product table to fit a narrow screen.
- **Don't** add fabricated counts, timings or claims as visual proof.
