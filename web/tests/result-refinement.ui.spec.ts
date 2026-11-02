import { test, expect } from "@playwright/test";
import { mockApi } from "./fixtures";

test("18 images appear in real product groups without pagination, search and Quick Look work", async ({
    page,
}) => {
    await mockApi(page);
    const files = Array.from({ length: 18 }, (_, i) => ({
        id: i.toString(16).padStart(64, "0"),
        name: `very-long-file-name-${i.toString().padStart(2, "0")}.png`,
        path: `products/long/very-long-file-name-${i.toString().padStart(2, "0")}.png`,
        bytes: 100,
        imageUrl: `/api/exports/job-1/images/${i.toString(16).padStart(64, "0")}`,
    }));
    await page.route("**/api/exports/job-1/contents", (route) =>
        route.fulfill({
            json: {
                fileName: "example.zip",
                archiveBytes: 1800000,
                noImageProductCount: 1,
                reports: [
                    { name: "manifest.csv", bytes: 100 },
                    { name: "errors.csv", bytes: 100 },
                    { name: "README.txt", bytes: 100 },
                ],
                folders: [
                    {
                        productId: "p1",
                        title: "Linen product",
                        name: "linen",
                        files: files.slice(0, 14),
                    },
                    {
                        productId: "p2",
                        title: "Canvas product",
                        name: "canvas",
                        files: files.slice(14),
                    },
                ],
            },
        }),
    );
    await page.goto("/exports/job-1");
    await expect(page.locator(".product-group")).toHaveCount(2);
    await expect(page.locator(".grouped-gallery figure")).toHaveCount(18);
    await expect(
        page.getByRole("button", { name: /Download ZIP · 1.8 MB/ }),
    ).toBeVisible();
    await expect(page.getByText("Also included")).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Next", exact: true }),
    ).toHaveCount(0);
    await page.getByLabel("Search contents").fill("canvas");
    await expect(page.locator(".grouped-gallery figure")).toHaveCount(4);
    await page.getByLabel("Search contents").fill("does-not-exist");
    await expect(
        page.getByText("No matching products or files. Try another search."),
    ).toBeVisible();
    await page.getByLabel("Search contents").fill("file-name-01");
    await expect(page.locator(".grouped-gallery figure")).toHaveCount(1);
    const thumb = page.getByRole("button", {
        name: "View Linen product, image 2",
        exact: true,
    });
    await thumb.focus();
    await page.keyboard.press("Space");
    await expect(page.getByRole("dialog")).toContainText(
        "very-long-file-name-01.png",
    );
    await expect(page.getByRole("alert")).toContainText("image is unavailable");
    await page.keyboard.press("Escape");
    await expect(thumb).toBeFocused();
    await page.getByLabel("Search contents").fill("");
    await page.setViewportSize({ width: 390, height: 844 });
    await page.locator(".included-reports").scrollIntoViewIfNeeded();
    const sticky = page.getByRole("region", { name: "Download export" });
    await expect(sticky).toBeVisible();
    const mainDownload = page.locator(".result-download button");
    await expect(mainDownload).not.toHaveAttribute("tabindex", "-1");
    await expect(mainDownload).not.toHaveAttribute("aria-hidden", "true");
    await page.getByLabel("Search contents").focus();
    await page.keyboard.press("Shift+Tab");
    await expect(mainDownload).toBeFocused();
    await page.locator(".result-download").scrollIntoViewIfNeeded();
    await expect(sticky).toHaveCount(0);
    await mainDownload.focus();
    await expect(mainDownload).toBeFocused();
    await page.keyboard.press("Tab");
    await page.keyboard.press("Shift+Tab");
    await expect(mainDownload).toBeFocused();
});
