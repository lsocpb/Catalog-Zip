import { test, expect } from "@playwright/test";
import { readFile } from "node:fs/promises";
import { unzipSync, strFromU8 } from "fflate";
import { importFile } from "./fixtures";

test("real HTTPS API: Landing → CSV → review → export → native ZIP download and deletion", async ({
    page,
    context,
}) => {
    const errors: string[] = [];
    page.on("pageerror", (error) => errors.push(error.message));
    await page.goto("/");
    await page.getByRole("link", { name: "Upload your CSV" }).first().click();
    await importFile(page);
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    const cookies = await context.cookies();
    const session = cookies.find((c) => c.name === "__Host-CatalogZip");
    expect(session).toMatchObject({
        secure: true,
        httpOnly: true,
        sameSite: "Lax",
    });
    expect(await page.evaluate(() => document.cookie)).not.toContain(
        "__Host-CatalogZip",
    );
    await page.reload();
    await expect(page.getByText("1 product selected")).toBeVisible();
    await expect
        .poll(() =>
            page
                .locator(".product-row img")
                .evaluateAll(
                    (images) =>
                        images.length === 1 &&
                        images.every(
                            (image) =>
                                (image as HTMLImageElement).naturalWidth > 0,
                        ),
                ),
        )
        .toBe(true);
    await page.getByRole("button", { name: "Create ZIP", exact: true }).click();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    await page.reload();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    const downloadPromise = page.waitForEvent("download");
    await page
        .locator(".result-download")
        .getByRole("button", { name: "Download ZIP" })
        .click();
    const download = await downloadPromise;
    const displayedName = await page
        .locator(".result-heading .quiet")
        .innerText();
    expect(download.suggestedFilename()).toMatch(
        /^framepack-export-\d{4}-\d{2}-\d{2}\.zip$/,
    );
    expect(download.suggestedFilename()).toBe(displayedName);
    expect(await download.failure()).toBeNull();
    const zip = unzipSync(await readFile((await download.path())!));
    const contents = await page.request.get(
        `${new URL(page.url()).pathname.replace("/exports/", "/api/exports/")}/contents`,
    );
    const index = await contents.json();
    expect(index.fileName).toBe(displayedName);
    expect(
        [
            ...index.folders.flatMap((folder: { files: { path: string }[] }) =>
                folder.files.map((file) => file.path),
            ),
            ...index.reports.map((report: { name: string }) => report.name),
        ].sort(),
    ).toEqual(Object.keys(zip).sort());
    await expect(page.getByLabel("Actual ZIP contents")).toContainText(
        "linen-overshirt_01.png",
    );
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
                                (image as HTMLImageElement).naturalWidth > 0,
                        ),
                ),
        )
        .toBe(true);
    expect(Object.keys(zip).sort()).toEqual([
        "README.txt",
        "errors.csv",
        "manifest.csv",
        "products/linen-overshirt/linen-overshirt_01.png",
    ]);
    expect([
        ...zip["products/linen-overshirt/linen-overshirt_01.png"].slice(0, 8),
    ]).toEqual([137, 80, 78, 71, 13, 10, 26, 10]);
    expect(strFromU8(zip["manifest.csv"])).toContain("downloaded");
    expect(strFromU8(zip["manifest.csv"])).toContain(
        "products/linen-overshirt/linen-overshirt_01.png",
    );
    await page
        .getByRole("button", { name: "Delete export", exact: true })
        .click();
    await page
        .getByRole("dialog")
        .getByRole("button", { name: "Delete export", exact: true })
        .click();
    await expect(
        page.getByRole("heading", { name: "Export deleted" }),
    ).toBeVisible();
    expect(errors).toEqual([]);
});

test("real API rejects invalid CSV and all-no-image selection", async ({
    page,
}) => {
    await page.goto("/export");
    await importFile(page, "unrecognized,headers\nx,y");
    await expect(page.getByRole("alert")).toContainText(
        "This CSV could not be read",
    );
    await importFile(page, "Handle,Title,Image Src\nempty,Empty product,");
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    await page.getByRole("checkbox", { name: "Include Empty product" }).check();
    await expect(
        page.getByRole("button", { name: "Create ZIP", exact: true }),
    ).toBeDisabled();
});

test("real partial result includes good image and a 404 report", async ({
    page,
}) => {
    await page.goto("/export");
    await importFile(
        page,
        "Handle,Title,Image Src,Image Position\nlinen,Linen,https://cdn.shopify.com/good,1\nlinen,Linen,https://cdn.shopify.com/bad,2\nempty,No image,,",
    );
    await page.getByRole("checkbox", { name: "Include No image" }).check();
    await page.getByRole("button", { name: "Create ZIP", exact: true }).click();
    await expect(
        page.getByRole("heading", { name: "Your ZIP is ready" }),
    ).toBeVisible();
    await page.getByText("View error details", { exact: true }).click();
    await expect(page.getByText("HTTP_ERROR", { exact: true })).toBeVisible();
    const downloadPromise = page.waitForEvent("download");
    await page
        .locator(".result-download")
        .getByRole("button", { name: "Download ZIP" })
        .click();
    const downloaded = await downloadPromise;
    const zip = unzipSync(await readFile((await downloaded.path())!));
    expect(strFromU8(zip["errors.csv"])).toContain("HTTP_ERROR");
    expect(strFromU8(zip["manifest.csv"])).toContain("no_image");
});

test("real cancellation and refresh preserve backend terminal state", async ({
    page,
}) => {
    await page.goto("/export");
    await importFile(
        page,
        "Handle,Title,Image Src\nslow,Slow product,https://cdn.shopify.com/slow",
    );
    await page.getByRole("button", { name: "Create ZIP", exact: true }).click();
    await page
        .getByRole("button", { name: "Cancel export", exact: true })
        .click();
    await expect(
        page.getByRole("heading", { name: "Export cancelled" }),
    ).toBeVisible();
    await page.reload();
    await expect(
        page.getByRole("heading", { name: "Export cancelled" }),
    ).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toHaveCount(0);
});

test("production serves deep routes while API misses remain problem JSON and CSRF stays enforced", async ({
    page,
    request,
}) => {
    await page.goto("/help");
    await page.reload();
    await expect(page.getByRole("heading", { level: 1 })).toContainText(
        "A little help",
    );
    const session = await request.get("/api/session");
    expect(session.status()).toBe(204);
    const missing = await request.get("/api/not-an-endpoint");
    expect(missing.status()).toBe(404);
    expect(missing.headers()["content-type"]).toContain(
        "application/problem+json",
    );
    expect((await missing.json()).code).toBe("NOT_FOUND");
    const rejected = await request.post("/api/exports", { data: {} });
    expect(rejected.status()).toBe(403);
    expect((await rejected.json()).code).toBe("CSRF_REJECTED");
});
