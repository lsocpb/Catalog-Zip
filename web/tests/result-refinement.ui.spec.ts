import { test, expect } from "@playwright/test";
import { mockApi } from "./fixtures";

test("folder filtering resets pagination and image dialog restores focus", async ({
    page,
}) => {
    await mockApi(page);
    const files = Array.from({ length: 14 }, (_, i) => ({
        id: i.toString(16).padStart(64, "0"),
        name: `image-${i}.png`,
        path: `products/long/image-${i}.png`,
        bytes: 10,
        imageUrl: `/api/exports/job-1/images/${i.toString(16).padStart(64, "0")}`,
    }));
    await page.route("**/api/exports/job-1/contents", (route) =>
        route.fulfill({
            json: {
                fileName: "Framepack.zip",
                noImageProductCount: 1,
                reports: [],
                folders: [
                    {
                        productId: "p1",
                        title: "Long product",
                        name: "long",
                        files,
                    },
                    {
                        productId: "p2",
                        title: "Other product",
                        name: "other",
                        files: [{ ...files[0], id: "f".repeat(64) }],
                    },
                ],
            },
        }),
    );
    await page.goto("/exports/job-1");
    await expect(page.getByText("1–12 of 15")).toBeVisible();
    await page.getByRole("button", { name: "Next", exact: true }).click();
    await expect(page.getByText("13–15 of 15")).toBeVisible();
    await page.getByRole("button", { name: "other/" }).click();
    await expect(page.locator(".result-gallery figure")).toHaveCount(1);
    await expect(
        page.getByText("Other product", { exact: true }).first(),
    ).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Previous", exact: true }),
    ).toHaveCount(0);
    await page.getByRole("button", { name: "All images", exact: true }).click();
    await expect(page.getByText("1–12 of 15")).toBeVisible();
    const thumb = page.getByRole("button", {
        name: "View Long product, image 1",
        exact: true,
    });
    await thumb.click();
    await expect(page.getByRole("dialog")).toContainText("image-0.png");
    await expect(page.getByRole("alert")).toContainText("image is unavailable");
    await page.keyboard.press("Escape");
    await expect(thumb).toBeFocused();
});
