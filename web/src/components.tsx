import { useEffect, useRef } from "react";
import { Link } from "react-router-dom";
import {
    ArrowRight,
    Check,
    ChevronRight,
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
export function ArchivePreview({ compact = false }: { compact?: boolean }) {
    return (
        <figure
            className={`archive ${compact ? "compact" : ""}`}
            aria-label="Example ZIP structure"
        >
            <div className="archive-bar">
                <span className="window-dots" aria-hidden="true">
                    <i />
                    <i />
                    <i />
                </span>
                <span>Example ZIP contents</span>
                <span className="tag">EXAMPLE</span>
            </div>
            <div className="archive-tree">
                <div>
                    <FolderArchive size={16} />
                    <strong>framepack-example.zip</strong>
                </div>
                <ul>
                    <li>
                        <Folder size={16} />
                        <span>products/</span>
                        <ul>
                            <li>
                                <Folder size={16} />
                                <span>linen-overshirt/</span>
                                <ul>
                                    <li>
                                        <FileText size={15} />
                                        <span>linen-overshirt_01.jpg</span>
                                    </li>
                                    <li>
                                        <FileText size={15} />
                                        <span>linen-overshirt_02.jpg</span>
                                    </li>
                                </ul>
                            </li>
                            <li>
                                <Folder size={16} />
                                <span>everyday-tote/</span>
                                <ul>
                                    <li>
                                        <FileText size={15} />
                                        <span>everyday-tote_01.webp</span>
                                    </li>
                                </ul>
                            </li>
                        </ul>
                    </li>
                    {["manifest.csv", "errors.csv", "README.txt"].map(
                        (name) => (
                            <li key={name}>
                                <FileText size={15} />
                                <span>{name}</span>
                            </li>
                        ),
                    )}
                </ul>
            </div>
            <figcaption>
                <Check size={14} />
                Product folders. Traceable files.
            </figcaption>
        </figure>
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
