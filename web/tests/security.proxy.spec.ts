import { test, expect } from "@playwright/test";
import { importFile } from "./fixtures";

test("Vite preserves HTTPS cookies and exact browser Origin through the secure proxy", async ({
    page,
    context,
}) => {
    const failed: string[] = [];
    page.on("requestfailed", (request) => {
        if (request.failure()?.errorText !== "net::ERR_ABORTED")
            failed.push(request.url());
    });
    await page.goto("/export");
    const imported = page.waitForResponse(
        (response) =>
            response.url().endsWith("/api/imports") &&
            response.request().method() === "POST",
    );
    await importFile(page, "Handle,Title,Image Src\nproxy,Proxy product,");
    const response = await imported;
    expect(response.status()).toBe(201);
    expect((await response.request().allHeaders()).origin).toBe(
        "https://localhost:5173",
    );
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    expect(
        (await context.cookies()).find(
            (cookie) => cookie.name === "__Host-CatalogZip",
        ),
    ).toMatchObject({ secure: true, httpOnly: true, sameSite: "Lax" });
    expect(await page.evaluate(() => document.cookie)).not.toContain(
        "__Host-CatalogZip",
    );
    await page.reload();
    await expect(
        page.getByRole("heading", { name: "Choose products" }),
    ).toBeVisible();
    const wrong = await context.request.post("/api/exports", {
        headers: {
            Origin: "https://foreign.example",
            "X-CatalogZip-Request": "1",
        },
        data: {},
    });
    expect(wrong.status()).toBe(403);
    expect((await wrong.json()).code).toBe("CSRF_REJECTED");
    const missing = await context.request.get("/api/unknown");
    expect(missing.status()).toBe(404);
    expect(missing.headers()["content-type"]).toContain(
        "application/problem+json",
    );
    expect(failed).toEqual([]);
});
