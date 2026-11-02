import { test, expect } from "@playwright/test";
import { mkdir } from "node:fs/promises";
import path from "node:path";
import { job, mockApi, preview } from "./fixtures";

const png = Buffer.from(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScL/nwAAAABJRU5ErkJggg==",
    "base64",
);

test("large result gallery limits requests, retries one overload and cancels on navigation", async ({
    page,
}) => {
    await mockApi(page);
    const files = Array.from({ length: 24 }, (_, i) => ({
        id: i.toString(16).padStart(64, "0"),
        name: `file-${i}.png`,
        path: `products/group/file-${i}.png`,
        bytes: png.length,
        imageUrl: `/api/exports/job-1/images/${i.toString(16).padStart(64, "0")}`,
    }));
    await page.route("**/api/exports/job-1/contents", (route) =>
        route.fulfill({
            json: {
                fileName: "example.zip",
                archiveBytes: 1000,
                noImageProductCount: 0,
                folders: [
                    { productId: "p0", title: "Group", name: "group", files },
                ],
                reports: [],
            },
        }),
    );
    let active = 0;
    let maximum = 0;
    let overloaded = false;
    let entered = 0;
    let release!: () => void;
    let fourth!: () => void;
    const gate = new Promise<void>((resolve) => {
        release = resolve;
    });
    const fourEntered = new Promise<void>((resolve) => {
        fourth = resolve;
    });
    await page.route("**/api/exports/job-1/images/*", async (route) => {
        active++;
        maximum = Math.max(maximum, active);
        try {
            if (++entered <= 4) {
                if (entered === 4) fourth();
                await gate;
            }
            if (!overloaded) {
                overloaded = true;
                await route.fulfill({
                    status: 429,
                    headers: { "Retry-After": "0.1" },
                });
            } else
                await route.fulfill({
                    status: 200,
                    contentType: "image/png",
                    body: png,
                });
        } finally {
            active--;
        }
    });
    await page.goto("/exports/job-1");
    await expect(page.locator(".grouped-gallery figure")).toHaveCount(24);
    await fourEntered;
    expect(maximum).toBe(4);
    release();
    await expect(page.locator(".grouped-gallery img").first()).toBeVisible();
    expect(maximum).toBeLessThanOrEqual(4);
    await page.goto("/help");
    await expect(
        page.getByRole("heading", { name: "Help" }).first(),
    ).toBeVisible();
});

test("new upload CTA does not resume a terminal result; partial success is explicit", async ({
    page,
}) => {
    const partial = job("completed_with_errors");
    partial.failed = 1;
    partial.succeeded = 1;
    partial.summary!.archiveImageCount = 1;
    partial.summary!.sourceErrorCounts = { HTTP_ERROR: 1 };
    await mockApi(page, { job: partial });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: /ready with some images missing/i }),
    ).toBeVisible();
    await expect(
        page.getByText(/Some images couldn.t be downloaded/),
    ).toBeVisible();
    await page.goto("/");
    await page
        .getByRole("link", { name: /Upload your CSV/ })
        .first()
        .click();
    await expect(page).toHaveURL(/\/export$/);
    await expect(
        page.getByRole("heading", { name: "Upload your CSV" }),
    ).toBeVisible();
    await page.goto("/help");
    await page
        .getByRole("link", { name: /Upload your CSV/ })
        .first()
        .click();
    await expect(page).toHaveURL(/\/export$/);
});

test("unknown nested routes show 404 without an active workflow", async ({
    page,
}) => {
    await page.goto("/");
    await page.evaluate(() => {
        history.pushState({}, "", "/exports/job-1/unknown");
        window.dispatchEvent(new PopStateEvent("popstate"));
    });
    await expect(
        page.getByRole("heading", { name: "Page not found" }),
    ).toBeVisible();
    await expect(
        page.getByRole("navigation", { name: "Export progress" }),
    ).toHaveCount(0);
});

test("sample fetch failure leaves upload controls usable", async ({ page }) => {
    await mockApi(page);
    await page.route("**/sample-products.csv", (route) =>
        route.fulfill({ status: 500, body: "broken" }),
    );
    await page.goto("/export");
    await page.getByRole("button", { name: "Try a sample" }).click();
    await expect(page.getByText(/sample could not be loaded/)).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Choose CSV" }),
    ).toBeEnabled();
});

test("import thumbnails recover from a transient 429 while visible rows stay bounded", async ({
    page,
}) => {
    const catalog = structuredClone(preview);
    catalog.products.forEach((product) => {
        product.thumbnailUrl = `/api/imports/import-1/products/${product.productId}/preview`;
    });
    await mockApi(page, { preview: catalog });
    let calls = 0;
    await page.route("**/api/imports/import-1/products/*/preview", (route) => {
        calls++;
        return calls === 1
            ? route.fulfill({ status: 429, headers: { "Retry-After": "0.1" } })
            : route.fulfill({
                  status: 200,
                  contentType: "image/png",
                  body: png,
              });
    });
    await page.goto("/imports/import-1");
    await expect(page.locator(".product-row")).toHaveCount(10);
    await expect(
        page.locator(".product-row .private-image img").first(),
    ).toBeVisible();
    expect(calls).toBeLessThanOrEqual(11);
});

test("gallery cancels queued image requests on route change", async ({
    page,
}) => {
    await mockApi(page);
    const files = Array.from({ length: 24 }, (_, i) => ({
        id: i.toString(16).padStart(64, "0"),
        name: `${i}.png`,
        path: `products/p/${i}.png`,
        bytes: png.length,
        imageUrl: `/api/exports/job-1/images/${i.toString(16).padStart(64, "0")}`,
    }));
    await page.route("**/api/exports/job-1/contents", (route) =>
        route.fulfill({
            json: {
                fileName: "example.zip",
                archiveBytes: 1000,
                noImageProductCount: 0,
                folders: [{ productId: "p", title: "P", name: "p", files }],
                reports: [],
            },
        }),
    );
    let entered = 0;
    let fourth!: () => void;
    let release!: () => void;
    const fourEntered = new Promise<void>((resolve) => {
        fourth = resolve;
    });
    const gate = new Promise<void>((resolve) => {
        release = resolve;
    });
    await page.route("**/api/exports/job-1/images/*", async (route) => {
        entered++;
        if (entered === 4) fourth();
        await gate;
        try {
            await route.fulfill({
                status: 200,
                contentType: "image/png",
                body: png,
            });
        } catch {
            /* Navigation aborts these requests. */
        }
    });
    await page.goto("/exports/job-1");
    await fourEntered;
    await page.goto("/help");
    release();
    await expect(
        page.getByRole("heading", { name: "Help" }).first(),
    ).toBeVisible();
    expect(entered).toBe(4);
});

test("a thumbnail can be retried after bounded automatic overload retries", async ({
    page,
}) => {
    await mockApi(page);
    let calls = 0;
    await page.route("**/api/exports/job-1/images/*", (route) => {
        calls++;
        return calls <= 3
            ? route.fulfill({ status: 429, headers: { "Retry-After": "0.1" } })
            : route.fulfill({
                  status: 200,
                  contentType: "image/png",
                  body: png,
              });
    });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("button", { name: "Retry image preview" }),
    ).toBeVisible();
    expect(calls).toBe(3);
    await page.getByRole("button", { name: "Retry image preview" }).click();
    await expect(page.locator(".result-gallery img")).toBeVisible();
    expect(calls).toBe(4);
});

for (const viewport of [
    { width: 390, height: 844 },
    { width: 1440, height: 900 },
]) {
    test(`24 image gallery stays lazy at ${viewport.width}x${viewport.height}`, async ({
        page,
    }) => {
        await page.setViewportSize(viewport);
        await mockApi(page);
        const files = Array.from({ length: 24 }, (_, i) => ({
            id: i.toString(16).padStart(64, "0"),
            name: `image-${i}.png`,
            path: `products/group/image-${i}.png`,
            bytes: png.length,
            imageUrl: `/api/exports/job-1/images/${i.toString(16).padStart(64, "0")}`,
        }));
        await page.route("**/api/exports/job-1/contents", (route) =>
            route.fulfill({
                json: {
                    fileName: "example.zip",
                    archiveBytes: 1000,
                    noImageProductCount: 0,
                    folders: [
                        {
                            productId: "p",
                            title: "Group",
                            name: "group",
                            files,
                        },
                    ],
                    reports: [],
                },
            }),
        );
        await page.route("**/api/exports/job-1/images/*", (route) =>
            route.fulfill({ status: 200, contentType: "image/png", body: png }),
        );
        await page.goto("/exports/job-1");
        const tiles = page.locator(".grouped-gallery figure");
        await expect(tiles).toHaveCount(24);
        await expect(tiles.first().locator("img")).toBeVisible();
        await tiles.last().scrollIntoViewIfNeeded();
        await expect(tiles.last().locator("img")).toBeVisible();
        await expect(tiles.first().locator("img")).toHaveCount(0);
        const directory = path.resolve("../.artifacts/review-last4-fixes");
        await mkdir(directory, { recursive: true });
        await page.screenshot({
            path: path.join(
                directory,
                `gallery-${viewport.width}x${viewport.height}.png`,
            ),
        });
    });
    test(`stabilization browser capture ${viewport.width}x${viewport.height}`, async ({
        page,
    }) => {
        await page.setViewportSize(viewport);
        const partial = job("completed_with_errors");
        partial.failed = 1;
        partial.succeeded = 1;
        partial.summary!.archiveImageCount = 1;
        await mockApi(page, { job: partial });
        await page.route("**/api/exports/job-1/images/*", (route) =>
            route.fulfill({ status: 200, contentType: "image/png", body: png }),
        );
        await page.goto("/exports/job-1");
        await expect(
            page.getByRole("heading", {
                name: /ready with some images missing/i,
            }),
        ).toBeVisible();
        await expect(page.locator(".result-gallery img")).toBeVisible();
        const directory = path.resolve("../.artifacts/review-last4-fixes");
        await mkdir(directory, { recursive: true });
        await page.screenshot({
            path: path.join(
                directory,
                `partial-${viewport.width}x${viewport.height}.png`,
            ),
            fullPage: true,
        });
        await page
            .getByRole("button", { name: "View Linen Overshirt, image 1" })
            .click();
        await expect(page.getByRole("dialog")).toBeVisible();
        await page.screenshot({
            path: path.join(
                directory,
                `dialog-${viewport.width}x${viewport.height}.png`,
            ),
        });
        await page.keyboard.press("Escape");
        await page.goto("/export");
        await expect(
            page.getByRole("heading", { name: "Upload your CSV" }),
        ).toBeVisible();
        expect(
            await page.evaluate(
                () => document.documentElement.scrollWidth <= innerWidth,
            ),
        ).toBe(true);
    });
}

test("Quick Look survives StrictMode reopen, traps Tab, Escape and route change", async ({
    page,
}) => {
    await mockApi(page);
    const errors: string[] = [];
    page.on("pageerror", (error) => errors.push(error.message));
    await page.goto("/exports/job-1");
    const thumb = page.getByRole("button", {
        name: "View Linen Overshirt, image 1",
    });
    await thumb.click();
    const close = page
        .getByRole("dialog")
        .getByRole("button", { name: "Close" });
    await expect(close).toBeFocused();
    await page.keyboard.press("Tab");
    await expect(close).toBeFocused();
    await page.keyboard.press("Shift+Tab");
    await expect(close).toBeFocused();
    await page.keyboard.press("Escape");
    await expect(thumb).toBeFocused();
    await thumb.click();
    await page.goto("/help");
    await expect(page.getByRole("dialog")).toHaveCount(0);
    expect(errors).toEqual([]);
});

test("Quick Look closes when the result expires", async ({ page }) => {
    const expiring = job();
    expiring.expiresAt = new Date(Date.now() + 1500).toISOString();
    await mockApi(page, { job: expiring });
    await page.goto("/exports/job-1");
    const thumb = page.getByRole("button", {
        name: "View Linen Overshirt, image 1",
    });
    await thumb.click();
    await expect(page.getByRole("dialog")).toBeVisible();
    await expect(page.getByRole("dialog")).toHaveCount(0);
    await expect(page.locator("main")).toBeFocused();
});

test("deleting a result removes the Download step", async ({ page }) => {
    await mockApi(page);
    await page.goto("/exports/job-1");
    await expect(
        page
            .getByRole("navigation", { name: "Export progress" })
            .getByText("Download"),
    ).toBeVisible();
    await page.getByRole("button", { name: "Delete export" }).click();
    await page
        .getByRole("dialog")
        .getByRole("button", { name: "Delete export" })
        .click();
    await expect(
        page.getByRole("heading", { name: "Export deleted" }),
    ).toBeVisible();
    await expect(
        page
            .getByRole("navigation", { name: "Export progress" })
            .locator('[aria-current="step"]'),
    ).toContainText("Export");
});

for (const state of [
    "completed",
    "completed_with_errors",
    "failed",
    "cancelled",
    "downloading",
] as const) {
    test(`new upload remains available after ${state}`, async ({ page }) => {
        await mockApi(page, { job: job(state) });
        await page.goto("/exports/job-1");
        await expect(page.locator(".job-page")).toBeVisible();
        await expect
            .poll(() =>
                page.evaluate(() =>
                    sessionStorage.getItem("framepack-context"),
                ),
            )
            .toBe('"/exports/job-1"');
        await page.goto("/help");
        await page
            .getByRole("link", { name: /Upload your CSV/ })
            .first()
            .click();
        await expect(page).toHaveURL(/\/export$/);
        await expect(
            page.getByRole("heading", { name: "Upload your CSV" }),
        ).toBeVisible();
        await expect(
            page.getByRole("link", { name: "Return to your previous task" }),
        ).toHaveAttribute("href", "/exports/job-1");
    });
}

test("new upload CTA works after expiry and deletion", async ({ page }) => {
    await mockApi(page, { unavailable: true });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: "No longer available" }),
    ).toBeVisible();
    await page.goto("/help");
    await page
        .getByRole("link", { name: /Upload your CSV/ })
        .first()
        .click();
    await expect(page).toHaveURL(/\/export$/);

    await page.unrouteAll();
    await mockApi(page);
    await page.goto("/exports/job-1");
    await page.getByRole("button", { name: "Delete export" }).click();
    await page
        .getByRole("dialog")
        .getByRole("button", { name: "Delete export" })
        .click();
    await expect(
        page.getByRole("heading", { name: "Export deleted" }),
    ).toBeVisible();
    await page.goto("/help");
    await page
        .getByRole("link", { name: /Upload your CSV/ })
        .first()
        .click();
    await expect(page).toHaveURL(/\/export$/);
});
