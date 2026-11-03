import { test, expect } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import { mockApi } from "./fixtures";

test("WCAG AA automated checks cover landing, upload, help, review, result and dialog", async ({
    page,
}) => {
    await mockApi(page);
    await page.emulateMedia({ reducedMotion: "reduce" });
    for (const path of [
        "/",
        "/export",
        "/help",
        "/imports/import-1",
        "/exports/job-1",
    ]) {
        await page.goto(path);
        if (path.startsWith("/imports"))
            await expect(
                page.getByRole("heading", { name: "Choose products" }),
            ).toBeVisible();
        if (path.startsWith("/exports"))
            await expect(
                page.getByRole("button", { name: "Download ZIP" }),
            ).toBeVisible();
        const result = await new AxeBuilder({ page })
            .withTags(["wcag2a", "wcag2aa", "wcag21aa", "wcag22aa"])
            .analyze();
        expect(
            result.violations,
            `${path}: ${JSON.stringify(result.violations.map((v) => ({ id: v.id, nodes: v.nodes.map((n) => n.target) })))}`,
        ).toEqual([]);
    }
    await page
        .getByRole("button", { name: "Delete export", exact: true })
        .click();
    expect(
        (
            await new AxeBuilder({ page })
                .withTags(["wcag2a", "wcag2aa", "wcag21aa", "wcag22aa"])
                .analyze()
        ).violations,
    ).toEqual([]);
    await page.keyboard.press("Tab");
    await expect(
        page
            .getByRole("dialog")
            .getByRole("button", { name: "Delete export", exact: true }),
    ).toBeFocused();
    await page.keyboard.press("Tab");
    await expect(
        page.getByRole("button", { name: "Keep export" }),
    ).toBeFocused();
});

test("session expiry clears stale recovery without resending mutations", async ({
    page,
}) => {
    const state = await mockApi(page);
    await page.goto("/imports/import-1");
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    await page.route("**/api/exports", (route) =>
        route.fulfill({
            status: 401,
            contentType: "application/problem+json",
            body: JSON.stringify({ code: "SESSION_REQUIRED" }),
        }),
    );
    await page.getByRole("button", { name: "Create ZIP", exact: true }).click();
    await expect(
        page.getByRole("heading", { name: "No longer available" }),
    ).toBeVisible();
    await expect(page.getByRole("alert")).toContainText("session has expired");
    await page.getByRole("link", { name: "Upload another CSV" }).click();
    await expect(
        page.getByRole("heading", { name: "Upload your CSV" }),
    ).toBeVisible();
    expect(state.starts).toHaveLength(0);
});

test("cancel submission shows waiting state until the server reports an outcome", async ({
    page,
}) => {
    const { job } = await import("./fixtures");
    const state = await mockApi(page, { job: job("downloading") });
    await page.route("**/api/exports/job-1/cancel", async (route) => {
        await new Promise((resolve) => setTimeout(resolve, 500));
        state.job = { ...job("downloading"), cancelRequested: true };
        await route.fulfill({ status: 204 });
    });
    await page.goto("/exports/job-1");
    const cancelledResponse = page.waitForResponse((response) =>
        response.url().endsWith("/cancel"),
    );
    await page
        .getByRole("button", { name: "Cancel export", exact: true })
        .click();
    await expect(
        page.getByRole("button", { name: "Waiting for cancellation…" }),
    ).toBeDisabled();
    await expect(
        page.getByText(
            "Cancellation requested. Waiting for the server to confirm the final outcome…",
        ),
    ).toBeVisible();
    await expect(
        page.getByRole("heading", { name: "Export cancelled" }),
    ).toHaveCount(0);
    await cancelledResponse;
    state.job = job("cancelled");
    await expect(
        page.getByRole("heading", { name: "Export cancelled" }),
    ).toBeVisible();
});
