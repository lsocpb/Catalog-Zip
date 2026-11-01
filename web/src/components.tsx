import { useEffect, useRef, useState } from "react";
import { Link } from "react-router-dom";
import {
    ArrowRight,
    Check,
    ChevronRight,
    ChevronDown,
    FileText,
    Folder,
    FolderArchive,
    Info,
    Image as ImageIcon,
} from "lucide-react";
import type { ArchiveContents } from "./api";
import type { InputHTMLAttributes, ReactNode } from "react";

export function Logo() {
    return (
        <Link className="logo" to="/" aria-label="Framepack home">
            <span className="logo-mark">
                <Folder size={22} />
            </span>
            Framepack
        </Link>
    );
}
export function Header({ step }: { step?: number }) {
    return (
        <header className="site-header">
            <div className="header-inner">
                <Logo />
                {step !== undefined && (
                    <nav className="steps" aria-label="Export progress">
                        <ol>
                            {["Upload", "Review", "Export", "Download"].map(
                                (text, i) => (
                                    <li
                                        key={text}
                                        aria-current={
                                            i === step ? "step" : undefined
                                        }
                                    >
                                        <span>
                                            {i < step ? (
                                                <Check size={13} />
                                            ) : (
                                                <span className="step-dot" />
                                            )}
                                            {text}
                                        </span>
                                        {i < 3 && <ChevronRight size={14} />}
                                    </li>
                                ),
                            )}
                        </ol>
                    </nav>
                )}
                <nav aria-label="Main navigation">
                    {step === undefined && (
                        <Link className="how-link" to="/#how-it-works">
                            How it works
                        </Link>
                    )}
                    <Link to="/help">Help</Link>
                    {step === undefined && (
                        <Link className="button small" to="/export">
                            Upload CSV
                        </Link>
                    )}
                </nav>
            </div>
        </header>
    );
}
export function Footer() {
    return (
        <footer className="site-footer">
            <div>
                <span>Framepack</span>
                <span>Not affiliated with Shopify.</span>
            </div>
            <Link to="/help">Help & processing details</Link>
        </footer>
    );
}
export function Checkbox({
    mixed,
    ...props
}: InputHTMLAttributes<HTMLInputElement> & { mixed?: boolean }) {
    const ref = useRef<HTMLInputElement>(null);
    useEffect(() => {
        if (ref.current) ref.current.indeterminate = !!mixed;
    }, [mixed]);
    return (
        <input
            {...props}
            type="checkbox"
            ref={ref}
            aria-checked={mixed ? "mixed" : props.checked}
        />
    );
}
export function Notice({
    children,
    error = false,
}: {
    children: ReactNode;
    error?: boolean;
}) {
    return (
        <div
            className={`notice ${error ? "error" : ""}`}
            role={error ? "alert" : "status"}
        >
            <Info size={18} />
            <div>{children}</div>
        </div>
    );
}
export function Disclosure({
    title,
    count,
    children,
    className = "",
    open = false,
}: {
    title: string;
    count?: number;
    children: ReactNode;
    className?: string;
    open?: boolean;
}) {
    return (
        <details className={`disclosure ${className}`} open={open}>
            <summary>
                <span>{title}</span>
                {count !== undefined && (
                    <span className="disclosure-count">{count}</span>
                )}
                <ChevronDown size={19} aria-hidden="true" />
            </summary>
            <div className="disclosure-body">{children}</div>
        </details>
    );
}
export function ArchiveShowcase() {
    return (
        <figure
            className="transformation"
            aria-label="Example: CSV becomes product folders in a ZIP"
        >
            <div className="csv-ticket">
                <FileText size={28} />
                <div>
                    <strong>shopify-products.csv</strong>
                    <span>Your product catalogue</span>
                </div>
                <ArrowRight size={20} />
            </div>
            <div className="archive showcase">
                <div className="archive-bar">
                    <span className="window-dots" aria-hidden="true">
                        <i />
                        <i />
                        <i />
                    </span>
                    <FolderArchive size={18} />
                    <span className="showcase-zip">Framepack.zip</span>
                    <span className="tag">EXAMPLE</span>
                </div>
                <div className="showcase-body demo-tree">
                    <div className="tree-folder">
                        <Folder size={21} />
                        <code>products/</code>
                    </div>
                    <div className="tree-branch">
                        <div className="demo-folder">
                            <Folder size={21} />
                            <code>linen-overshirt/</code>
                        </div>
                        <div className="tree-branch demo-files">
                            <div>
                                <ImageIcon size={18} />
                                <code>linen-overshirt_01.jpg</code>
                            </div>
                            <div>
                                <ImageIcon size={18} />
                                <code>linen-overshirt_02.jpg</code>
                            </div>
                        </div>
                        <div className="demo-folder second">
                            <Folder size={21} />
                            <code>canvas-tote/</code>
                        </div>
                        <div className="tree-branch demo-files second">
                            <div>
                                <ImageIcon size={18} />
                                <code>canvas-tote_01.png</code>
                            </div>
                        </div>
                    </div>
                    <div className="demo-reports">
                        <FileText size={18} />
                        <code>manifest.csv</code>
                        <FileText size={18} />
                        <code>errors.csv</code>
                    </div>
                </div>
                <div className="demo-ready">
                    <Check size={17} />
                    <span>Organized. Packed. Ready to download.</span>
                </div>
            </div>
            <figcaption>
                Example transformation · Your export follows your CSV.
            </figcaption>
        </figure>
    );
}
export function ArchivePreview() {
    return (
        <div className="example-tree" aria-label="Example ZIP structure">
            <div>
                <Folder size={18} />
                <code>products/</code>
            </div>
            <div className="tree-indent">
                <Folder size={18} />
                <code>example-product/</code>
            </div>
            <div className="tree-indent deeper">
                <FileText size={18} />
                <code>example-product_01.jpg</code>
            </div>
            <div>
                <FileText size={18} />
                <code>manifest.csv</code>
            </div>
            <div>
                <FileText size={18} />
                <code>errors.csv</code>
            </div>
            <div>
                <FileText size={18} />
                <code>README.txt</code>
            </div>
            <p>
                Example only. Final names and file types are confirmed during
                export.
            </p>
        </div>
    );
}
export function PrimaryLink({
    to = "/export",
    children = "Upload your CSV",
}: {
    to?: string;
    children?: ReactNode;
}) {
    return (
        <Link className="button primary" to={to}>
            {children}
            <ArrowRight size={17} />
        </Link>
    );
}
export function PrivateImage({
    src,
    alt,
    className = "",
    showStatus = false,
}: {
    src: string | null;
    alt: string;
    className?: string;
    showStatus?: boolean;
}) {
    const ref = useRef<HTMLSpanElement>(null);
    const [visible, setVisible] = useState(false);
    const [failed, setFailed] = useState(false);
    const [loaded, setLoaded] = useState(false);
    useEffect(() => {
        const observer = new IntersectionObserver(([entry]) => {
            if (entry.isIntersecting) {
                setVisible(true);
                observer.disconnect();
            }
        });
        if (ref.current) observer.observe(ref.current);
        return () => observer.disconnect();
    }, []);
    const safe =
        src &&
        /^\/api\/(imports|exports)\/[a-zA-Z0-9-]+\/(products\/[a-zA-Z0-9_-]+\/preview|images\/[a-f0-9]{64})$/.test(
            src,
        );
    return (
        <span ref={ref} className={`private-image ${className}`}>
            {visible && safe && !failed ? (
                <>
                    <img
                        src={src}
                        alt={alt}
                        loading="lazy"
                        decoding="async"
                        onLoad={() => setLoaded(true)}
                        onError={() => setFailed(true)}
                        style={
                            showStatus && !loaded
                                ? { visibility: "hidden" }
                                : undefined
                        }
                    />
                    {showStatus && !loaded && (
                        <span className="preview-placeholder">Loading…</span>
                    )}
                </>
            ) : (
                <>
                    <ImageIcon size={24} aria-hidden="true" />
                    {showStatus && (
                        <span className="preview-placeholder">
                            {failed || !src
                                ? "Preview unavailable"
                                : "Loading…"}
                        </span>
                    )}
                    <span className="visually-hidden">
                        {failed ? `Preview unavailable: ${alt}` : alt}
                    </span>
                </>
            )}
        </span>
    );
}

export function ArchiveTree({
    contents,
    selected,
    onSelect,
}: {
    contents: ArchiveContents;
    selected: string | null;
    onSelect: (id: string) => void;
}) {
    return (
        <div
            className="archive actual-archive"
            aria-label="Actual ZIP contents"
        >
            <div className="archive-bar">
                <span className="window-dots" aria-hidden="true">
                    <i />
                    <i />
                    <i />
                </span>
                <FolderArchive size={18} />
                <strong>{contents.fileName}</strong>
            </div>
            <div
                className="actual-tree"
                tabIndex={0}
                aria-label="Scroll archive contents"
            >
                <div className="tree-folder">
                    <Folder size={20} />
                    <code>products/</code>
                </div>
                <div className="tree-branch">
                    {contents.folders.map((folder) => (
                        <div key={folder.productId} className="result-folder">
                            <details
                                open={contents.folders.length <= 3}
                                className="folder-disclosure"
                            >
                                <summary
                                    aria-label={`Toggle ${folder.title} files`}
                                >
                                    <ChevronRight size={16} />
                                </summary>
                                <ul>
                                    {folder.files.map((file) => (
                                        <li key={file.id}>
                                            <ImageIcon size={17} />
                                            <code>{file.name}</code>
                                        </li>
                                    ))}
                                </ul>
                            </details>
                            <button
                                className="folder-filter"
                                aria-pressed={selected === folder.productId}
                                onClick={() => onSelect(folder.productId)}
                            >
                                <Folder size={19} />
                                <code>
                                    {folder.name
                                        .split("/")
                                        .filter(Boolean)
                                        .at(-1)}
                                    /
                                </code>
                                <span>{folder.files.length}</span>
                            </button>
                        </div>
                    ))}
                </div>
                <ul className="report-tree">
                    {contents.reports.map((report) => (
                        <li key={report.name}>
                            <FileText size={18} />
                            <code>{report.name}</code>
                        </li>
                    ))}
                </ul>
            </div>
        </div>
    );
}
export function Dialog({
    onClose,
    onConfirm,
    busy,
    error,
}: {
    onClose: () => void;
    onConfirm: () => void;
    busy: boolean;
    error: string | null;
}) {
    const ref = useRef<HTMLDialogElement>(null);
    useEffect(() => {
        const previous = document.activeElement as HTMLElement | null;
        const dialog = ref.current;
        dialog?.showModal();
        return () => {
            dialog?.close();
            previous?.focus();
        };
    }, []);
    return (
        <dialog
            ref={ref}
            aria-labelledby="delete-title"
            aria-describedby="delete-description"
            onKeyDown={(event) => {
                if (event.key !== "Tab") return;
                const buttons = [
                    ...event.currentTarget.querySelectorAll<HTMLButtonElement>(
                        "button:not(:disabled)",
                    ),
                ];
                if (!buttons.length) {
                    event.preventDefault();
                    return;
                }
                if (event.shiftKey && document.activeElement === buttons[0]) {
                    event.preventDefault();
                    buttons.at(-1)?.focus();
                } else if (
                    !event.shiftKey &&
                    document.activeElement === buttons.at(-1)
                ) {
                    event.preventDefault();
                    buttons[0].focus();
                }
            }}
            onCancel={(event) => {
                event.preventDefault();
                if (!busy) onClose();
            }}
        >
            <h2 id="delete-title">Delete this export?</h2>
            <p id="delete-description">
                This removes access to the ZIP in this browser session. You will
                need to export again to get another copy.
            </p>
            {error && <Notice error>{error}</Notice>}
            <div className="actions">
                <button
                    className="button"
                    autoFocus
                    onClick={onClose}
                    disabled={busy}
                >
                    Keep export
                </button>
                <button
                    className="button danger"
                    onClick={onConfirm}
                    disabled={busy}
                >
                    {busy ? "Deleting…" : "Delete export"}
                </button>
            </div>
        </dialog>
    );
}
