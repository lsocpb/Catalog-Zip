import { mkdir } from "node:fs/promises";
import { expect, test } from "@playwright/test";
import { job, mockApi, preview } from "./fixtures";

const captures = "../.artifacts/ui-consistency-fixes";

for (const width of [320, 390, 760, 768, 1440, 1920]) {
    test(`header and review sticky layout at ${width}px`, async ({ page }) => {
        await mkdir(captures, { recursive: true });
        await page.setViewportSize({
            width,
            height: width <= 390 ? 844 : width === 768 ? 1024 : width === 1920 ? 1080 : 900,
        });
        await page.emulateMedia({ reducedMotion: "reduce" });
        await mockApi(page);
        for (const path of ["/", "/help", "/export", "/imports/import-1"]) {
            await page.goto(path);
            if (path.startsWith("/imports"))
                await expect(page.locator(".product-row")).toHaveCount(10);
            const geometry = await page.evaluate(() => {
                const bar = document
                    .querySelector(".header-inner")!
                    .getBoundingClientRect();
                const nav = document
                    .querySelector<HTMLElement>(
                        'nav[aria-label="Main navigation"]',
                    )!
                    .getBoundingClientRect();
                return {
                    inset: bar.right - nav.right,
                    overflow: document.documentElement.scrollWidth > innerWidth,
                };
            });
            expect(geometry.overflow).toBe(false);
            expect(geometry.inset).toBeLessThan(30);
        }
        if (width <= 760) {
            const check = page
                .locator(".steps li")
                .first()
                .locator("svg")
                .first();
            await expect(check).toBeVisible();
            expect(
                await check.evaluate((e) => getComputedStyle(e).display),
            ).not.toBe("none");
            await expect(page.locator(".steps li").first()).toContainText(
                "Completed:",
            );
        }
        await page.evaluate(() => window.scrollTo(0, 650));
        await expect
            .poll(async () =>
                page.evaluate(() => {
                    const header = document
                        .querySelector(".site-header")!
                        .getBoundingClientRect();
                    const actions = document
                        .querySelector(".review-actions")!
                        .getBoundingClientRect();
                    return Math.abs(actions.top - header.bottom);
                }),
            )
            .toBeLessThan(2);
        await page.screenshot({
            path: `${captures}/after-review-sticky-${width}.png`,
        });
        await page.evaluate(() => window.scrollTo(0, 0));
        await expect(
            page.getByRole("heading", { name: "Choose products" }),
        ).toBeVisible();
        await page.goto("/help");
        if (width === 1440)
            await page.screenshot({ path: `${captures}/after-help-1440.png` });
        await page.evaluate(() => {
            history.pushState({}, "", "/unknown-route");
            dispatchEvent(new PopStateEvent("popstate"));
        });
        await expect(
            page.getByRole("heading", { name: "Page not found" }),
        ).toBeVisible();
        expect(
            await page.evaluate(() => {
                const bar = document
                    .querySelector(".header-inner")!
                    .getBoundingClientRect();
                const nav = document
                    .querySelector('nav[aria-label="Main navigation"]')!
                    .getBoundingClientRect();
                return bar.right - nav.right;
            }),
        ).toBeLessThan(30);
        if (width === 1440) await page.screenshot({ path: `${captures}/after-404-1440.png` });
    });
}

test("expiry while open shares the clock, closes previews and retains historical outcome", async ({
    page,
}) => {
    await mkdir(captures, { recursive: true });
    await page.setViewportSize({ width: 1440, height: 900 });
    const now = Date.now();
    await page.clock.install({ time: now });
    const completed = job();
    completed.expiresAt = new Date(now + 10000).toISOString();
    await mockApi(page, { job: completed });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: "Your ZIP is ready" }),
    ).toBeVisible();
    await page.getByRole("button", { name: /View Linen Overshirt/ }).click();
    await expect(page.getByRole("dialog")).toBeVisible();
    await page.clock.fastForward(11000);
    await expect(
        page.getByRole("heading", { name: "Export expired" }),
    ).toBeVisible();
    await expect(page.getByText(/prepared 2 images/)).toBeVisible();
    await expect(page.getByRole("dialog")).toHaveCount(0);
    await expect(page.getByLabel("Actual ZIP contents")).toHaveCount(0);
    await expect(page.getByText("Export ended")).toBeVisible();
    await expect(
        page.getByRole("button", { name: /Download ZIP/ }),
    ).toHaveCount(0);
    await page.screenshot({ path: `${captures}/after-expired-1440.png` });
    await page.getByRole("button", { name: "Start another export" }).click();
    await expect(
        page.getByRole("link", { name: "Return to your previous task" }),
    ).toHaveCount(0);
});

for (const code of [401, 404])
    test(`download preflight ${code} clears the stepper`, async ({ page }) => {
        await mockApi(page);
        await page.goto("/exports/job-1");
        await expect(
            page.getByRole("button", { name: /Download ZIP/ }).first(),
        ).toBeVisible();
        await page.route("**/api/exports/job-1", (route) =>
            route.fulfill({ status: code, json: { code: "NOT_FOUND" } }),
        );
        await page
            .getByRole("button", { name: /Download ZIP/ })
            .first()
            .click();
        await expect(
            page.getByRole("heading", { name: "No longer available" }),
        ).toBeVisible();
        await expect(page.getByText("Export ended")).toBeVisible();
        await expect(page.locator('.steps [aria-current="step"]')).toHaveCount(
            0,
        );
    });

for (const state of ["failed", "cancelled"] as const)
    test(`${state} is a terminal process`, async ({ page }) => {
        await mockApi(page, { job: job(state) });
        await page.goto("/exports/job-1");
        await expect(page.getByText("Export ended")).toBeVisible();
        await expect(page.locator('.steps [aria-current="step"]')).toHaveCount(
            0,
        );
    });

test("waking a suspended tab recomputes expiry from wall time", async ({
    page,
}) => {
    const now = Date.now();
    await page.clock.install({ time: now });
    const completed = job();
    completed.expiresAt = new Date(now + 10000).toISOString();
    await mockApi(page, { job: completed });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: "Your ZIP is ready" }),
    ).toBeVisible();
    await page.clock.setSystemTime(now + 20000);
    await page.evaluate(() =>
        document.dispatchEvent(new Event("visibilitychange")),
    );
    await expect(
        page.getByRole("heading", { name: "Export expired" }),
    ).toBeVisible();
});

test("server reports a completed archive unavailable", async ({ page }) => {
    const completed = { ...job(), downloadAvailable: false };
    await mockApi(page, { job: completed });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: "Export expired" }),
    ).toBeVisible();
    await expect(page.getByText(/prepared 2 images/)).toBeVisible();
    await expect(page.getByText("Export ended")).toBeVisible();
});

test("cancellation and queue copy reflect the actual stage", async ({
    page,
}) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    const cancelling = { ...job("downloading"), cancelRequested: true };
    await mockApi(page, { job: cancelling });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: "Cancelling your export" }),
    ).toBeVisible();
    await expect(page.locator(".page-intro .lead")).toContainText("stopping");
    await expect(page.locator(".page-intro .lead")).not.toContainText(
        "Downloading supported",
    );
    await page.screenshot({ path: `${captures}/after-cancelling-1440.png` });
});

test("minor copy, target size, thumbnail and mobile alignment fixes", async ({
    page,
}) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await mockApi(page);
    await page.goto("/");
    await expect(page.locator(".header-help")).toBeVisible();
    await page.screenshot({ path: `${captures}/after-landing-390.png` });
    expect(
        (await page.getByRole("button", { name: "Replay" }).boundingBox())!
            .height,
    ).toBeGreaterThanOrEqual(36);
    await page.goto("/imports/import-1");
    await expect(page.locator(".product-row")).toHaveCount(10);
    const row = await page
        .locator(".product-row")
        .first()
        .evaluate((e) => ({
            text: e.querySelector(".product-content")!.getBoundingClientRect()
                .left,
            count: e.querySelector(".image-count")!.getBoundingClientRect()
                .left,
            background: getComputedStyle(e.querySelector(".private-image")!)
                .backgroundColor,
        }));
    expect(Math.abs(row.text - row.count)).toBeLessThan(1);
    expect(row.background).toBe("rgb(242, 245, 250)");
    await page.screenshot({ path: `${captures}/after-review-390.png` });
    await page.goto("/export");
    await expect(
        page.getByRole("link", { name: "Return to your previous task" }),
    ).toHaveCSS("margin-top", "10px");
    await page.screenshot({ path: `${captures}/after-return-390.png` });
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.screenshot({ path: `${captures}/after-return-1440.png` });
});

test("sticky download shows the archive size once", async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await mockApi(page);
    await page.goto("/exports/job-1");
    await page.locator(".included-reports").waitFor();
    await page.evaluate(() => { (document.querySelector('.finished-job') as HTMLElement).style.paddingBottom = '900px'; window.scrollTo(0, 450); });
    const bar = page.getByRole("region", { name: "Download export" });
    await expect(bar).toBeVisible();
    await expect(bar.locator("span")).toHaveText("ZIP ready");
    await expect(bar.getByRole("button", { name: /Download ZIP.*1.3 MB/ })).toBeVisible();
    await page.screenshot({ path: `${captures}/after-download-sticky-1440.png` });
});

test("sticky layout adapts to enlarged text and long catalogue names", async ({
    page,
}) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.emulateMedia({ reducedMotion: "reduce" });
    const data = structuredClone(preview);
    data.products[0].title = "A long product name ".repeat(18);
    data.fileName = "catalogue-".repeat(18) + ".csv";
    await mockApi(page, { preview: data });
    await page.goto("/imports/import-1");
    await page.evaluate(() => {
        document.documentElement.style.zoom = "2";
        window.scrollTo(0, 1200);
    });
    await expect
        .poll(async () =>
            page.evaluate(() => {
                const header = document
                    .querySelector(".site-header")!
                    .getBoundingClientRect();
                const bar = document
                    .querySelector(".review-actions")!
                    .getBoundingClientRect();
                return Math.abs(bar.top - header.bottom);
            }),
        )
        .toBeLessThan(6);
    expect(
        await page
            .locator(".review-actions")
            .evaluate((e) => getComputedStyle(e, "::before").pointerEvents),
    ).toBe("none");
    expect(
        await page.evaluate(
            () => document.documentElement.scrollWidth <= innerWidth,
        ),
    ).toBe(true);
    await page.screenshot({ path: `${captures}/after-review-zoom200.png` });
});
