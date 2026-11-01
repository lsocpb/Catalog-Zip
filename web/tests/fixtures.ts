import { expect, type Page } from "@playwright/test";
import type { Job, Preview } from "../src/api";

export const preview: Preview = {
    importId: "import-1",
    fileName: "sample-products.csv",
    expiresAt: new Date(Date.now() + 3600000).toISOString(),
    parsedRecordCount: 27,
    isPartial: false,
    counts: {
        productCount: 26,
        galleryReferenceCount: 25,
        variantAssociationCount: 2,
        imageReferenceCount: 27,
        uniqueDownloadSourceCount: 25,
        noImageProductCount: 1,
    },
    products: Array.from({ length: 26 }, (_, i) => ({
        productId: `p${i}`,
        title:
            i === 0
                ? "Linen Overshirt"
                : i === 25
                  ? "Product without images"
                  : `Product ${i}`,
        handle: `product-${i}`,
        skus: i === 0 ? ["LINEN-S", "LINEN-M"] : [],
        hasImages: i !== 25,
        imageCount: i === 25 ? 0 : 1,
        thumbnailUrl: null,
    })),
    diagnostics: [
        {
            severity: "warning",
            code: "NO_IMAGES",
            message: "A product has no image references.",
            productId: "p25",
            sourceRecord: null,
        },
    ],
};
export function job(state: Job["state"] = "completed"): Job {
    return {
        jobId: "job-1",
        state,
        errorCode: null,
        sourceCount: 2,
        processed: 2,
        succeeded: 2,
        failed: 0,
        receivedBytes: 136,
        createdAt: new Date().toISOString(),
        deadline: new Date(Date.now() + 600000).toISOString(),
        expiresAt: new Date(Date.now() + 3600000).toISOString(),
        cancelRequested: false,
        downloadAvailable:
            state === "completed" || state === "completed_with_errors",
        summary: {
            archiveImageCount: 2,
            isPartialImport: false,
            sourceErrorCounts: {},
            cleanupErrors: [],
        },
    };
}
export async function mockApi(
    page: Page,
    options: {
        preview?: Preview;
        job?: Job;
        unavailable?: boolean;
        invalid?: boolean;
        dropStart?: boolean;
        deleteFailure?: boolean;
    } = {},
) {
    const data = {
        preview: structuredClone(options.preview ?? preview),
        job: options.job ?? job(),
        starts: [] as { key: string; body: unknown }[],
        cancelled: false,
        deletes: 0,
        statusCalls: 0,
    };
    await page.route("**/api/**", async (route) => {
        const request = route.request();
        const path = new URL(request.url()).pathname;
        const method = request.method();
        const reply = (body: unknown, status = 200) =>
            route.fulfill({
                status,
                contentType: "application/json",
                body: JSON.stringify(body),
            });
        if (method !== "GET")
            expect(request.headers()["x-catalogzip-request"]).toBe("1");
        if (path === "/api/session") return route.fulfill({ status: 204 });
        if (path.endsWith("/contents"))
            return options.unavailable
                ? reply({ code: "NOT_FOUND" }, 404)
                : reply({
                      fileName: `framepack-export-${new Date(data.job.createdAt).toISOString().slice(0, 10)}.zip`,
                      noImageProductCount: 0,
                      archiveBytes: 1250000,
                      folders: [
                          {
                              productId: "p0",
                              title: "Linen Overshirt",
                              name: "linen-overshirt",
                              files: [
                                  {
                                      id: "a".repeat(64),
                                      name: "linen-overshirt_01.png",
                                      path: "products/linen-overshirt/linen-overshirt_01.png",
                                      bytes: 68,
                                      imageUrl: `/api/exports/job-1/images/${"a".repeat(64)}`,
                                  },
                              ],
                          },
                      ],
                      reports: [
                          { name: "manifest.csv", bytes: 100 },
                          { name: "errors.csv", bytes: 50 },
                          { name: "README.txt", bytes: 100 },
                      ],
                  });
        if (path.includes("/images/") || path.endsWith("/preview"))
            return route.fulfill({ status: 404 });
        if (path === "/api/imports" && method === "POST")
            return options.invalid
                ? reply({ code: "INVALID_CSV" }, 400)
                : reply(data.preview, 201);
        if (path.startsWith("/api/imports/"))
            return method === "DELETE"
                ? route.fulfill({ status: 204 })
                : reply(data.preview);
        if (path === "/api/exports" && method === "POST") {
            data.starts.push({
                key: request.headers()["idempotency-key"],
                body: request.postDataJSON(),
            });
            if (options.dropStart && data.starts.length === 1)
                return route.abort("connectionreset");
            return reply(
                {
                    jobId: data.job.jobId,
                    statusUrl: `/api/exports/${data.job.jobId}`,
                },
                202,
            );
        }
        if (path.endsWith("/cancel")) {
            data.cancelled = true;
            data.job = { ...job("cancelled"), errorCode: "JOB_INTERRUPTED" };
            return route.fulfill({ status: 204 });
        }
        if (method === "DELETE") {
            data.deletes++;
            return options.deleteFailure && data.deletes === 1
                ? reply({ code: "INTERNAL_ERROR" }, 500)
                : route.fulfill({ status: 204 });
        }
        data.statusCalls++;
        return options.unavailable
            ? reply({ code: "NOT_FOUND" }, 404)
            : reply(data.job);
    });
    return data;
}
export async function importFile(
    page: Page,
    csv = "Handle,Title,Image Src,Image Position\nlinen-overshirt,Linen Overshirt,https://cdn.shopify.com/good,1",
) {
    await page.getByLabel("Choose Shopify CSV").setInputFiles({
        name: "products.csv",
        mimeType: "text/csv",
        buffer: Buffer.from(csv),
    });
}
