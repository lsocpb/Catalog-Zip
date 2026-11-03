import { useCallback, useEffect, useRef, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import {
    ArrowLeft,
    ArrowRight,
    CircleCheck,
    Download,
    FileText,
    Folder,
    FolderArchive,
    FolderUp,
    Info,
    LoaderCircle,
    Search,
    Trash2,
} from "lucide-react";
import { ResultPreview } from "./ResultPreview";
import { formatBytes } from "./api";
import * as api from "./api";
import type { Attempt, Job, Preview } from "./api";
import {
    ArchivePreview,
    Checkbox,
    Dialog,
    Disclosure,
    Notice,
    PrivateImage,
} from "./components";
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
    onTerminal?: (progress: {
        id: string;
        status: "active" | "ready" | "stopped";
    }) => void;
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
    const [sampleBusy, setSampleBusy] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [drag, setDrag] = useState(false);
    const lock = useRef(false);
    const sampleLock = useRef(false);
    const mounted = useRef(true);
    const input = useRef<HTMLInputElement>(null);
    useEffect(() => {
        mounted.current = true;
        return () => {
            mounted.current = false;
        };
    }, [navigate]);
    const recent = readStored<string>("framepack-context");
    async function choose(file?: File, sample = false) {
        if (!file || lock.current || (sampleLock.current && !sample)) return;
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
    async function trySample() {
        if (lock.current || sampleLock.current) return;
        sampleLock.current = true;
        setSampleBusy(true);
        try {
            const response = await fetch("/sample-products.csv");
            if (!response.ok) throw new Error();
            const csv = await response.text();
            await choose(
                new File([csv], "Framepack-sample.csv", { type: "text/csv" }),
                true,
            );
        } catch {
            if (mounted.current)
                setError(
                    "The sample could not be loaded. Try again or choose your own CSV.",
                );
        } finally {
            sampleLock.current = false;
            if (mounted.current) setSampleBusy(false);
        }
    }
    return (
        <div className="upload-page narrow">
            <div className="page-intro">
                <h1>Upload your CSV</h1>
                <p className="lead">
                    Your Shopify catalogue. Neatly organized images.
                </p>
                {recent &&
                    /^\/(imports|exports)\/[a-zA-Z0-9-]+$/.test(recent) && (
                        <Link to={recent}>Return to your previous task</Link>
                    )}
            </div>
            <div
                className={`dropzone panel ${drag ? "dragging" : ""}`}
                aria-busy={busy}
                onClick={(event) => {
                    if (
                        !busy &&
                        !(event.target as HTMLElement).closest("button,input")
                    )
                        input.current?.click();
                }}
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
                </div>
                <h2>
                    {busy ? "Reading your catalogue…" : "Drop your CSV here"}
                </h2>
                <p>
                    {busy
                        ? "Uploading and reading your products on the server."
                        : "One Shopify product export. Up to 5 MiB."}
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
                    UTF-8 CSV · Processed on the server
                </p>
            </div>
            {error && (
                <div id="upload-error">
                    <Notice error>{error}</Notice>
                </div>
            )}
            <div className="upload-help">
                <div className="upload-help-options">
                    <section>
                        <h2>Just exploring?</h2>
                        <p>See how Framepack works with a sample catalogue.</p>
                        <button
                            className="button small sample-action"
                            disabled={busy || sampleBusy}
                            onClick={() => void trySample()}
                        >
                            {sampleBusy ? "Loading sample…" : "Try a sample"}
                        </button>
                    </section>
                    <section>
                        <h2>Need your Shopify CSV?</h2>
                        <p>Find the export option in your Shopify admin.</p>
                        <Link to="/help#shopify">
                            Export instructions <ArrowRight size={15} />
                        </Link>
                    </section>
                </div>
                <div className="upload-retention">
                    <p>
                        Imports last one hour, or while an active job needs
                        them. Completed results are available for one hour.
                    </p>
                    <Disclosure
                        title="File limits & privacy"
                        className="upload-explanation"
                    >
                        <p>
                            Up to 10,000 records. Your CSV is discarded after
                            parsing; the normalized import lasts one hour, with
                            retention during active work. Completed results are
                            available for one hour after completion. Cleanup
                            runs periodically and may retry deletion.
                        </p>
                        <Link to="/help#privacy">
                            Storage, deletion & all limits
                        </Link>
                    </Disclosure>
                </div>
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
    const pageSize = 10;
    const pages = Math.max(1, Math.ceil(filtered.length / pageSize));
    const currentPage = Math.min(page, pages - 1);
    const shown = filtered.slice(
        currentPage * pageSize,
        (currentPage + 1) * pageSize,
    );
    const selectedWithImages = preview.products.filter(
        (p) => p.hasImages && selected.has(p.productId),
    ).length;
    const importantWarnings = preview.diagnostics.filter(
        (d) => d.code !== "NO_IMAGES",
    );
    return (
        <div className="export-page container">
            <div className="page-intro">
                <h1>Choose products</h1>
            </div>
            <section
                className="import-summary panel"
                aria-label="Catalogue summary"
            >
                <FileText size={24} />
                <strong>{preview.fileName || "Shopify products.csv"}</strong>
                <div>
                    {preview.counts.productCount}{" "}
                    {preview.counts.productCount === 1 ? "product" : "products"}{" "}
                    <span>·</span> {preview.counts.uniqueDownloadSourceCount}{" "}
                    image{" "}
                    {preview.counts.uniqueDownloadSourceCount === 1
                        ? "source"
                        : "sources"}{" "}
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
            {preview.counts.noImageProductCount > 0 && (
                <p className="review-no-images" role="status">
                    {preview.counts.noImageProductCount}{" "}
                    {preview.counts.noImageProductCount === 1
                        ? "product has"
                        : "products have"}{" "}
                    no images. You can include{" "}
                    {preview.counts.noImageProductCount === 1 ? "it" : "them"}{" "}
                    in the manifest.
                </p>
            )}
            {importantWarnings.length > 0 && (
                <Notice>
                    {importantWarnings.length}{" "}
                    {importantWarnings.length === 1
                        ? "catalogue warning"
                        : "catalogue warnings"}
                    . Check the marked products and catalogue notes.
                </Notice>
            )}
            <Disclosure
                title="Catalogue notes"
                count={preview.diagnostics.length}
                className="diagnostics panel"
            >
                <p className="quiet catalogue-counts">
                    {preview.parsedRecordCount} parsed records ·{" "}
                    {preview.counts.imageReferenceCount} image references (
                    {preview.counts.galleryReferenceCount} gallery,{" "}
                    {preview.counts.variantAssociationCount} variant
                    associations)
                </p>
                <p className="quiet">
                    Image links are checked during export. Products without
                    images can be included for a no-image entry in the manifest.
                </p>
                <ul>
                    {preview.products
                        .filter((p) => p.skus.length > 0)
                        .map((p) => (
                            <li key={p.productId}>
                                <strong>{p.title || p.handle}</strong>
                                <span className="quiet">
                                    {" "}
                                    · SKUs: {p.skus.join(", ")}
                                </span>
                            </li>
                        ))}
                </ul>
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
            </Disclosure>
            {preview.isPartial && (
                <Notice>
                    Some records were skipped. Review the catalogue notes before
                    continuing.
                </Notice>
            )}
            {error && <Notice error>{error}</Notice>}
            {attempt && (
                <Notice>
                    An export request is pending confirmation. Retry it with the
                    same selection to recover its result safely.
                </Notice>
            )}
            <div className="review-actions">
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
                                    : "Create ZIP"}
                                <ArrowRight size={17} />
                            </>
                        )}
                    </button>
                </div>
            </div>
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
                            <span className="quiet">(whole catalogue)</span>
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
                <Disclosure
                    title="Selection details"
                    className="selection-explanation"
                >
                    <p id="selection-scope" className="quiet">
                        Select all applies to the entire catalogue, including
                        products hidden by search. Eligible means image
                        references are present; links are checked during export.
                    </p>
                    <p className="quiet">
                        Include products without images if you need their
                        no-image records in a mixed export. At least one product
                        with supported images is required.
                    </p>
                </Disclosure>
                <div className="list-head" aria-hidden="true">
                    <span>Product</span>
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
                                <PrivateImage
                                    key={product.productId}
                                    src={product.thumbnailUrl}
                                    alt={`${product.title || product.handle}, representative image`}
                                />
                                <span className="product-content">
                                    <strong>
                                        {product.title || product.handle}
                                    </strong>
                                    <code>{product.handle}</code>
                                    {product.skus.length > 0 && (
                                        <span className="product-skus">
                                            SKU: {product.skus.join(", ")}
                                        </span>
                                    )}
                                    {preview.diagnostics.some(
                                        (d) =>
                                            d.productId === product.productId &&
                                            d.code !== "NO_IMAGES",
                                    ) && (
                                        <span className="row-warning">
                                            <Info size={14} /> Check catalogue
                                            notes
                                        </span>
                                    )}
                                </span>
                            </label>
                            <span
                                className={
                                    product.hasImages
                                        ? "image-count"
                                        : "image-count no-images"
                                }
                            >
                                {product.hasImages
                                    ? `${product.imageCount ?? ""} ${product.imageCount === 1 ? "image link" : "image links"}`
                                    : "No images"}
                                {!product.hasImages && (
                                    <small>No image links in this CSV</small>
                                )}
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
                            ? `${currentPage * pageSize + 1}–${Math.min((currentPage + 1) * pageSize, filtered.length)} of ${filtered.length}`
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
            <Disclosure
                title="Example folder structure"
                className="preview-details panel"
            >
                <ArchivePreview />
            </Disclosure>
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
    onTerminal?: (progress: {
        id: string;
        status: "active" | "ready" | "stopped";
    }) => void;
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
    const [resultCounts, setResultCounts] = useState<{
        folders: number;
        noImages: number;
        archiveBytes: number;
    } | null>(null);
    const receiveResultCounts = useCallback(
        (folders: number, noImages: number, archiveBytes: number) =>
            setResultCounts({ folders, noImages, archiveBytes }),
        [],
    );
    const [clockNow, setClockNow] = useState(Date.now);
    const previewUnavailable = useCallback(() => {
        setMissing(true);
        remember(null);
        onTerminal?.({ id, status: "stopped" });
    }, [id, onTerminal]);
    const [reload, setReload] = useState(0);
    const lock = useRef(false);
    const downloadRef = useRef<HTMLDivElement>(null);
    const sawActive = useRef(false);
    const animated = useRef(false);
    const [celebrate, setCelebrate] = useState(false);
    const [showSticky, setShowSticky] = useState(false);
    useEffect(() => {
        if (
            !job?.downloadAvailable ||
            deleted ||
            missing ||
            !downloadRef.current
        )
            return;
        const observer = new IntersectionObserver(([entry]) =>
            setShowSticky(
                !entry.isIntersecting && entry.boundingClientRect.bottom < 0,
            ),
        );
        observer.observe(downloadRef.current);
        return () => observer.disconnect();
    }, [job?.downloadAvailable, deleted, missing]);
    useEffect(() => {
        const refresh = () => setClockNow(Date.now());
        const timer = setInterval(refresh, 1000);
        document.addEventListener("visibilitychange", refresh);
        window.addEventListener("focus", refresh);
        return () => {
            clearInterval(timer);
            document.removeEventListener("visibilitychange", refresh);
            window.removeEventListener("focus", refresh);
        };
    }, []);
    useEffect(() => {
        if (!job || missing || deleted) return;
        const successful =
            job.state === "completed" || job.state === "completed_with_errors";
        const available =
            successful &&
            job.downloadAvailable &&
            (!job.expiresAt || clockNow < new Date(job.expiresAt).getTime());
        onTerminal?.({
            id,
            status: !api.terminal(job)
                ? "active"
                : available
                  ? "ready"
                  : "stopped",
        });
    }, [id, job, clockNow, missing, deleted, onTerminal]);
    useEffect(() => {
        if (deleted || missing) return;
        const controller = new AbortController();
        let timer: ReturnType<typeof setTimeout>;
        async function poll(first = false) {
            try {
                if (first) await api.bootstrap(controller.signal);
                const result = await api.getJob(id, controller.signal);
                controller.signal.throwIfAborted();
                if (!api.terminal(result)) sawActive.current = true;
                else if (
                    result.downloadAvailable &&
                    sawActive.current &&
                    !animated.current
                ) {
                    animated.current = true;
                    setCelebrate(true);
                }
                setJob(result);
                setError(null);
                remember(`/exports/${id}`);
                if (!api.terminal(result))
                    timer = setTimeout(() => void poll(), 2000);
            } catch (failure) {
                if (isAborted(failure)) return;
                setError(api.errorText(failure));
                if (unavailable(failure)) {
                    setMissing(true);
                    remember(null);
                    onTerminal?.({ id, status: "stopped" });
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
                onTerminal?.({ id, status: "stopped" });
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
            onTerminal?.({ id, status: "stopped" });
            setDialog(false);
        } catch (failure) {
            if (unavailable(failure)) {
                remember(null);
                setMissing(true);
                onTerminal?.({ id, status: "stopped" });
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
                onTerminal?.({ id, status: "stopped" });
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
    const successful = ["completed", "completed_with_errors"].includes(
        job.state,
    );
    const expired =
        successful &&
        (!job.downloadAvailable ||
            (!!job.expiresAt && clockNow >= new Date(job.expiresAt).getTime()));
    const downloadable = successful && !expired;
    const title = {
        queued: "Your export is queued",
        downloading: "Collecting your images",
        packaging: "Packing your ZIP",
        completed: "Your ZIP is ready",
        completed_with_errors:
            job.failed > 0
                ? "Your ZIP is ready with some images missing"
                : "Your ZIP is ready with a cleanup warning",
        failed: "The export could not finish",
        cancelled: "Export cancelled",
    }[job.state];
    const description = {
        queued: "Your export will start when the worker is available.",
        downloading: "Downloading supported images into product folders.",
        packaging:
            "The image work is complete. The server is preparing the archive and reports.",
        completed: "Your product images, organized and ready to keep.",
        completed_with_errors:
            job.failed > 0
                ? "Some images couldn’t be downloaded. Your available images are ready."
                : "Your images are packed. Server cleanup needs another attempt.",
        failed: api.errorText(
            new api.ApiError(job.errorCode ?? "SERVER_ERROR"),
        ),
        cancelled:
            "The server has confirmed cancellation. No downloadable ZIP was kept.",
    }[job.state];
    const waiting = !done && (cancelPending || job.cancelRequested);
    return (
        <div
            className={`narrow job-page ${downloadable ? "finished-job" : ""}`}
        >
            <div className={`page-intro ${downloadable ? "result-intro" : ""}`}>
                <div className="result-heading">
                    <div
                        className={`outcome-icon ${downloadable && job.state === "completed" ? "success" : downloadable && job.state === "completed_with_errors" ? "warning" : ""}`}
                    >
                        {done ? (
                            downloadable ? (
                                job.state === "completed" ? (
                                    <span
                                        className={`result-moment ${celebrate ? "animate" : ""}`}
                                        aria-hidden="true"
                                    >
                                        <FileText
                                            className="moment-document one"
                                            size={18}
                                        />
                                        <FileText
                                            className="moment-document two"
                                            size={18}
                                        />
                                        <Folder
                                            className="moment-folder"
                                            size={26}
                                        />
                                        <FolderArchive
                                            className="moment-archive"
                                            size={28}
                                        />
                                    </span>
                                ) : (
                                    <Info size={28} />
                                )
                            ) : (
                                <FileText size={28} />
                            )
                        ) : (
                            <FolderArchive className="job-activity" size={28} />
                        )}
                    </div>
                    <h1>
                        {expired
                            ? "Export expired"
                            : waiting
                              ? "Cancelling your export"
                              : title}
                    </h1>
                    {downloadable ? (
                        <>
                            <p>
                                <span>
                                    {job.summary
                                        ? `${job.summary.archiveImageCount} ${job.summary.archiveImageCount === 1 ? "image" : "images"} in your ZIP`
                                        : "Your product image archive"}
                                </span>
                                {job.failed > 0 &&
                                    ` · ${job.failed} ${job.failed === 1 ? "source" : "sources"} failed`}
                                {resultCounts &&
                                    resultCounts.noImages > 0 &&
                                    ` · ${resultCounts.noImages} ${resultCounts.noImages === 1 ? "product had" : "products had"} no images`}
                            </p>
                            <p className="quiet">{`framepack-export-${new Date(job.createdAt).toISOString().slice(0, 10)}.zip`}</p>
                            {job.failed > 0 && (
                                <p className="result-warning">{description}</p>
                            )}
                            {job.state === "completed_with_errors" &&
                                job.failed === 0 && (
                                    <p className="result-warning">
                                        Your images are packed. Server cleanup
                                        needs another attempt.
                                    </p>
                                )}
                        </>
                    ) : (
                        <p className="lead">
                            {expired
                                ? job.summary
                                    ? `This export prepared ${job.summary.archiveImageCount} ${job.summary.archiveImageCount === 1 ? "image" : "images"}, but its files are no longer available.`
                                    : "This export is complete, but its files are no longer available."
                                : waiting
                                  ? "The server is stopping the export and cleaning up temporary files."
                                  : description}
                        </p>
                    )}
                </div>
                {downloadable && (
                    <div className="result-download" ref={downloadRef}>
                        <button
                            className="button primary download-button"
                            disabled={!!busy || expired}
                            onClick={() => void download()}
                        >
                            <Download size={20} />
                            {expired
                                ? "Export expired"
                                : busy === "download"
                                  ? "Checking availability…"
                                  : `Download ZIP${resultCounts?.archiveBytes != null ? ` · ${formatBytes(resultCounts.archiveBytes)}` : ""}`}
                        </button>
                        <p className="quiet">
                            <Availability
                                value={job.expiresAt!}
                                now={clockNow}
                            />
                        </p>
                    </div>
                )}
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
            {expired ? (
                <div className="expired-action">
                    <button
                        className="button primary"
                        onClick={() => {
                            remember(null);
                            navigate("/export");
                        }}
                    >
                        Start another export
                    </button>
                </div>
            ) : (
                <section
                    className={`job-card panel ${downloadable ? "result-card" : ""}`}
                    aria-label="Export status"
                >
                    {downloadable ? (
                        <>
                            {downloadStarted && (
                                <Notice>
                                    Download requested. Check your browser’s
                                    downloads for progress and completion.
                                </Notice>
                            )}
                            <ResultPreview
                                id={id}
                                onUnavailable={previewUnavailable}
                                onSummary={receiveResultCounts}
                                expired={expired}
                            />
                        </>
                    ) : (
                        <>
                            {!done && (
                                <p className="job-phase" role="status">
                                    {waiting
                                        ? "Cancellation requested. Waiting for the server to confirm the final outcome…"
                                        : job.state === "downloading"
                                          ? "Downloading image sources"
                                          : job.state === "packaging"
                                            ? "Preparing files and reports"
                                            : "Waiting for the export to start"}
                                </p>
                            )}
                            {!done && (
                                <>
                                    <progress
                                        aria-label={
                                            job.state === "downloading" &&
                                            !waiting
                                                ? "Image sources processed"
                                                : waiting
                                                  ? "Cancelling export"
                                                  : job.state === "packaging"
                                                    ? "Packaging ZIP"
                                                    : "Waiting for export"
                                        }
                                        value={
                                            job.state === "downloading" &&
                                            !waiting
                                                ? job.processed
                                                : undefined
                                        }
                                        max={Math.max(1, job.sourceCount)}
                                    />
                                    {job.state === "downloading" &&
                                        !waiting && (
                                            <p className="quiet">
                                                Image links are checked as they
                                                are downloaded. The ZIP is ready
                                                after packaging.
                                            </p>
                                        )}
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
                            </dl>
                            {!done && (
                                <p className="quiet">
                                    Deadline: {formatDate(job.deadline)}. You
                                    can leave this page and return in the same
                                    browser session.
                                </p>
                            )}
                        </>
                    )}
                    {job.summary?.isPartialImport && (
                        <Notice>
                            The import contained skipped records. See the
                            reports for catalogue warnings.
                        </Notice>
                    )}
                    {job.summary && (
                        <Disclosure
                            title={
                                job.failed > 0
                                    ? "View error details"
                                    : "Export details"
                            }
                            className="export-details"
                        >
                            {downloadable && (
                                <dl className="source-details">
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
                                </dl>
                            )}
                            <ul>
                                {Object.entries(
                                    job.summary.sourceErrorCounts,
                                ).map(([code, count]) => (
                                    <li key={code}>
                                        <span>
                                            {sourceErrorText(code)} · {count}{" "}
                                            {count === 1 ? "source" : "sources"}
                                        </span>{" "}
                                        <code>{code}</code>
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
                                {job.failed > 0
                                    ? "Check errors.csv for the missing links. If they have changed, export a fresh Shopify CSV and try again. Your available images are included in this ZIP."
                                    : "File and variant details are in manifest.csv. Any catalogue warnings are listed in errors.csv."}
                            </p>
                        </Disclosure>
                    )}
                </section>
            )}
            {!expired && (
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
            )}
            {downloadable && showSticky && !expired && (
                <div
                    className="sticky-download"
                    role="region"
                    aria-label="Download export"
                >
                    <span>ZIP ready</span>
                    <button
                        className="button primary"
                        disabled={!!busy}
                        onClick={() => void download()}
                    >
                        <Download size={18} />
                        Download ZIP
                        {resultCounts?.archiveBytes != null
                            ? ` · ${formatBytes(resultCounts.archiveBytes)}`
                            : ""}
                    </button>
                </div>
            )}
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
function sourceErrorText(code: string) {
    return (
        (
            {
                HTTP_ERROR: "The image host could not return an image",
                INVALID_IMAGE_TYPE: "An image had an unsupported format",
                IMAGE_TOO_LARGE: "An image exceeded the size limit",
                REDIRECT_BLOCKED: "An image link redirected to another address",
                DOWNLOAD_FAILED: "An image could not be downloaded",
                DOWNLOAD_TIMEOUT: "An image took too long to respond",
            } as Record<string, string>
        )[code] ?? "An image could not be included"
    );
}

function Availability({ value, now }: { value: string; now: number }) {
    const minutes = Math.max(
        0,
        Math.ceil((new Date(value).getTime() - now) / 60_000),
    );
    return (
        <>
            <span>
                {minutes} {minutes === 1 ? "minute" : "minutes"} remaining
            </span>
            <br />
            <time dateTime={value} title={new Date(value).toString()}>
                Expires{" "}
                {new Intl.DateTimeFormat("en", {
                    dateStyle: "medium",
                    timeStyle: "short",
                }).format(new Date(value))}{" "}
                ·{" "}
                {
                    new Intl.DateTimeFormat("en", {
                        timeZoneName: "short",
                    })
                        .formatToParts(new Date(value))
                        .find((part) => part.type === "timeZoneName")?.value
                }
            </time>
        </>
    );
}
