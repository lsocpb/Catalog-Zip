import { test, expect } from "@playwright/test";
import { mkdir, writeFile } from "node:fs/promises";
import { importFile } from "./fixtures";

for (const [width, height] of [
    [390, 844],
    [768, 1024],
    [1366, 768],
    [1440, 900],
    [1920, 1080],
]) {
    test(`real redesign flow at ${width}x${height}`, async ({ page }) => {
        const output = "../.artifacts/unified-ui/real";
        await mkdir(output, { recursive: true });
        await page.setViewportSize({ width, height });
        await page.emulateMedia({ reducedMotion: "reduce" });
        const errors: string[] = [];
        const external: string[] = [];
        page.on("pageerror", (error) => errors.push(error.message));
        page.on("request", (request) => {
            if (new URL(request.url()).origin !== "https://localhost:7241")
                external.push(request.url());
        });
        const measurements: Record<string, unknown> = {};
        async function capture(name: string) {
            await expect(page.locator("#main")).toBeVisible();
            await page.waitForTimeout(80); // Let route focus settle before recording an unfocused resting state.
            await page.evaluate(async () => {
                await document.fonts.ready;
                (document.activeElement as HTMLElement)?.blur();
                scrollTo({ top: 0, behavior: "instant" });
            });
            measurements[name] = await page.evaluate(() => ({
                root: getComputedStyle(document.documentElement).fontSize,
                body: getComputedStyle(document.body).fontSize,
                zoom: getComputedStyle(document.body).zoom,
                transform: getComputedStyle(document.body).transform,
                deviceScaleFactor: devicePixelRatio,
                visualScale: visualViewport?.scale,
                heading: getComputedStyle(document.querySelector("h1")!)
                    .fontSize,
                fontReady: document.fonts.check('16px "Inter Variable"'),
                overflow: document.documentElement.scrollWidth > innerWidth,
            }));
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
        await page
            .getByRole("link", { name: "Upload your CSV", exact: true })
            .first()
            .click();
        await capture("upload");
        await importFile(page, "wrong,columns\na,b");
        await expect(page.getByRole("alert")).toBeVisible();
        await capture("upload-error");
        await page.getByRole("button", { name: "Try a sample" }).click();
        await expect(
            page.getByRole("heading", { name: "Choose products" }),
        ).toBeVisible();
        await page.locator(".product-row").nth(1).scrollIntoViewIfNeeded();
        await expect
            .poll(() =>
                page
                    .locator(".product-row img")
                    .evaluateAll(
                        (images) =>
                            images.length === 2 &&
                            images.every(
                                (image) =>
                                    (image as HTMLImageElement).naturalWidth >
                                    0,
                            ),
                    ),
            )
            .toBe(true);
        await capture("review");
        await page.locator(".diagnostics summary").click();
        await page.locator(".preview-details summary").click();
        await capture("review-details");
        await page
            .getByRole("button", { name: "Create ZIP", exact: true })
            .click();
        await expect(
            page.getByRole("heading", { name: "Your ZIP is ready" }),
        ).toBeVisible();
        await expect(page.getByLabel("Actual ZIP contents")).toBeVisible();
        await page.locator(".result-gallery").last().scrollIntoViewIfNeeded();
        await expect
            .poll(() =>
                page
                    .locator(".result-gallery img")
                    .evaluateAll(
                        (images) =>
                            images.length === 2 &&
                            images.every(
                                (image) =>
                                    (image as HTMLImageElement).naturalWidth >
                                    0,
                            ),
                    ),
            )
            .toBe(true);
        await capture("success");
        await page
            .getByRole("button", { name: "Start another export" })
            .click();
        await importFile(
            page,
            "Handle,Title,Image Src,Image Position\ncup,Stoneware Cup,https://cdn.shopify.com/static/sample-images/garnished.jpeg,1\ncup,Stoneware Cup,https://cdn.shopify.com/bad,2",
        );
        await page
            .getByRole("button", { name: "Create ZIP", exact: true })
            .click();
        await expect(
            page.getByRole("heading", { name: "Your ZIP is ready with some images missing" }),
        ).toBeVisible();
        await page.getByLabel("Actual ZIP contents").waitFor();
        await page.locator(".result-gallery").scrollIntoViewIfNeeded();
        await expect
            .poll(() =>
                page
                    .locator(".result-gallery img")
                    .evaluateAll(
                        (images) =>
                            images.length === 1 &&
                            images.every(
                                (image) =>
                                    (image as HTMLImageElement).naturalWidth >
                                    0,
                            ),
                    ),
            )
            .toBe(true);
        await page.getByText("View error details", { exact: true }).click();
        await capture("partial");
        await page
            .getByRole("button", { name: "Delete export", exact: true })
            .click();
        await page.screenshot({
            path: `${output}/dialog-${width}.png`,
            fullPage: false,
        });
        await page.keyboard.press("Escape");
        await page
            .getByRole("button", { name: "Start another export" })
            .click();
        await importFile(
            page,
            "Handle,Title,Image Src\nslow,Slow example,https://cdn.shopify.com/slow",
        );
        await page
            .getByRole("button", { name: "Create ZIP", exact: true })
            .click();
        await expect(
            page.getByRole("button", { name: "Cancel export", exact: true }),
        ).toBeVisible();
        await capture("processing");
        await page
            .getByRole("button", { name: "Cancel export", exact: true })
            .click();
        await expect(
            page.getByRole("heading", { name: "Export cancelled" }),
        ).toBeVisible();
        await capture("cancelled");
        await page.goto("/help");
        await capture("help");
        await writeFile(
            `${output}/measurements-${width}.json`,
            JSON.stringify({ measurements, errors, external }, null, 2),
        );
        expect(errors).toEqual([]);
        expect(external).toEqual([]);
    });
}
