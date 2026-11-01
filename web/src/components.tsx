import { useEffect, useRef } from "react";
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
    Layers,
} from "lucide-react";
import type { InputHTMLAttributes, ReactNode } from "react";

export function Logo() {
    return (
        <Link className="logo" to="/" aria-label="Framepack home">
            <span className="logo-mark">
                <Layers size={20} />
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
                        <Link className="button primary small" to="/export">
                            Open exporter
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
    const photos = [
        {
            src: "stoneware-cup.jpg",
            title: "Stoneware cup",
            folder: "stoneware-cup",
            alt: "Dark glazed ceramic cup and saucer in a tableware arrangement",
        },
        {
            src: "tea-cup.jpg",
            title: "Tea cup",
            folder: "tea-cup",
            alt: "Rustic ceramic cup photographed on a neutral surface",
        },
        {
            src: "cup-and-saucer.jpg",
            title: "Pour-over set",
            folder: "pour-over-set",
            alt: "White ceramic pour-over dripper and saucer on a light table",
        },
    ];
    return (
        <figure
            className="archive showcase"
            aria-label="Example of organized product photos"
        >
            <div className="archive-bar">
                <span className="window-dots" aria-hidden="true">
                    <i />
                    <i />
                    <i />
                </span>
                <FolderArchive size={18} />
                <span className="showcase-zip">ceramics-collection.zip</span>
                <span className="tag">EXAMPLE</span>
            </div>
            <div className="showcase-body">
                <div className="showcase-heading">
                    <span>Your images, organized.</span>
                    <span>3 product folders</span>
                </div>
                <div className="showcase-photos">
                    {photos.map((photo) => (
                        <div className="sample-product" key={photo.src}>
                            <img
                                src={`/demo/${photo.src}`}
                                alt={photo.alt}
                                width="240"
                                height="300"
                                fetchPriority="high"
                            />
                            <div className="sample-product-name">
                                <Folder size={16} />
                                <span>{photo.title}</span>
                            </div>
                            <code>{photo.folder}/</code>
                        </div>
                    ))}
                </div>
                <div className="showcase-reports">
                    <FileText size={17} />
                    <span>Images in product folders. Reports included.</span>
                </div>
                <Disclosure title="Example folder structure">
                    <ArchivePreview />
                </Disclosure>
            </div>
            <figcaption>
                Illustrative product photos. Your export follows your CSV.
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
    children = "Open exporter",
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
