import { test, expect } from "@playwright/test";
import { mkdir } from "node:fs/promises";
import { importFile, job, mockApi } from "./fixtures";

const out = "../.artifacts/m5/screenshots";
for (const [width, height] of [
    [390, 844],
    [768, 1024],
    [1366, 768],
    [1440, 900],
]) {
    test(`rendered views at ${width} × ${height}`, async ({ page }) => {
        await mkdir(out, { recursive: true });
        await page.setViewportSize({ width, height });
        await page.emulateMedia({ reducedMotion: "reduce" });
        const state = await mockApi(page);
        async function capture(name: string, fullPage = true) {
            if (fullPage)
                await page.evaluate(() => {
                    (document.activeElement as HTMLElement | null)?.blur();
                    window.scrollTo({ top: 0, behavior: "instant" });
                });
            await page.screenshot({
                path: `${out}/${name}-${width}.png`,
                fullPage,
            });
        }
        for (const [name, path] of [
            ["landing", "/"],
            ["upload", "/export"],
            ["help", "/help"],
        ]) {
            await page.goto(path);
            await page.evaluate(() => document.fonts.ready);
            expect(
                await page.evaluate(
                    () => document.documentElement.scrollWidth <= innerWidth,
                ),
            ).toBe(true);
            await capture(name);
        }
        await page.goto("/export");
        await importFile(page);
        await expect(
            page.getByRole("heading", { name: "Choose products" }),
        ).toBeVisible();
        await page
            .getByText("Preview folder structure", { exact: false })
            .click();
        await capture("review");
        state.job = {
            ...job("downloading"),
            processed: 1,
            succeeded: 1,
            summary: null,
        };
        await page.goto("/exports/job-1");
        await expect(
            page.getByRole("button", { name: "Cancel export", exact: true }),
        ).toBeVisible();
        await capture("progress");
        state.job = {
            ...job("completed_with_errors"),
            succeeded: 1,
            failed: 1,
            summary: {
                ...job().summary!,
                archiveImageCount: 1,
                sourceErrorCounts: { HTTP_ERROR: 1 },
            },
        };
        await page.reload();
        await expect(
            page.getByRole("button", { name: "Download ZIP" }),
        ).toBeVisible();
        await capture("result");
        await page
            .getByRole("button", { name: "Delete export", exact: true })
            .click();
        await capture("dialog", false);
        await page.keyboard.press("Escape");
        state.job = {
            ...job("failed"),
            succeeded: 0,
            failed: 2,
            summary: null,
            errorCode: "NO_IMAGES_DOWNLOADED",
        };
        await page.reload();
        await expect(
            page.getByRole("heading", { name: "The export could not finish" }),
        ).toBeVisible();
        await capture("failure");
        expect(
            await page.evaluate(
                () => document.documentElement.scrollWidth <= innerWidth,
            ),
        ).toBe(true);
    });
}
