import { test, expect } from "@playwright/test";
import { mkdir, writeFile } from "node:fs/promises";
import { job, mockApi, preview } from "./fixtures";

const phase = process.env.FRAMEPACK_CAPTURE_PHASE ?? "after";
const output = `../.artifacts/m5-refinement/${phase}`;
for (const [width, height] of [
    [390, 844],
    [1366, 768],
    [1440, 900],
    [1920, 1080],
]) {
    test(`refinement ${phase} at ${width}x${height}`, async ({ page }) => {
        await mkdir(output, { recursive: true });
        await page.setViewportSize({ width, height });
        await page.emulateMedia({ reducedMotion: "reduce" });
        const state = await mockApi(page);
        const measurements: Record<string, unknown> = {};
        async function capture(name: string) {
            await page.evaluate(async () => {
                await document.fonts.ready;
                (document.activeElement as HTMLElement | null)?.blur();
                window.scrollTo({ top: 0, behavior: "instant" });
            });
            measurements[name] = await page.evaluate(() => {
                const sample = (selector: string) => {
                    const element = document.querySelector(selector);
                    if (!element) return null;
                    const style = getComputedStyle(element),
                        box = element.getBoundingClientRect();
                    return {
                        fontSize: style.fontSize,
                        lineHeight: style.lineHeight,
                        color: style.color,
                        width: box.width,
                        height: box.height,
                        zoom: style.zoom,
                        transform: style.transform,
                    };
                };
                return {
                    viewport: {
                        width: innerWidth,
                        height: innerHeight,
                        visualScale: visualViewport?.scale,
                    },
                    root: sample("html"),
                    body: sample("body"),
                    container: sample(
                        "main > .container, main > .narrow, .hero",
                    ),
                    heading: sample("h1"),
                    row: sample(".product-content strong"),
                    support: sample(".product-content code"),
                    button: sample("main .button.primary"),
                    overflow: document.documentElement.scrollWidth > innerWidth,
                    fontReady: document.fonts.check('16px "Inter Variable"'),
                };
            });
            expect((measurements[name] as { overflow: boolean }).overflow).toBe(
                false,
            );
            await page.screenshot({
                path: `${output}/${name}-${width}.png`,
                fullPage: true,
            });
        }
        await page.goto("/");
        await capture("landing");
        await page.goto("/export");
        await capture("upload");
        await page.goto("/imports/import-1");
        await expect(
            page.getByRole("heading", { name: "Choose products" }),
        ).toBeVisible();
        await capture("review");
        await page
            .locator("details")
            .filter({ hasText: /catalogue notes|Catalogue notes/ })
            .first()
            .locator("summary")
            .click();
        await page
            .getByText(/Preview folder structure|Example folder structure/)
            .first()
            .click();
        await capture("review-details");
        state.job = {
            ...job("completed"),
            summary: { ...job().summary!, archiveImageCount: 8 },
        };
        await page.goto("/exports/job-1");
        await expect(
            page.getByRole("button", { name: "Download ZIP" }),
        ).toBeVisible();
        await capture("success");
        state.job = {
            ...job("completed_with_errors"),
            succeeded: 1,
            failed: 1,
            summary: {
                ...job().summary!,
                archiveImageCount: 3,
                sourceErrorCounts: { HTTP_ERROR: 1 },
            },
        };
        await page.reload();
        await expect(
            page.getByRole("button", { name: "Download ZIP" }),
        ).toBeVisible();
        await page
            .getByText("View error details", { exact: true })
            .or(page.getByText("Export details", { exact: true }))
            .first()
            .click();
        await capture("partial");
        await writeFile(
            `${output}/computed-${width}.json`,
            JSON.stringify(measurements, null, 2),
        );
        expect(state.preview.counts).toEqual(preview.counts);
    });
}
