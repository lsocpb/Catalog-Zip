import { test, expect } from "@playwright/test";
import { job, mockApi } from "./fixtures";

test("hero demonstrates CSV to folders with no photos inside the archive", async ({
    page,
}) => {
    await page.goto("/");
    await page.emulateMedia({ reducedMotion: "reduce" });
    await expect(page.locator(".landing-demo")).toContainText("products.csv");
    await expect(page.locator(".landing-demo img")).toHaveCount(0);
    await expect(page.locator(".landing-demo")).toContainText(
        "linen-overshirt_01.jpg",
    );
    await expect(page.locator(".landing-demo")).toContainText("README.txt");
    await page.getByRole("button", { name: "Replay" }).click();
    await expect(page.locator(".demo-bottom strong")).toBeVisible();
});

test("review has 10 rows and keeps technical details inside accessible disclosures", async ({
    page,
}) => {
    await mockApi(page);
    await page.goto("/imports/import-1");
    await expect(page.locator(".product-row")).toHaveCount(10);
    await expect(page.getByText("References present")).toHaveCount(0);
    await expect(page.getByText(/27 parsed records/)).not.toBeVisible();
    const notes = page.locator(".diagnostics summary");
    await notes.focus();
    await page.keyboard.press("Enter");
    await expect(page.getByText(/27 parsed records/)).toBeVisible();
    await expect(
        page.locator(".diagnostics").getByText(/LINEN-S, LINEN-M/),
    ).toBeVisible();
    await page.keyboard.press("Space");
    await expect(page.getByText(/27 parsed records/)).not.toBeVisible();
    const scope = page.locator(".selection-explanation");
    await expect(
        scope.getByText(/Select all applies to the entire catalogue/),
    ).not.toBeVisible();
    await scope.locator("summary").click();
    await expect(
        scope.getByText(/Select all applies to the entire catalogue/),
    ).toBeVisible();
    expect(
        await page
            .locator(".review-actions")
            .evaluate((element) => getComputedStyle(element).position),
    ).toBe("sticky");
});

test("result prioritizes actual archive image count and never substitutes source counters or an example plan", async ({
    page,
}) => {
    await mockApi(page, {
        job: { ...job(), summary: { ...job().summary!, archiveImageCount: 8 } },
    });
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("heading", { name: "Your ZIP is ready", exact: true }),
    ).toHaveCount(1);
    await expect(
        page.getByText("8 images in your ZIP", { exact: true }),
    ).toBeVisible();
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    await expect(
        page.getByText("Sources processed", { exact: true }),
    ).not.toBeVisible();
    await expect(page.getByLabel("Example ZIP structure")).toHaveCount(0);
    await expect(page.getByText(/Availability can change between/)).toHaveCount(
        0,
    );
    await page.getByText("Export details", { exact: true }).click();
    await expect(
        page.getByText("Sources processed", { exact: true }),
    ).toBeVisible();
    await expect(page.locator(".source-details")).toContainText("2 / 2");
});

test("a result that becomes unavailable before download offers recovery without reporting completion", async ({
    page,
}) => {
    await mockApi(page);
    await page.goto("/exports/job-1");
    await expect(
        page.getByRole("button", { name: "Download ZIP" }),
    ).toBeVisible();
    await page.route("**/api/exports/job-1", (route) =>
        route.fulfill({
            status: 404,
            contentType: "application/problem+json",
            body: JSON.stringify({ code: "NOT_FOUND" }),
        }),
    );
    await page.getByRole("button", { name: "Download ZIP" }).click();
    await expect(
        page.getByRole("heading", { name: "No longer available" }),
    ).toBeVisible();
    await expect(
        page.getByRole("link", { name: "Upload another CSV" }),
    ).toBeVisible();
    await expect(page.getByText(/Download requested/)).toHaveCount(0);
});

for (const width of [1440, 1920]) {
    test(`readable scale at ${width}px without CSS zoom`, async ({ page }) => {
        await page.setViewportSize({
            width,
            height: width === 1440 ? 900 : 1080,
        });
        await page.goto("/");
        const scale = await page.evaluate(() => ({
            root: getComputedStyle(document.documentElement).fontSize,
            zoom: getComputedStyle(document.body).zoom,
            transform: getComputedStyle(document.body).transform,
            hero: parseFloat(
                getComputedStyle(document.querySelector("h1")!).fontSize,
            ),
            container: document
                .querySelector(".landing-demo")!
                .getBoundingClientRect().width,
            button: document
                .querySelector("main .button.primary")!
                .getBoundingClientRect().height,
        }));
        expect(scale.root).toBe("16px");
        expect(scale.zoom).toBe("1");
        expect(scale.transform).toBe("none");
        expect(scale.hero).toBeGreaterThanOrEqual(72);
        expect(scale.hero).toBeLessThanOrEqual(80);
        expect(scale.container).toBeLessThanOrEqual(890);
        expect(scale.button).toBeGreaterThanOrEqual(44);
    });
}
