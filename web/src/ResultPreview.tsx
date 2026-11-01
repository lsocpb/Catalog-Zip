import { useEffect, useRef, useState } from "react";
import * as api from "./api";
import { ArchiveTree, Notice, PrivateImage } from "./components";

type ImageFile = api.ArchiveContents["folders"][number]["files"][number] & {
    title: string;
    position: number;
};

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
}: {
    id: string;
    onUnavailable: () => void;
    onSummary: (folders: number, noImages: number) => void;
}) {
    const [contents, setContents] = useState<api.ArchiveContents | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [retry, setRetry] = useState(0);
    const [page, setPage] = useState(0);
    const [selected, setSelected] = useState<string | null>(null);
    const [image, setImage] = useState<ImageFile | null>(null);
    const gallery = useRef<HTMLDivElement>(null);
    useEffect(() => {
        const controller = new AbortController();
        void api
            .getContents(id, controller.signal)
            .then((result) => {
                controller.signal.throwIfAborted();
                setContents(result);
                onSummary(result.folders.length, result.noImageProductCount);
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
    const folder = contents?.folders.find(
        (item) => item.productId === selected,
    );
    const files = (
        selected ? (folder ? [folder] : []) : (contents?.folders ?? [])
    ).flatMap((item) =>
        item.files.map((file, i) => ({
            ...file,
            title: item.title,
            position: i + 1,
        })),
    );
    function filter(value: string | null) {
        setSelected(value);
        setPage(0);
    }
    function turnPage(next: number) {
        setPage(next);
        const box = gallery.current?.getBoundingClientRect();
        if (box && (box.top < 0 || box.top >= window.innerHeight))
            gallery.current?.scrollIntoView({
                block: "start",
                behavior: matchMedia("(prefers-reduced-motion: reduce)").matches
                    ? "instant"
                    : "smooth",
            });
    }
    return (
        <section className="actual-contents" aria-labelledby="contents-title">
            <h2 id="contents-title">Inside your ZIP</h2>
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
                    <div className="contents-layout">
                        <div className="result-tree-wrap">
                            <ArchiveTree
                                contents={contents}
                                selected={selected}
                                onSelect={filter}
                            />
                        </div>
                        <div className="gallery-section" ref={gallery}>
                            <div className="gallery-heading">
                                <h3>
                                    {folder ? folder.title : "All images"}{" "}
                                    <span className="quiet">
                                        {files.length}{" "}
                                        {files.length === 1
                                            ? "image"
                                            : "images"}
                                    </span>
                                </h3>
                                {selected && (
                                    <button
                                        className="text-button"
                                        onClick={() => filter(null)}
                                    >
                                        All images
                                    </button>
                                )}
                            </div>
                            {files.length === 0 ? (
                                <p>No images in this folder.</p>
                            ) : (
                                <div className="result-gallery">
                                    {files
                                        .slice(page * 12, (page + 1) * 12)
                                        .map((file) => (
                                            <figure key={file.id}>
                                                <button
                                                    className="gallery-image-button"
                                                    onClick={() =>
                                                        setImage(file)
                                                    }
                                                    aria-label={`View ${file.title}, image ${file.position}`}
                                                >
                                                    <PrivateImage
                                                        src={file.imageUrl}
                                                        alt={`${file.title}, image ${file.position}`}
                                                    />
                                                </button>
                                                <figcaption>
                                                    <strong>
                                                        {file.title}
                                                    </strong>
                                                    <code>{file.name}</code>
                                                </figcaption>
                                            </figure>
                                        ))}
                                </div>
                            )}
                            {files.length > 12 && (
                                <div className="gallery-pagination">
                                    <button
                                        className="button small"
                                        disabled={page === 0}
                                        onClick={() => turnPage(page - 1)}
                                    >
                                        Previous
                                    </button>
                                    <span>
                                        {page * 12 + 1}–
                                        {Math.min(
                                            (page + 1) * 12,
                                            files.length,
                                        )}{" "}
                                        of {files.length}
                                    </span>
                                    <button
                                        className="button small"
                                        disabled={
                                            (page + 1) * 12 >= files.length
                                        }
                                        onClick={() => turnPage(page + 1)}
                                    >
                                        Next
                                    </button>
                                </div>
                            )}
                        </div>
                    </div>
                    {contents.noImageProductCount > 0 && (
                        <p className="quiet">
                            {contents.noImageProductCount} selected{" "}
                            {contents.noImageProductCount === 1
                                ? "product had"
                                : "products had"}{" "}
                            no images. Their records are in manifest.csv.
                        </p>
                    )}
                </>
            )}
            {image && (
                <ImageDialog file={image} onClose={() => setImage(null)} />
            )}
        </section>
    );
}
