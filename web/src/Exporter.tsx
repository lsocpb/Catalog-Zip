import { useEffect, useRef, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import {
    ArrowLeft,
    ArrowRight,
    Check,
    CircleCheck,
    Download,
    FileText,
    FolderUp,
    LoaderCircle,
    Search,
    Trash2,
} from "lucide-react";
import * as api from "./api";
import type { Attempt, Job, Preview } from "./api";
import { ArchivePreview, Checkbox, Dialog, Notice } from "./components";
import { readStored, store } from "./storage";

function remember(path: string | null) {
    store("framepack-context", path);
}
function unavailable(error: unknown) {
    return error instanceof api.ApiError && [401, 404].includes(error.status);
}
function isAborted(error: unknown) {
    return error instanceof DOMException && error.name === "AbortError";
}
function clearImport(id: string) {
    store(`selection:${id}`, null);
    store(`attempt:${id}`, null);
}

export function Exporter({
    mode,
    onTerminal,
}: {
    mode: "upload" | "review" | "job";
    onTerminal?: (id: string) => void;
}) {
    const { id } = useParams();
    // Keyed by route in main.tsx: older responses cannot change a newer resource.
    return mode === "upload" ? (
        <Upload />
    ) : mode === "review" ? (
        <Review key={id} id={id!} />
    ) : (
        <JobView key={id} id={id!} onTerminal={onTerminal} />
    );
}

function Upload() {
    const navigate = useNavigate();
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [drag, setDrag] = useState(false);
    const lock = useRef(false);
    const mounted = useRef(true);
    const input = useRef<HTMLInputElement>(null);
    useEffect(() => {
        mounted.current = true;
        const context = readStored<string>("framepack-context");
        if (context && /^\/(imports|exports)\/[a-zA-Z0-9-]+$/.test(context))
            navigate(context, { replace: true });
        return () => {
            mounted.current = false;
        };
    }, [navigate]);
    async function choose(file?: File) {
        if (!file || lock.current) return;
        if (!file.name.toLowerCase().endsWith(".csv")) {
            setError("Choose a .csv file exported from Shopify.");
            return;
        }
        if (file.size > 5 * 1024 * 1024) {
            setError(
                "This file is larger than 5 MiB. Export a smaller selection of products.",
            );
            return;
        }
        if (!file.size) {
            setError(
                "This file is empty. Choose a CSV containing your products.",
            );
            return;
        }
        lock.current = true;
        setBusy(true);
        setError(null);
        try {
            await api.bootstrap();
            const preview = await api.upload(file);
            const path = `/imports/${preview.importId}`;
            if (mounted.current) {
                remember(path);
                navigate(path);
            }
        } catch (failure) {
            if (mounted.current) setError(api.errorText(failure));
        } finally {
            lock.current = false;
            if (mounted.current) setBusy(false);
        }
    }
    return (
        <div className="upload-page narrow">
            <div className="page-intro">
                <h1>Upload your Shopify CSV</h1>
                <p className="lead">
                    Choose a product export to collect its images in one ZIP.
                </p>
            </div>
            <div
                className={`dropzone panel ${drag ? "dragging" : ""}`}
                aria-busy={busy}
                onDragOver={(event) => {
                    event.preventDefault();
                    if (!busy) setDrag(true);
                }}
                onDragLeave={() => setDrag(false)}
                onDrop={(event) => {
                    event.preventDefault();
                    setDrag(false);
                    if (event.dataTransfer.files.length !== 1)
                        setError("Drop one CSV file at a time.");
                    else void choose(event.dataTransfer.files[0]);
                }}
            >
                <div className="upload-symbol" aria-hidden="true">
                    <FolderUp size={56} strokeWidth={1.25} />
                    <span>CSV</span>
                </div>
                <h2>
                    {busy ? "Reading your catalogue…" : "Drop your CSV here"}
                </h2>
                <p>
                    {busy
                        ? "Uploading and checking the file. Image downloads have not started."
                        : "Or choose a file from your computer."}
                </p>
                <input
                    ref={input}
                    id="csv-file"
                    className="visually-hidden"
                    tabIndex={-1}
                    type="file"
                    accept=".csv,text/csv"
                    disabled={busy}
                    aria-label="Choose Shopify CSV"
                    aria-describedby={error ? "upload-error" : "upload-limits"}
                    aria-invalid={!!error}
                    onChange={(event) => {
                        const file = event.currentTarget.files?.[0];
                        event.currentTarget.value = "";
                        void choose(file);
                    }}
                />
                <button
                    className="button primary"
                    disabled={busy}
                    onClick={() => input.current?.click()}
                >
                    {busy ? (
                        <LoaderCircle className="spin" size={18} />
                    ) : (
                        <FolderUp size={18} />
                    )}
                    {busy ? "Processing CSV…" : "Choose CSV"}
                </button>
                <p id="upload-limits" className="quiet">
                    UTF-8 CSV · Up to 5 MiB · 10,000 records
                </p>
            </div>
            {error && (
                <div id="upload-error">
                    <Notice error>{error}</Notice>
                </div>
            )}
            <div className="upload-help">
                <Link to="/help#shopify">
                    How to export a CSV from Shopify <ArrowRight size={15} />
                </Link>
                <p>Processed on the server. No Shopify login required.</p>
                <Link className="quiet" to="/help#privacy">
                    Temporary storage & deletion
                </Link>
            </div>
        </div>
    );
}

function Review({ id }: { id: string }) {
    const navigate = useNavigate();
    const [preview, setPreview] = useState<Preview | null>(null);
    const [selected, setSelected] = useState<Set<string>>(new Set());
    const [query, setQuery] = useState("");
    const [page, setPage] = useState(0);
    const [busy, setBusy] = useState<string | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [missing, setMissing] = useState(false);
    const [attempt, setAttempt] = useState<Attempt | null>(() =>
        readStored<Attempt>(`attempt:${id}`),
    );
    const [reload, setReload] = useState(0);
    const lock = useRef(false);
    useEffect(() => {
        const controller = new AbortController();
        async function load() {
            try {
                await api.bootstrap(controller.signal);
                const result = await api.getImport(id, controller.signal);
                const previous = readStored<string[]>(`selection:${id}`);
                const ids = new Set(result.products.map((p) => p.productId));
                setSelected(
                    new Set(
                        previous
                            ? previous.filter((p) => ids.has(p))
                            : result.products
                                  .filter((p) => p.hasImages)
                                  .map((p) => p.productId),
                    ),
                );
                setPreview(result);
                setError(null);
                remember(`/imports/${id}`);
            } catch (failure) {
                if (isAborted(failure)) return;
                setError(api.errorText(failure));
                if (unavailable(failure)) {
                    setMissing(true);
                    remember(null);
                    clearImport(id);
                }
            }
        }
        void load();
        return () => controller.abort();
    }, [id, reload]);
    function selection(next: Set<string>) {
        setSelected(next);
        store(`selection:${id}`, [...next]);
    }
    async function exportImages() {
        if (lock.current || !preview) return;
        lock.current = true;
        setBusy("export");
        setError(null);
        const current = attempt ?? {
            importId: id,
            productIds: [...selected].sort(),
            key: crypto.randomUUID(),
        };
        setAttempt(current);
        store(`attempt:${id}`, current);
        try {
            const accepted = await api.start(current);
            store(`attempt:${id}`, null);
            remember(accepted.statusUrl.replace("/api", ""));
            navigate(`/exports/${accepted.jobId}`, { replace: true });
        } catch (failure) {
            setError(api.errorText(failure));
            // A transport/server failure can follow acceptance. Freeze the payload and retry with its original key.
            if (
                failure instanceof api.ApiError &&
                failure.status >= 400 &&
                failure.status < 500 &&
                ![401, 403].includes(failure.status)
            ) {
                setAttempt(null);
                store(`attempt:${id}`, null);
            }
            if (unavailable(failure)) {
                setMissing(true);
                remember(null);
                clearImport(id);
            }
        } finally {
            lock.current = false;
            setBusy(null);
        }
    }
    async function replace() {
        if (lock.current || attempt) return;
        lock.current = true;
        setBusy("replace");
        setError(null);
        try {
            await api.mutate(`/api/imports/${id}`, "DELETE");
            clearImport(id);
            remember(null);
            navigate("/export");
        } catch (failure) {
            if (unavailable(failure)) {
                clearImport(id);
                remember(null);
                navigate("/export");
            } else setError(api.errorText(failure));
        } finally {
            lock.current = false;
            setBusy(null);
        }
    }
    if (missing) return <Unavailable message={error!} />;
    if (!preview)
        return (
            <div className="narrow loading-page">
                <h1>Loading your catalogue</h1>
                {error ? (
                    <>
                        <Notice error>{error}</Notice>
                        <button
                            className="button"
                            onClick={() => setReload((x) => x + 1)}
                        >
                            Try again
                        </button>
                    </>
                ) : (
                    <p role="status">Reading your saved import…</p>
                )}
            </div>
        );
    const eligible = preview.products.filter((p) => p.hasImages);
    const eligibleSelected = eligible.filter((p) =>
        selected.has(p.productId),
    ).length;
    const filtered = preview.products.filter((p) =>
        [p.title, p.handle, ...p.skus]
            .join(" ")
            .toLowerCase()
            .includes(query.toLowerCase()),
    );
    const pages = Math.max(1, Math.ceil(filtered.length / 20));
    const currentPage = Math.min(page, pages - 1);
    const shown = filtered.slice(currentPage * 20, currentPage * 20 + 20);
    const selectedWithImages = preview.products.filter(
        (p) => p.hasImages && selected.has(p.productId),
    ).length;
    return (
        <div className="export-page container">
            <div className="page-intro">
                <h1>Choose products</h1>
                <p className="lead">
                    Choose the products whose images you want to download.
                </p>
            </div>
            <section
                className="import-summary panel"
                aria-label="Catalogue summary"
            >
                <FileText size={24} />
                <strong>Imported catalogue</strong>
                <div>
                    {preview.counts.productCount}{" "}
                    {preview.counts.productCount === 1 ? "product" : "products"}{" "}
                    <span>·</span> {preview.counts.uniqueDownloadSourceCount}{" "}
                    unique image{" "}
                    {preview.counts.uniqueDownloadSourceCount === 1
                        ? "URL"
                        : "URLs"}{" "}
                    <span>·</span> {preview.counts.noImageProductCount} without
                    images
                </div>
                <button
                    className="text-button"
                    disabled={!!busy || !!attempt}
                    onClick={() => void replace()}
                >
                    {busy === "replace" ? "Replacing…" : "Replace file"}
                </button>
            </section>
            <p className="quiet catalogue-counts">
                {preview.parsedRecordCount} parsed records ·{" "}
                {preview.counts.imageReferenceCount} image references (
                {preview.counts.galleryReferenceCount} gallery,{" "}
                {preview.counts.variantAssociationCount} variant associations)
            </p>
            {preview.isPartial && (
                <Notice>
                    Some records were skipped. Review the catalogue notes before
                    continuing.
                </Notice>
            )}
            {preview.diagnostics.length > 0 && (
                <details className="diagnostics panel">
                    <summary>
                        {preview.diagnostics.length} catalogue notes
                    </summary>
                    <ul>
                        {preview.diagnostics.map((d, i) => (
                            <li key={i}>
                                <code>{d.code}</code> {d.message}
                                {d.sourceRecord
                                    ? ` · Record ${d.sourceRecord}`
                                    : ""}
                            </li>
                        ))}
                    </ul>
                </details>
            )}
            {error && <Notice error>{error}</Notice>}
            {attempt && (
                <Notice>
                    An export request is pending confirmation. Retry it with the
                    same selection to recover its result safely.
                </Notice>
            )}
            <section
                className="product-list panel"
                aria-label="Product selection"
            >
                <div className="list-toolbar">
                    <label className="search">
                        <Search size={18} />
                        <span className="visually-hidden">Search products</span>
                        <input
                            type="search"
                            placeholder="Search name, handle or SKU"
                            value={query}
                            onChange={(event) => {
                                setQuery(event.target.value);
                                setPage(0);
                            }}
                        />
                    </label>
                    <div className="selection-tools">
                        <label>
                            <Checkbox
                                checked={
                                    eligible.length > 0 &&
                                    eligibleSelected === eligible.length
                                }
                                mixed={
                                    eligibleSelected > 0 &&
                                    eligibleSelected < eligible.length
                                }
                                disabled={
                                    !!busy || !!attempt || !eligible.length
                                }
                                onChange={() => {
                                    const next = new Set(selected);
                                    if (eligibleSelected === eligible.length)
                                        eligible.forEach((p) =>
                                            next.delete(p.productId),
                                        );
                                    else
                                        eligible.forEach((p) =>
                                            next.add(p.productId),
                                        );
                                    selection(next);
                                }}
                            />
                            Select all eligible
                        </label>
                        <button
                            className="text-button secondary-text"
                            disabled={!!busy || !!attempt || !selected.size}
                            onClick={() => selection(new Set())}
                        >
                            Clear selection
                        </button>
                    </div>
                </div>
                <p className="selection-hint quiet">
                    Select all applies to the entire catalogue, including
                    products hidden by search. Eligible means image references
                    are present; links are checked during export.
                </p>
                <div className="list-head" aria-hidden="true">
                    <span>Product</span>
                    <span>Image references</span>
                </div>
                <ul>
                    {shown.map((product) => (
                        <li className="product-row" key={product.productId}>
                            <label>
                                <Checkbox
                                    aria-label={`Include ${product.title || product.handle}`}
                                    checked={selected.has(product.productId)}
                                    disabled={!!busy || !!attempt}
                                    onChange={() => {
                                        const next = new Set(selected);
                                        if (next.has(product.productId))
                                            next.delete(product.productId);
                                        else next.add(product.productId);
                                        selection(next);
                                    }}
                                />
                                <span className="product-content">
                                    <strong>
                                        {product.title || product.handle}
                                    </strong>
                                    <code>{product.handle}</code>
                                    {product.skus.length > 0 && (
                                        <span className="quiet sku-list">
                                            SKUs: {product.skus.join(", ")}
                                        </span>
                                    )}
                                </span>
                            </label>
                            <span
                                className={
                                    product.hasImages
                                        ? "reference-status"
                                        : "tag no-images"
                                }
                            >
                                {product.hasImages
                                    ? "References present"
                                    : "No images"}
                            </span>
                        </li>
                    ))}
                </ul>
                {!shown.length && (
                    <div className="empty-state">
                        <Search size={26} />
                        <h2>
                            {preview.products.length
                                ? "No matching products"
                                : "No products found"}
                        </h2>
                        <p>
                            {preview.products.length
                                ? "Try another name, handle or SKU. Your selection is kept."
                                : "Choose another CSV containing products with handles."}
                        </p>
                        {query && (
                            <button
                                className="button"
                                onClick={() => {
                                    setQuery("");
                                    setPage(0);
                                }}
                            >
                                Clear search
                            </button>
                        )}
                    </div>
                )}
                <div className="list-footer">
                    <span>
                        {filtered.length
                            ? `${currentPage * 20 + 1}–${Math.min((currentPage + 1) * 20, filtered.length)} of ${filtered.length}`
                            : "0"}{" "}
                        products
                        {query
                            ? ` · ${preview.products.length} in catalogue`
                            : ""}
                    </span>
                    <div>
                        <button
                            className="button small"
                            disabled={currentPage === 0}
                            onClick={() => setPage(currentPage - 1)}
                        >
                            Previous
                        </button>
                        <button
                            className="button small"
                            disabled={currentPage + 1 >= pages}
                            onClick={() => setPage(currentPage + 1)}
                        >
                            Next
                        </button>
                    </div>
                </div>
            </section>
            <p className="quiet">
                Products without images can be included for a no-image manifest
                record. At least one product with supported sources is needed.
            </p>
            <details className="preview-details panel">
                <summary>
                    Preview folder structure{" "}
                    <span className="quiet">Illustrative example</span>
                </summary>
                <div>
                    <ArchivePreview compact />
                    <p className="quiet">
                        This is an example, not your export plan. Final names,
                        file types and image counts are determined by the
                        server.
                    </p>
                </div>
            </details>
            <div className="review-actions panel">
                <button
                    className="button"
                    disabled={!!busy || !!attempt}
                    onClick={() => void replace()}
                >
                    <ArrowLeft size={16} />
                    Back
                </button>
                <div>
                    <span aria-live="polite">
                        {selected.size}{" "}
                        {selected.size === 1 ? "product" : "products"} selected
                    </span>
                    {selected.size > 100 && (
                        <span className="error-text">
                            Select at most 100 products.
                        </span>
                    )}
                    <button
                        className="button primary"
                        disabled={
                            !!busy ||
                            (!attempt &&
                                (!selectedWithImages || selected.size > 100))
                        }
                        onClick={() => void exportImages()}
                    >
                        {busy === "export" ? (
                            <>
                                <LoaderCircle size={17} className="spin" />
                                Submitting…
                            </>
                        ) : (
                            <>
                                {attempt
                                    ? "Retry export request"
                                    : "Export images"}
                                <ArrowRight size={17} />
                            </>
                        )}
                    </button>
                </div>
            </div>
        </div>
    );
}

function Unavailable({ message }: { message: string }) {
    return (
        <div className="narrow outcome-page">
            <FileText size={36} />
            <h1>No longer available</h1>
            <Notice error>{message}</Notice>
            <p>
                The current resource link has been cleared. A resource ID alone
                does not grant access.
            </p>
            <Link className="button primary" to="/export">
                Upload another CSV
            </Link>
        </div>
    );
}

function JobView({
    id,
    onTerminal,
}: {
    id: string;
    onTerminal?: (id: string) => void;
}) {
    const navigate = useNavigate();
    const [job, setJob] = useState<Job | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [missing, setMissing] = useState(false);
    const [deleted, setDeleted] = useState(false);
    const [busy, setBusy] = useState<string | null>(null);
    const [dialog, setDialog] = useState(false);
    const [dialogError, setDialogError] = useState<string | null>(null);
    const [cancelPending, setCancelPending] = useState(false);
    const [downloadStarted, setDownloadStarted] = useState(false);
    const [reload, setReload] = useState(0);
    const lock = useRef(false);
    useEffect(() => {
        if (deleted || missing) return;
        const controller = new AbortController();
        let timer: ReturnType<typeof setTimeout>;
        async function poll(first = false) {
            try {
                if (first) await api.bootstrap(controller.signal);
                const result = await api.getJob(id, controller.signal);
                controller.signal.throwIfAborted();
                setJob(result);
                setError(null);
                remember(`/exports/${id}`);
                if (result.downloadAvailable) onTerminal?.(id);
                if (!api.terminal(result))
                    timer = setTimeout(() => void poll(), 2000);
                else if (result.expiresAt)
                    timer = setTimeout(
                        () => void poll(),
                        Math.max(
                            1000,
                            Math.min(
                                2147483647,
                                new Date(result.expiresAt).getTime() -
                                    Date.now() +
                                    100,
                            ),
                        ),
                    );
            } catch (failure) {
                if (isAborted(failure)) return;
                setError(api.errorText(failure));
                if (unavailable(failure)) {
                    setMissing(true);
                    remember(null);
                }
                // Stop on network errors. Explicit retry starts exactly one polling loop.
            }
        }
        void poll(true);
        return () => {
            controller.abort();
            clearTimeout(timer);
        };
    }, [id, reload, deleted, missing, onTerminal]);
    async function cancel() {
        if (lock.current) return;
        lock.current = true;
        setBusy("cancel");
        setError(null);
        setCancelPending(true);
        try {
            await api.mutate(`/api/exports/${id}/cancel`, "POST");
            setReload((x) => x + 1);
        } catch (failure) {
            setCancelPending(false);
            setError(api.errorText(failure));
            if (unavailable(failure)) {
                setMissing(true);
                remember(null);
            }
        } finally {
            lock.current = false;
            setBusy(null);
        }
    }
    async function remove() {
        if (lock.current) return;
        lock.current = true;
        setBusy("delete");
        setDialogError(null);
        try {
            await api.mutate(`/api/exports/${id}`, "DELETE");
            remember(null);
            setDeleted(true);
            setDialog(false);
        } catch (failure) {
            if (unavailable(failure)) {
                remember(null);
                setMissing(true);
                setDialog(false);
            } else setDialogError(api.errorText(failure));
        } finally {
            lock.current = false;
            setBusy(null);
        }
    }
    async function download() {
        if (lock.current) return;
        lock.current = true;
        setBusy("download");
        setError(null);
        try {
            const current = await api.getJob(id);
            if (!current.downloadAvailable)
                throw new api.ApiError("NOT_FOUND", 404);
            // Native transfer carries the HttpOnly cookie; never buffer a ZIP in JavaScript.
            const link = document.createElement("a");
            link.href = `/api/exports/${id}/download`;
            link.download = "";
            document.body.append(link);
            link.click();
            link.remove();
            setDownloadStarted(true);
        } catch (failure) {
            setError(api.errorText(failure));
            if (unavailable(failure)) {
                setMissing(true);
                remember(null);
            }
        } finally {
            lock.current = false;
            setBusy(null);
        }
    }
    async function another() {
        if (lock.current) return;
        lock.current = true;
        setBusy("another");
        setError(null);
        try {
            const current = await api.getJob(id);
            if (!api.terminal(current)) {
                setJob(current);
                throw new api.ApiError("ACTIVE_JOB", 409);
            }
            remember(null);
            navigate("/export");
        } catch (failure) {
            if (unavailable(failure)) {
                remember(null);
                navigate("/export");
            } else setError(api.errorText(failure));
        } finally {
            lock.current = false;
            setBusy(null);
        }
    }
    if (missing)
        return (
            <Unavailable
                message={
                    error ??
                    "This result is unavailable. It may have expired or been deleted."
                }
            />
        );
    if (deleted)
        return (
            <div className="narrow outcome-page">
                <CircleCheck size={42} />
                <h1>Export deleted</h1>
                <p>
                    Access to this result has been removed. Server cleanup is
                    requested; an already open download may finish.
                </p>
                <Link to="/export" className="button primary">
                    Start another export
                </Link>
            </div>
        );
    if (!job)
        return (
            <div className="narrow loading-page">
                <h1>Opening your export</h1>
                {error ? (
                    <>
                        <Notice error>{error}</Notice>
                        <button
                            className="button"
                            onClick={() => setReload((x) => x + 1)}
                        >
                            Retry status
                        </button>
                    </>
                ) : (
                    <p role="status">
                        Checking the job in your browser session…
                    </p>
                )}
            </div>
        );
    const done = api.terminal(job);
    const downloadable =
        job.downloadAvailable &&
        ["completed", "completed_with_errors"].includes(job.state);
    const title = {
        queued: "Your export is queued",
        downloading: "Collecting your images",
        packaging: "Packing your ZIP",
        completed: "Your images, neatly packed.",
        completed_with_errors: "Your ZIP is ready",
        failed: "The export could not finish",
        cancelled: "Export cancelled",
    }[job.state];
    const description = {
        queued: "Your export will start when the worker is available.",
        downloading: "Downloading supported images into product folders.",
        packaging:
            "The image work is complete. The server is preparing the archive and reports.",
        completed: "Your product folders and reports are ready to download.",
        completed_with_errors:
            job.failed > 0
                ? "Available images are packed. Some sources could not be included."
                : "Your images are packed. Server cleanup needs another attempt.",
        failed: api.errorText(
            new api.ApiError(job.errorCode ?? "SERVER_ERROR"),
        ),
        cancelled:
            "The server has confirmed cancellation. No downloadable ZIP was kept.",
    }[job.state];
    const waiting = !done && (cancelPending || job.cancelRequested);
    return (
        <div className="narrow job-page">
            <div className="page-intro">
                <div
                    className={`outcome-icon ${downloadable ? "success" : ""}`}
                >
                    {done ? (
                        downloadable ? (
                            <Check size={28} />
                        ) : (
                            <FileText size={28} />
                        )
                    ) : (
                        <LoaderCircle className="spin" size={28} />
                    )}
                </div>
                <h1>{title}</h1>
                <p className="lead">{description}</p>
            </div>
            {error && (
                <>
                    <Notice error>{error}</Notice>
                    <button
                        className="button small"
                        onClick={() => setReload((x) => x + 1)}
                    >
                        Retry status
                    </button>
                </>
            )}
            <section className="job-card panel" aria-label="Export status">
                <p className="job-phase" role="status">
                    {waiting
                        ? "Cancellation requested. Waiting for the server to confirm the final outcome…"
                        : title}
                </p>
                {!done && (
                    <>
                        <progress
                            aria-label="Image sources processed"
                            value={job.processed}
                            max={Math.max(1, job.sourceCount)}
                        />
                        <p className="quiet">
                            Source progress only. The ZIP is ready after
                            packaging completes.
                        </p>
                    </>
                )}
                <dl className="job-counts">
                    <div>
                        <dt>Sources processed</dt>
                        <dd>
                            {job.processed} / {job.sourceCount}
                        </dd>
                    </div>
                    <div>
                        <dt>Downloaded sources</dt>
                        <dd>{job.succeeded}</dd>
                    </div>
                    <div>
                        <dt>Failed sources</dt>
                        <dd>{job.failed}</dd>
                    </div>
                    {downloadable && job.summary && (
                        <div>
                            <dt>Images in ZIP</dt>
                            <dd>{job.summary.archiveImageCount}</dd>
                        </div>
                    )}
                </dl>
                {!done && (
                    <p className="quiet">
                        Deadline: {formatDate(job.deadline)}. You can leave this
                        page and return in the same browser session.
                    </p>
                )}
                {downloadable && (
                    <>
                        <button
                            className="button primary download-button"
                            disabled={!!busy}
                            onClick={() => void download()}
                        >
                            <Download size={19} />
                            {busy === "download"
                                ? "Checking availability…"
                                : "Download ZIP"}
                        </button>
                        <p className="quiet">
                            Available until {formatDate(job.expiresAt!)}.
                        </p>
                        {downloadStarted && (
                            <Notice>
                                Download requested. Check your browser’s
                                downloads for progress and completion.
                            </Notice>
                        )}
                        <p className="quiet">
                            If your browser reports an unavailable file, refresh
                            the status. Availability can change between this
                            check and the download request.
                        </p>
                    </>
                )}
                {job.summary?.isPartialImport && (
                    <Notice>
                        The import contained skipped records. See the reports
                        for catalogue warnings.
                    </Notice>
                )}
                {job.summary &&
                    (Object.keys(job.summary.sourceErrorCounts).length > 0 ||
                        job.summary.cleanupErrors.length > 0) && (
                        <details className="error-details">
                            <summary>View error details</summary>
                            <ul>
                                {Object.entries(
                                    job.summary.sourceErrorCounts,
                                ).map(([code, count]) => (
                                    <li key={code}>
                                        <code>{code}</code> · {count} sources
                                    </li>
                                ))}
                                {job.summary.cleanupErrors.map((code, i) => (
                                    <li key={i}>
                                        <code>{code}</code> · Server cleanup
                                        needs another attempt.
                                    </li>
                                ))}
                            </ul>
                            <p className="quiet">
                                Detailed file associations are in errors.csv and
                                manifest.csv when a ZIP is available.
                            </p>
                        </details>
                    )}
                {downloadable && (
                    <div className="report-note">
                        <FileText size={20} />
                        <p>
                            Inside your ZIP: product images,{" "}
                            <code>manifest.csv</code>, <code>errors.csv</code>{" "}
                            and <code>README.txt</code>.
                        </p>
                    </div>
                )}
            </section>
            <div className="job-actions">
                {!done ? (
                    <button
                        className="button"
                        onClick={() => void cancel()}
                        disabled={!!busy || waiting}
                    >
                        {waiting
                            ? "Waiting for cancellation…"
                            : "Cancel export"}
                    </button>
                ) : (
                    <>
                        <button
                            className="button"
                            onClick={() => void another()}
                            disabled={!!busy}
                        >
                            Start another export
                            <ArrowRight size={16} />
                        </button>
                        <button
                            className="text-button secondary-text"
                            onClick={() => setDialog(true)}
                            disabled={!!busy}
                        >
                            <Trash2 size={16} />
                            Delete export
                        </button>
                    </>
                )}
            </div>
            <p className="quiet center">
                <Link to="/help#failures">
                    About missing images and export results
                </Link>
            </p>
            {dialog && (
                <Dialog
                    onClose={() => {
                        setDialog(false);
                        setDialogError(null);
                    }}
                    onConfirm={() => void remove()}
                    busy={busy === "delete"}
                    error={dialogError}
                />
            )}
        </div>
    );
}
function formatDate(value: string) {
    return new Intl.DateTimeFormat("en", {
        dateStyle: "medium",
        timeStyle: "short",
    }).format(new Date(value));
}
