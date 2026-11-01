export interface Product {
    productId: string;
    handle: string;
    title: string | null;
    skus: string[];
    hasImages: boolean;
    imageCount: number;
    thumbnailUrl: string | null;
}
export interface Diagnostic {
    severity: string;
    code: string;
    message: string;
    productId: string | null;
    sourceRecord: number | null;
}
export interface Preview {
    importId: string;
    fileName: string;
    expiresAt: string;
    parsedRecordCount: number;
    isPartial: boolean;
    counts: {
        productCount: number;
        galleryReferenceCount: number;
        variantAssociationCount: number;
        imageReferenceCount: number;
        uniqueDownloadSourceCount: number;
        noImageProductCount: number;
    };
    products: Product[];
    diagnostics: Diagnostic[];
}
export type JobState =
    | "queued"
    | "downloading"
    | "packaging"
    | "completed"
    | "completed_with_errors"
    | "failed"
    | "cancelled";
export interface Job {
    jobId: string;
    state: JobState;
    errorCode: string | null;
    sourceCount: number;
    processed: number;
    succeeded: number;
    failed: number;
    receivedBytes: number;
    createdAt: string;
    deadline: string;
    expiresAt: string | null;
    cancelRequested: boolean;
    downloadAvailable: boolean;
    summary: null | {
        archiveImageCount: number;
        isPartialImport: boolean;
        sourceErrorCounts: Record<string, number>;
        cleanupErrors: string[];
    };
}
export interface Attempt {
    importId: string;
    productIds: string[];
    key: string;
}
export class ApiError extends Error {
    constructor(
        public code: string,
        public status = 0,
    ) {
        super(code);
    }
}
export async function request<T>(
    path: string,
    init: RequestInit = {},
): Promise<T> {
    let response: Response;
    try {
        response = await fetch(path, {
            ...init,
            credentials: "same-origin",
            cache: "no-store",
            headers: {
                ...(init.method && init.method !== "GET"
                    ? { "X-CatalogZip-Request": "1" }
                    : {}),
                ...init.headers,
            },
        });
    } catch (error) {
        if (error instanceof DOMException && error.name === "AbortError")
            throw error;
        throw new ApiError("NETWORK_ERROR");
    }
    if (!response.ok) {
        const body = await response.json().catch(() => ({}));
        throw new ApiError(body.code ?? "SERVER_ERROR", response.status);
    }
    return response.status === 204 ? (undefined as T) : response.json();
}
export const bootstrap = (signal?: AbortSignal) =>
    request<void>("/api/session", { signal });
export const getImport = (id: string, signal?: AbortSignal) =>
    request<Preview>(`/api/imports/${encodeURIComponent(id)}`, { signal });
export interface ArchiveContents {
    fileName: string;
    archiveBytes: number;
    folders: {
        productId: string;
        title: string;
        name: string;
        files: {
            id: string;
            name: string;
            path: string;
            bytes: number;
            imageUrl: string;
        }[];
    }[];
    reports: { name: string; bytes: number }[];
    noImageProductCount: number;
}
export function formatBytes(bytes: number) {
    if (bytes < 1000) return `${bytes} B`;
    if (bytes < 1_000_000) return `${(bytes / 1000).toFixed(1)} kB`;
    return `${(bytes / 1_000_000).toFixed(1)} MB`;
}
export const getContents = (id: string, signal?: AbortSignal) =>
    request<ArchiveContents>(
        `/api/exports/${encodeURIComponent(id)}/contents`,
        { signal },
    );
const acceptedStatusUrls = new Map<string, string>();
export const getJob = (id: string, signal?: AbortSignal) =>
    request<Job>(
        acceptedStatusUrls.get(id) ?? `/api/exports/${encodeURIComponent(id)}`,
        { signal },
    );
export const terminal = (job: Job) =>
    ["completed", "completed_with_errors", "failed", "cancelled"].includes(
        job.state,
    );
export async function upload(file: File) {
    const body = new FormData();
    body.append("file", file);
    return request<Preview>("/api/imports", { method: "POST", body });
}
export const start = async (attempt: Attempt) => {
    const accepted = await request<{ jobId: string; statusUrl: string }>(
        "/api/exports",
        {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                "Idempotency-Key": attempt.key,
            },
            body: JSON.stringify({
                importId: attempt.importId,
                productIds: attempt.productIds,
            }),
        },
    );
    // Follow the admitted status URL. Route recovery after refresh uses the documented canonical endpoint.
    if (
        accepted.statusUrl ===
        `/api/exports/${encodeURIComponent(accepted.jobId)}`
    ) {
        acceptedStatusUrls.set(accepted.jobId, accepted.statusUrl);
    } else throw new ApiError("INVALID_RESPONSE");
    return accepted;
};
export const mutate = (path: string, method: "POST" | "DELETE") =>
    request<void>(path, { method });
const messages: Record<string, string> = {
    INVALID_CSV:
        "This CSV could not be read. Check its headers and quoting, or export a fresh Shopify CSV.",
    UNSUPPORTED_ENCODING:
        "Use a UTF-8 CSV. Export the file again with UTF-8 encoding.",
    INVALID_UPLOAD: "The file upload was incomplete. Choose the CSV again.",
    LIMIT_EXCEEDED:
        "A processing limit was reached. Try a smaller CSV or select fewer products. See Help for all limits.",
    NO_EXPORTABLE_IMAGES:
        "This selection has no supported image sources. Choose products with Shopify CDN image references.",
    INVALID_SELECTION: "Choose at least one product from this import.",
    ACTIVE_JOB:
        "An export is already active in this session. Return to it and wait for completion or cancel it.",
    IMPORT_IN_USE:
        "This import is still used by an active export. Wait for it to finish.",
    QUEUE_FULL: "The export queue is full. Wait a moment, then try again.",
    RATE_LIMITED: "Too many export requests. Please wait before trying again.",
    STORAGE_LIMIT:
        "There is not enough processing storage available. Please try again later.",
    IMPORT_LIMIT:
        "The import limit was reached. Remove an unused import or wait for it to expire.",
    UPLOAD_BUSY: "Other files are being processed. Please try again shortly.",
    SESSION_LIMIT: "Session capacity has been reached. Please try again later.",
    SESSION_REQUIRED:
        "Your session has expired. Start a new session and upload the CSV again.",
    NOT_FOUND:
        "This resource is unavailable. It may have expired, been deleted, or belong to another browser session.",
    JOB_EXPIRED:
        "This result is no longer available. Upload your CSV to start a new export.",
    CSRF_REJECTED:
        "The request could not be verified. Reload this page on the configured HTTPS address.",
    IDEMPOTENCY_CONFLICT:
        "This request conflicts with an earlier export. Reload to recover the existing request.",
    DOWNLOAD_LIMIT:
        "Too many downloads are active. Wait for one to finish and try again.",
    NETWORK_ERROR:
        "The connection was interrupted. Check your connection and try again.",
    NO_IMAGES_DOWNLOADED:
        "None of the image sources could be downloaded. No ZIP was created.",
    JOB_INTERRUPTED:
        "The export was interrupted. No downloadable ZIP was kept.",
    ARTIFACT_MISSING: "The archive is no longer available. Start a new export.",
};
export function errorText(error: unknown) {
    return error instanceof ApiError
        ? (messages[error.code] ??
              `The request could not be completed (${error.code}). Please try again.`)
        : "Something went wrong. Please try again.";
}
