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
import type { InputHTMLAttributes, ReactNode } from "react";
import {
    loadPrivateImage,
    TransientPreviewError,
} from "./private-image-request";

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
export function Header({
    step,
    landing = false,
    terminal = false,
}: {
    step?: number;
    landing?: boolean;
    terminal?: boolean;
}) {
    const header = useRef<HTMLElement>(null);
    useEffect(() => {
        const element = header.current;
        if (!element) return;
        const measure = () => {
            const zoom = Number.parseFloat(getComputedStyle(document.documentElement).zoom) || 1;
            document.documentElement.style.setProperty(
                "--header-height",
                `${element.getBoundingClientRect().height / zoom}px`,
            );
        };
        measure();
        const observer =
            typeof ResizeObserver === "undefined"
                ? null
                : new ResizeObserver(measure);
        observer?.observe(element);
        window.addEventListener("resize", measure);
        return () => {
            observer?.disconnect();
            window.removeEventListener("resize", measure);
            document.documentElement.style.removeProperty("--header-height");
        };
    }, []);
    return (
        <header
            ref={header}
            className={`site-header ${landing ? "landing-header" : step !== undefined || terminal ? "workflow-header" : "simple-header"}`}
        >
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
                                                <>
                                                    <Check
                                                        size={13}
                                                        aria-hidden="true"
                                                    />
                                                    <span className="visually-hidden">
                                                        Completed:{" "}
                                                    </span>
                                                </>
                                            ) : (
                                                <>
                                                    <span
                                                        className="step-dot"
                                                        aria-hidden="true"
                                                    />
                                                    {i > step && (
                                                        <span className="visually-hidden">
                                                            Upcoming:{" "}
                                                        </span>
                                                    )}
                                                </>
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
                {terminal && (
                    <div className="steps terminal-step" role="status">
                        Export ended
                    </div>
                )}
                <nav aria-label="Main navigation">
                    {step === undefined && !terminal && (
                        <Link className="how-link" to="/#how-it-works">
                            How it works
                        </Link>
                    )}
                    {landing && (
                        <Link className="inside-link" to="/#whats-inside">
                            What’s inside
                        </Link>
                    )}
                    <Link className="header-help" to="/help">
                        Help
                    </Link>
                    {step === undefined && !terminal && (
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
    onFailure,
}: {
    src: string | null;
    alt: string;
    className?: string;
    showStatus?: boolean;
    onFailure?: (retryable: boolean) => void;
}) {
    const ref = useRef<HTMLSpanElement>(null);
    const [visible, setVisible] = useState(false);
    const [failed, setFailed] = useState(false);
    const [objectUrl, setObjectUrl] = useState<string | null>(null);
    const failureRef = useRef(onFailure);
    useEffect(() => {
        failureRef.current = onFailure;
    }, [onFailure]);
    useEffect(() => {
        const observer = new IntersectionObserver(
            ([entry]) => {
                setVisible(entry.isIntersecting);
            },
            { rootMargin: "500px 0px" },
        );
        if (ref.current) observer.observe(ref.current);
        return () => observer.disconnect();
    }, []);
    const safe =
        src &&
        /^\/api\/(imports|exports)\/[a-zA-Z0-9-]+\/(products\/[a-zA-Z0-9_-]+\/preview|images\/[a-f0-9]{64})$/.test(
            src,
        );
    useEffect(() => {
        if (!visible || !safe || !src) return;
        const controller = new AbortController();
        void loadPrivateImage(src, controller.signal)
            .then((url) => {
                if (controller.signal.aborted) URL.revokeObjectURL(url);
                else setObjectUrl(url);
            })
            .catch((error: unknown) => {
                if (!controller.signal.aborted) {
                    setFailed(true);
                    failureRef.current?.(
                        error instanceof TransientPreviewError,
                    );
                }
            });
        return () => {
            controller.abort();
            setObjectUrl((url) => {
                if (url) URL.revokeObjectURL(url);
                return null;
            });
        };
    }, [visible, safe, src]);
    return (
        <span ref={ref} className={`private-image ${className}`}>
            {objectUrl && !failed ? (
                <>
                    <img
                        src={objectUrl}
                        alt={alt}
                        decoding="async"
                        onError={() => setFailed(true)}
                    />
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
