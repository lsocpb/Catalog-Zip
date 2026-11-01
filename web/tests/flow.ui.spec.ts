import { test, expect } from "@playwright/test";
import { importFile, job, mockApi, preview } from "./fixtures";

test("drag and drop accepts one CSV without fetching image thumbnails", async ({
    page,
}) => {
    const imageRequests: string[] = [];
    page.on("request", (request) => {
        if (new URL(request.url()).hostname === "cdn.shopify.com")
            imageRequests.push(request.url());
    });
    await mockApi(page);
    await page.goto("/export");
    await page.locator(".dropzone").evaluate((element) => {
        const transfer = new DataTransfer();
        transfer.items.add(
            new File(
                ["Handle,Image Src\nexample,https://cdn.shopify.com/good"],
                "products.csv",
                { type: "text/csv" },
            ),
        );
        element.dispatchEvent(
            new DragEvent("drop", { bubbles: true, dataTransfer: transfer }),
        );
    });
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    expect(imageRequests).toEqual([]);
});

test("oversized input is rejected before upload and a replacement can be chosen", async ({
    page,
}) => {
    await mockApi(page);
    await page.goto("/export");
    await page.getByLabel("Choose Shopify CSV").setInputFiles({
        name: "large.csv",
        mimeType: "text/csv",
        buffer: Buffer.alloc(5 * 1024 * 1024 + 1, 65),
    });
    await expect(page.getByRole("alert")).toContainText("larger than 5 MiB");
    await importFile(page);
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
});

test("a cleanup warning does not claim successful image sources are missing", async ({
    page,
}) => {
    await mockApi(page, {
        job: {
            ...job("completed_with_errors"),
            failed: 0,
            summary: { ...job().summary!, cleanupErrors: ["CLEANUP_FAILED"] },
        },
    });
    await page.goto("/exports/job-1");
    await expect(
        page.getByText(
            "Your images are packed. Server cleanup needs another attempt.",
        ),
    ).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    await expect(
        page.getByText("Some sources could not be included.", { exact: false }),
    ).toHaveCount(0);
});

test("selection spans pages and filters; select all uses the whole catalogue and is mixed", async ({
    page,
}) => {
    const state = await mockApi(page);
    await page.goto("/export");
    await importFile(page);
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    await expect(page.getByText("25 products selected")).toBeVisible();
    await page
        .getByRole("checkbox", { name: "Include Linen Overshirt" })
        .uncheck();
    await expect(
        page.getByRole("checkbox", { name: "Select all eligible" }),
    ).toHaveAttribute("aria-checked", "mixed");
    await page.getByRole("searchbox").fill("Product 24");
    await page.getByRole("checkbox", { name: "Select all eligible" }).check();
    await expect(page.getByText("25 products selected")).toBeVisible();
    await page.getByRole("searchbox").fill("nothing matches");
    await expect(
        page.getByRole("heading", { name: "No matching products" }),
    ).toBeVisible();
    await page.getByRole("button", { name: "Clear search" }).click();
    await expect(page.locator(".product-row")).toHaveCount(10);
    await page.getByRole("button", { name: "Next", exact: true }).click();
    await expect(page.getByText("11–20 of 26 products")).toBeVisible();
    await page.getByRole("button", { name: "Next", exact: true }).click();
    await page
        .getByRole("checkbox", { name: "Include Product without images" })
        .check();
    await expect(page.getByText("26 products selected")).toBeVisible();
    await page.reload();
    await expect(page.getByText("26 products selected")).toBeVisible();
    await page
        .getByRole("button", { name: "Export images", exact: true })
        .click();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    expect(state.starts).toHaveLength(1);
    expect(
        (state.starts[0].body as { productIds: string[] }).productIds,
    ).toHaveLength(26);
    expect(state.preview.counts).toEqual(preview.counts);
});

test("invalid CSV, file format and same-file retry have actionable errors", async ({
    page,
}) => {
    await mockApi(page, { invalid: true });
    await page.goto("/export");
    await page.getByLabel("Choose Shopify CSV").setInputFiles({
        name: "bad.txt",
        mimeType: "text/plain",
        buffer: Buffer.from("bad"),
    });
    await expect(page.getByRole("alert")).toContainText("Choose a .csv");
    await importFile(page, "wrong,headers\nx,y");
    await expect(page.getByRole("alert")).toContainText(
        "This CSV could not be read",
    );
    await importFile(page, "wrong,headers\nx,y");
    await expect(
        page.getByRole("button", { name: "Choose CSV", exact: true }),
    ).toBeEnabled();
});

test("catalogue without images cannot start an export", async ({ page }) => {
    const noImages = {
        ...preview,
        products: [preview.products[25]],
        diagnostics: [],
    };
    await mockApi(page, { preview: noImages });
    await page.goto("/imports/import-1");
    await expect(page.getByText("0 products selected")).toBeVisible();
    await page
        .getByRole("checkbox", { name: "Include Product without images" })
        .check();
    await expect(
        page.getByRole("button", { name: "Export images", exact: true }),
    ).toBeDisabled();
});

test("uncertain network acceptance keeps the idempotency key across refresh", async ({
    page,
}) => {
    const state = await mockApi(page, { dropStart: true });
    await page.goto("/imports/import-1");
    await page
        .getByRole("button", { name: "Export images", exact: true })
        .dblclick();
    await expect(
        page.getByRole("button", { name: "Retry export request" }),
    ).toBeVisible();
    expect(state.starts).toHaveLength(1);
    await page.reload();
    await page.getByRole("button", { name: "Retry export request" }).click();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    expect(state.starts).toHaveLength(2);
    expect(state.starts[0]).toEqual(state.starts[1]);
});

test("partial success preserves download and error details; deletion retries and restores focus", async ({
    page,
}) => {
    const partial = {
        ...job("completed_with_errors"),
        succeeded: 1,
        failed: 1,
        summary: {
            ...job().summary!,
            archiveImageCount: 1,
            sourceErrorCounts: { HTTP_ERROR: 1 },
        },
    };
    const state = await mockApi(page, { job: partial, deleteFailure: true });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    await page.getByText("View error details", { exact: true }).click();
    await expect(page.getByText("HTTP_ERROR", { exact: true })).toBeVisible();
    await page
        .getByRole("button", { name: "Delete export", exact: true })
        .click();
    await expect(page.getByRole("dialog")).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(
        page.getByRole("button", { name: "Delete export", exact: true }),
    ).toBeFocused();
    await page.keyboard.press("Enter");
    await page
        .getByRole("dialog")
        .getByRole("button", { name: "Delete export", exact: true })
        .click();
    await expect(page.getByRole("dialog").getByRole("alert")).toContainText(
        "INTERNAL_ERROR",
    );
    await page
        .getByRole("dialog")
        .getByRole("button", { name: "Delete export", exact: true })
        .click();
    await expect(
        page.getByRole("heading", { name: "Export deleted" }),
    ).toBeVisible();
    expect(state.deletes).toBe(2);
});

test("cancel waits for the backend and terminal polling stops", async ({
    page,
}) => {
    const state = await mockApi(page, {
        job: {
            ...job("downloading"),
            processed: 0,
            succeeded: 0,
            summary: null,
        },
    });
    await page.goto("/exports/job-1");
    await page
        .getByRole("button", { name: "Cancel export", exact: true })
        .click();
    await expect(
        page.getByRole("heading", { name: "Export cancelled" }),
    ).toBeVisible();
    expect(state.cancelled).toBe(true);
    const calls = state.statusCalls;
    await page.waitForTimeout(2200);
    expect(state.statusCalls).toBe(calls);
});

test("missing result clears recovery context and offers a new upload", async ({
    page,
}) => {
    await mockApi(page, { unavailable: true });
    await page.goto("/exports/expired");
    await expect(
        page.getByRole("heading", { name: "No longer available" }),
    ).toBeVisible();
    await page.getByRole("link", { name: "Upload another CSV" }).click();
    await expect(
        page.getByRole("heading", { name: "Upload your Shopify CSV" }),
    ).toBeVisible();
});

test("queue, packaging, deadline, interruption and total failure show honest outcomes", async ({
    page,
}) => {
    const state = await mockApi(page, {
        job: { ...job("queued"), processed: 0, succeeded: 0, summary: null },
    });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: "Your export is queued" }),
    ).toBeVisible();
    state.job = job("packaging");
    await expect(
        page.getByRole("heading", { name: "Packing your ZIP" }),
    ).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toHaveCount(0);
    state.job = { ...job("failed"), errorCode: "LIMIT_EXCEEDED" };
    await expect(
        page.getByRole("heading", { name: "The export could not finish" }),
    ).toBeVisible();
    await expect(
        page.getByText(/A processing limit was reached/),
    ).toBeVisible();
    state.job = { ...job("failed"), errorCode: "JOB_INTERRUPTED" };
    await page.reload();
    await expect(page.getByText(/The export was interrupted/)).toBeVisible();
    state.job = { ...job("failed"), errorCode: "NO_IMAGES_DOWNLOADED" };
    await page.reload();
    await expect(page.getByText(/None of the image sources/)).toBeVisible();
});

test("admission errors keep selection and permit an explicit retry", async ({
    page,
}) => {
    await mockApi(page);
    await page.goto("/imports/import-1");
    await page.route("**/api/exports", (route) =>
        route.fulfill({
            status: 429,
            contentType: "application/problem+json",
            body: JSON.stringify({ code: "QUEUE_FULL" }),
        }),
    );
    await page
        .getByRole("button", { name: "Export images", exact: true })
        .click();
    await expect(page.getByRole("alert")).toContainText("queue is full");
    await expect(
        page.getByRole("button", { name: "Export images", exact: true }),
    ).toBeEnabled();
    await expect(page.getByText("25 products selected")).toBeVisible();
});

test("mobile long names, expanded preview and keyboard controls fit the viewport", async ({
    page,
}) => {
    await page.setViewportSize({ width: 390, height: 844 });
    const long = structuredClone(preview);
    long.products[0].title = "A".repeat(180);
    long.products[0].handle = "long-handle-".repeat(25);
    await mockApi(page, { preview: long });
    await page.goto("/imports/import-1");
    await page.getByText("Example folder structure", { exact: true }).click();
    expect(
        await page.evaluate(
            () => document.documentElement.scrollWidth <= innerWidth,
        ),
    ).toBe(true);
    await page.getByRole("checkbox", { name: "Select all eligible" }).focus();
    await page.keyboard.press("Space");
    await expect(page.getByText("0 products selected")).toBeVisible();
});
