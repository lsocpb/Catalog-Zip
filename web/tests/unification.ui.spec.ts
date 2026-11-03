import { mkdir } from "node:fs/promises";
import { expect, test } from "@playwright/test";
import { job, mockApi } from "./fixtures";

for (const [width, height] of [
    [1440, 900],
    [1920, 1080],
    [768, 1024],
    [390, 844],
]) {
    test(`shared surfaces and sticky controls at ${width}x${height}`, async ({
        page,
    }) => {
        await page.setViewportSize({ width, height });
        await page.emulateMedia({ reducedMotion: "reduce" });
        await mockApi(page);
        const dir = "../.artifacts/unified-ui";
        await mkdir(dir, { recursive: true });
        async function capture(name: string) {
            await page.evaluate(async () => {
                await document.fonts.ready;
                (document.activeElement as HTMLElement)?.blur();
                window.scrollTo(0, 0);
            });
            await page.screenshot({
                path: `${dir}/${name}-${width}.png`,
                fullPage: true,
            });
            expect(
                await page.evaluate(
                    () => document.documentElement.scrollWidth <= innerWidth,
                ),
            ).toBe(true);
        }
        await page.goto("/");
        await capture("landing");
        const marketingHeader = await page
            .locator(".header-inner")
            .boundingBox();
        await page
            .getByRole("link", { name: "Upload your CSV", exact: true })
            .first()
            .click();
        await expect(
            page.getByRole("heading", { name: "Upload your CSV" }),
        ).toBeVisible();
        const appHeader = await page.locator(".header-inner").boundingBox();
        expect(appHeader?.x).toBe(marketingHeader?.x);
        expect(appHeader?.width).toBe(marketingHeader?.width);
        await capture("upload");
        await page.goto("/imports/import-1");
        await expect(page.getByText(/1 product has no images/)).toBeVisible();
        await capture("review");
        await page.locator(".product-row").last().scrollIntoViewIfNeeded();
        const positions = await page.evaluate(() => ({
            header: document
                .querySelector(".site-header")!
                .getBoundingClientRect().bottom,
            actions: document
                .querySelector(".review-actions")!
                .getBoundingClientRect().top,
        }));
        expect(positions.actions).toBeGreaterThanOrEqual(positions.header);
        await page.goto("/exports/job-1");
        await expect(
            page.getByRole("heading", { name: "Your ZIP is ready" }),
        ).toBeVisible();
        await expect(
            page.getByText("manifest.csv", { exact: true }),
        ).toBeVisible();
        await capture("result");
        await page
            .getByRole("button", { name: /View Linen Overshirt, image 1/ })
            .click();
        await expect(page.getByRole("dialog")).toBeVisible();
        await page.keyboard.press("Escape");
        await expect(page.getByRole("dialog")).toBeHidden();
    });
}

test("nonterminal stages and partial or unsuccessful results remain distinct", async ({
    page,
}) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.emulateMedia({ reducedMotion: "reduce" });
    const state = await mockApi(page, { job: job("queued") });
    const dir = "../.artifacts/unified-ui";
    await mkdir(dir, { recursive: true });
    for (const [stage, heading] of [
        ["queued", "Your export is queued"],
        ["downloading", "Collecting your images"],
        ["packaging", "Packing your ZIP"],
        ["failed", "The export could not finish"],
        ["cancelled", "Export cancelled"],
        ["completed_with_errors", "Your ZIP is ready with some images missing"],
    ] as const) {
        state.job = {
            ...job(stage),
            failed: stage === "completed_with_errors" ? 1 : 0,
        };
        await page.goto("/exports/job-1");
        await expect(
            page.getByRole("heading", { name: heading }),
        ).toBeVisible();
        if (stage === "queued" || stage === "packaging")
            await expect(page.locator("progress")).not.toHaveAttribute("value");
        if (stage === "failed" || stage === "cancelled")
            await expect(
                page.getByRole("button", { name: /Download ZIP/ }),
            ).toHaveCount(0);
        await page.screenshot({
            path: `${dir}/${stage}-1440.png`,
            fullPage: true,
        });
    }
});

test("polling a new stage preserves focus and scroll position", async ({
    page,
}) => {
    const state = await mockApi(page, { job: job("downloading") });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.emulateMedia({ reducedMotion: "reduce" });
    await page.goto("/exports/job-1");
    const help = page.getByRole("link", { name: "Help", exact: true });
    await help.focus();
    await page.evaluate(() => window.scrollTo(0, 100));
    const scroll = await page.evaluate(() => window.scrollY);
    state.job = job("packaging");
    await expect(
        page.getByRole("heading", { name: "Packing your ZIP" }),
    ).toBeVisible();
    await expect(help).toBeFocused();
    expect(await page.evaluate(() => window.scrollY)).toBe(scroll);
    state.job = job("completed");
    await expect(page.getByRole("heading", { name: "Your ZIP is ready" })).toBeVisible();
    await expect(help).toBeFocused();
    expect(await page.evaluate(() => window.scrollY)).toBe(scroll);
});
