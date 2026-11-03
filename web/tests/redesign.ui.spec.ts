import { test, expect } from "@playwright/test";
import { mockApi, preview } from "./fixtures";

test("sample action is locked while its file is loading", async ({ page }) => {
    await mockApi(page);
    let release!: () => void;
    const gate = new Promise<void>((resolve) => {
        release = resolve;
    });
    let calls = 0;
    await page.route("**/sample-products.csv", async (route) => {
        calls++;
        await gate;
        await route.fulfill({
            status: 200,
            body: "Handle,Image Src\nexample,https://cdn.shopify.com/good",
        });
    });
    await page.goto("/export");
    await page.getByRole("button", { name: "Try a sample" }).click();
    await expect(
        page.getByRole("button", { name: "Loading sample…" }),
    ).toBeDisabled();
    expect(calls).toBe(1);
    release();
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
});

test("only visible product thumbnails use owned endpoints; failed images keep selection usable", async ({
    page,
}) => {
    const data = structuredClone(preview);
    data.products.forEach(
        (p) =>
            (p.thumbnailUrl = `/api/imports/import-1/products/${p.productId}/preview`),
    );
    await mockApi(page, { preview: data });
    const requests: string[] = [];
    page.on("request", (request) => {
        if (request.url().endsWith("/preview")) requests.push(request.url());
    });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto("/imports/import-1");
    await expect(page.locator(".product-row")).toHaveCount(10);
    await page.locator(".product-row").first().scrollIntoViewIfNeeded();
    await expect.poll(() => requests.length).toBeGreaterThan(0);
    expect(requests.length).toBeLessThan(10);
    expect(
        requests.every(
            (url) => new URL(url).origin === "https://localhost:7241",
        ),
    ).toBe(true);
    const first = requests[0];
    await page
        .getByRole("checkbox", { name: "Include Linen Overshirt" })
        .uncheck();
    expect(requests.filter((url) => url === first)).toHaveLength(1);
    await page.getByLabel("Search products").fill("Product 21");
    await expect(page.getByText("1 image link", { exact: true })).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Create ZIP", exact: true }),
    ).toBeEnabled();
});

test("sticky actions preserve keyboard access to pagination on mobile", async ({
    page,
}) => {
    await mockApi(page);
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto("/imports/import-1");
    const next = page.getByRole("button", { name: "Next", exact: true });
    await next.focus();
    await page.keyboard.press("Tab");
    await next.focus();
    await expect
        .poll(async () =>
            next.evaluate((element) => {
                const box = element.getBoundingClientRect();
                const bar = document
                    .querySelector(".review-actions")!
                    .getBoundingClientRect();
                return box.top >= bar.bottom;
            }),
        )
        .toBe(true);
    await page.keyboard.press("Enter");
    await expect(page.locator(".list-footer")).toContainText("11–20");
    expect(
        await page.evaluate(() => document.documentElement.scrollWidth),
    ).toBeLessThanOrEqual(390);
});

test("sample file goes through the same import API and result shows actual metadata outside gallery", async ({
    page,
}) => {
    const data = await mockApi(page);
    await page.goto("/export");
    const posted = page.waitForRequest(
        (request) =>
            request.url().endsWith("/api/imports") &&
            request.method() === "POST",
    );
    await page.getByRole("button", { name: "Try a sample" }).click();
    expect((await posted).postData()).toContain("Framepack-sample.csv");
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    await page.getByRole("button", { name: "Create ZIP", exact: true }).click();
    await expect(page.getByLabel("Actual ZIP contents")).toContainText(
        "linen-overshirt_01.png",
    );
    await expect(page.locator(".actual-contents .product-group")).toHaveCount(
        1,
    );
    await expect(
        page.locator(".actual-contents .included-reports li"),
    ).toHaveCount(3);
    await expect(page.locator(".result-gallery figure")).toHaveCount(1);
    await expect(page.locator("time")).toHaveAttribute(
        "datetime",
        data.job.expiresAt!,
    );
    expect(data.starts).toHaveLength(1);
});
