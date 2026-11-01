import { useEffect, useRef, useState } from "react";
import { FileText, Search } from "lucide-react";
import * as api from "./api";
import { Notice, PrivateImage } from "./components";

type ImageFile = api.ArchiveContents["folders"][number]["files"][number] & {
    title: string;
    position: number;
    folder: string;
};
import { formatBytes } from "./api";

function ImageDialog({
    file,
    onClose,
}: {
    file: ImageFile;
    onClose: () => void;
}) {
    const dialog = useRef<HTMLDialogElement>(null);
    const [state, setState] = useState<"loading" | "ready" | "error">(
        "loading",
    );
    useEffect(() => {
        const previous = document.activeElement as HTMLElement | null;
        dialog.current?.showModal();
        return () => {
            previous?.focus();
        };
    }, []);
    return (
        <dialog
            ref={dialog}
            className="image-dialog"
            aria-labelledby="image-dialog-title"
            onCancel={(event) => {
                event.preventDefault();
                onClose();
            }}
        >
            <div className="image-dialog-header">
                <div>
                    <h2 id="image-dialog-title">{file.title}</h2>
                    <p>{file.name}</p>
                    <code>{file.path}</code>
                    <p>{formatBytes(file.bytes)}</p>
                </div>
                <button autoFocus className="button small" onClick={onClose}>
                    Close
                </button>
            </div>
            <div className="image-dialog-view">
                {state === "loading" && <p role="status">Loading image…</p>}
                {state === "error" && (
                    <p role="alert">
                        This image is unavailable. The export may have expired
                        or been deleted.
                    </p>
                )}
                <img
                    src={file.imageUrl}
                    alt={`${file.title}, image ${file.position}`}
                    onLoad={() => setState("ready")}
                    onError={() => setState("error")}
                    hidden={state !== "ready"}
                />
            </div>
        </dialog>
    );
}

export function ResultPreview({
    id,
    onUnavailable,
    onSummary,
    expired,
}: {
    id: string;
    onUnavailable: () => void;
    onSummary: (
        folders: number,
        noImages: number,
        archiveBytes: number,
    ) => void;
    expired: boolean;
}) {
    const [contents, setContents] = useState<api.ArchiveContents | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [retry, setRetry] = useState(0);
    const [query, setQuery] = useState("");
    const [image, setImage] = useState<ImageFile | null>(null);
    useEffect(() => {
        const controller = new AbortController();
        void api
            .getContents(id, controller.signal)
            .then((result) => {
                controller.signal.throwIfAborted();
                setContents(result);
                onSummary(
                    result.folders.length,
                    result.noImageProductCount,
                    result.archiveBytes,
                );
                setError(null);
            })
            .catch((failure) => {
                if (controller.signal.aborted) return;
                setError(api.errorText(failure));
                if (
                    failure instanceof api.ApiError &&
                    [401, 404].includes(failure.status)
                )
                    onUnavailable();
            });
        return () => controller.abort();
    }, [id, retry, onUnavailable, onSummary]);
    const term = query.trim().toLocaleLowerCase();
    const groups = (contents?.folders ?? [])
        .map((folder) => {
            const wholeFolder = `${folder.title} ${folder.name}`
                .toLocaleLowerCase()
                .includes(term);
            return {
                ...folder,
                matching: folder.files
                    .map((file, i) => ({
                        ...file,
                        title: folder.title,
                        position: i + 1,
                        folder: folder.name,
                    }))
                    .filter(
                        (file) =>
                            wholeFolder ||
                            file.name.toLocaleLowerCase().includes(term),
                    ),
            };
        })
        .filter((folder) => folder.matching.length > 0);
    const descriptions: Record<string, string> = {
        "manifest.csv": "File mapping",
        "errors.csv": "Download issues",
        "README.txt": "Export notes",
    };
    return (
        <section
            className="actual-contents grouped-contents"
            aria-label="Actual ZIP contents"
        >
            <div className="contents-heading">
                <h2 id="contents-title">Inside your ZIP</h2>
                {contents && (
                    <label className="search result-search">
                        <Search size={18} />
                        <span className="visually-hidden">Search contents</span>
                        <input
                            type="search"
                            placeholder="Search products or files"
                            value={query}
                            onChange={(event) => setQuery(event.target.value)}
                        />
                    </label>
                )}
            </div>
            {error ? (
                <>
                    <Notice error>{error}</Notice>
                    <button
                        className="button small"
                        onClick={() => setRetry((x) => x + 1)}
                    >
                        Retry preview
                    </button>
                </>
            ) : !contents ? (
                <p role="status">Reading archive contents…</p>
            ) : (
                <>
                    {groups.length === 0 && (
                        <p>
                            No matching products or files. Try another search.
                        </p>
                    )}
                    <div className="product-groups">
                        {groups.map((folder) => (
                            <section
                                className="product-group"
                                key={folder.productId}
                            >
                                <header>
                                    <div>
                                        <h3>{folder.title}</h3>
                                        <code>products/{folder.name}/</code>
                                    </div>
                                    <span>
                                        {folder.matching.length}{" "}
                                        {folder.matching.length === 1
                                            ? "image"
                                            : "images"}
                                    </span>
                                </header>
                                <div className="result-gallery grouped-gallery">
                                    {folder.matching.map((file) => (
                                        <figure key={file.id}>
                                            <button
                                                className="gallery-image-button"
                                                disabled={expired}
                                                onClick={() => setImage(file)}
                                                aria-label={`View ${file.title}, image ${file.position}`}
                                            >
                                                <PrivateImage
                                                    showStatus
                                                    src={
                                                        expired
                                                            ? null
                                                            : file.imageUrl
                                                    }
                                                    alt={`${file.title}, image ${file.position}`}
                                                />
                                            </button>
                                            <figcaption>
                                                <code>{file.name}</code>
                                            </figcaption>
                                        </figure>
                                    ))}
                                </div>
                            </section>
                        ))}
                    </div>
                    <section className="included-reports">
                        <h3>Also included</h3>
                        <ul>
                            {contents.reports.map((report) => (
                                <li key={report.name}>
                                    <FileText size={18} />
                                    <code>{report.name}</code>
                                    <span>
                                        {descriptions[report.name] ??
                                            "Export report"}
                                    </span>
                                </li>
                            ))}
                        </ul>
                    </section>
                </>
            )}
            {image && !expired && (
                <ImageDialog file={image} onClose={() => setImage(null)} />
            )}
        </section>
    );
}
