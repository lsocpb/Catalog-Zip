import { Link } from "react-router-dom";
import {
    ArrowRight,
    FileText,
    FolderArchive,
    ListChecks,
    Folder,
    FileImage,
    RotateCcw,
} from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { Disclosure, PrimaryLink } from "./components";

const products = [
    {
        title: "Linen Overshirt",
        handle: "linen-overshirt",
        files: ["linen-overshirt_01.jpg", "linen-overshirt_02.jpg"],
    },
    {
        title: "Canvas Tote",
        handle: "canvas-tote",
        files: ["canvas-tote_01.png"],
    },
    {
        title: "Ceramic Cup",
        handle: "ceramic-cup",
        files: ["ceramic-cup_01.webp"],
    },
];
const reports = ["manifest.csv", "errors.csv", "README.txt"];
const faqs = [
    [
        "Do I need to connect my Shopify store?",
        "No. Upload a product CSV exported from Shopify. No store login, API key or app installation is needed.",
    ],
    [
        "Where do I get the CSV?",
        "In your Shopify admin, open Products, choose Export, and save the product CSV. Keep it as UTF-8.",
    ],
    [
        "What happens if an image cannot be downloaded?",
        "If at least one image succeeds, the ZIP contains the available images and errors.csv lists the problems. If all sources fail, no ZIP is created.",
    ],
    [
        "How long are my files available?",
        "Imports last one hour, or while an active job needs them. Results are available for one hour after completion; you can delete a result earlier.",
    ],
];

function Transformation() {
    const ref = useRef<HTMLElement>(null);
    const [run, setRun] = useState(0);
    useEffect(() => {
        const node = ref.current;
        if (
            !node ||
            !("IntersectionObserver" in window) ||
            window.matchMedia("(prefers-reduced-motion: reduce)").matches
        )
            return;
        const observer = new IntersectionObserver(
            ([entry]) => {
                if (entry.isIntersecting) {
                    setRun(1);
                    observer.disconnect();
                }
            },
            { threshold: 0.2 },
        );
        observer.observe(node);
        return () => observer.disconnect();
    }, []);
    return (
        <figure className="landing-demo" ref={ref}>
            <figcaption className="demo-caption">
                <span>An example transformation</span>
                <button type="button" onClick={() => setRun((n) => n + 1)}>
                    <RotateCcw size={14} /> Replay
                </button>
            </figcaption>
            <p className="landing-sr">
                Example: a Shopify CSV is grouped into products, then packaged
                as product image folders with a manifest, error report and
                README in a ZIP.
            </p>
            <div
                key={run}
                className={`demo-window ${run ? "playing" : ""}`}
                aria-hidden="true"
            >
                <div className="demo-top">
                    <span className="demo-dots">
                        <i />
                        <i />
                        <i />
                    </span>
                    <span>From catalogue to package</span>
                    <span>EXAMPLE</span>
                </div>
                <div className="demo-columns">
                    <div className="demo-input">
                        <div className="demo-label">
                            01 / READ THE CATALOGUE
                        </div>
                        <div className="demo-file">
                            <FileText size={21} />
                            <div>
                                <strong>products.csv</strong>
                                <small>Shopify product export</small>
                            </div>
                        </div>
                        <div className="demo-table">
                            <div>
                                <span>PRODUCT</span>
                                <span>IMAGE</span>
                            </div>
                            {products.map((p, i) => (
                                <div key={p.handle}>
                                    <span>{p.title}</span>
                                    <span>
                                        {i === 0 ? "2 files" : "1 file"}
                                    </span>
                                </div>
                            ))}
                        </div>
                    </div>
                    <div className="demo-arrow">
                        <ArrowRight size={20} />
                    </div>
                    <div className="demo-output">
                        <div className="demo-label">
                            02 / ORGANIZE THE FILES
                        </div>
                        <div className="demo-root">
                            <Folder size={18} />
                            <code>products/</code>
                        </div>
                        {products.map((p, i) => (
                            <div
                                className={`demo-product product-${i}`}
                                key={p.handle}
                            >
                                <div>
                                    <Folder size={17} />
                                    <code>{p.handle}/</code>
                                </div>
                                <div className="demo-children">
                                    {p.files.map((f) => (
                                        <div key={f}>
                                            <FileImage size={15} />
                                            <code>{f}</code>
                                        </div>
                                    ))}
                                </div>
                            </div>
                        ))}
                        <div className="demo-report">
                            {reports.map((r) => (
                                <div key={r}>
                                    <FileText size={15} />
                                    <code>{r}</code>
                                </div>
                            ))}
                        </div>
                    </div>
                </div>
                <div className="demo-bottom">
                    <span>03 / PACKAGE THE ZIP</span>
                    <strong>
                        <FolderArchive size={18} /> Framepack.zip{" "}
                        <span>Ready</span>
                    </strong>
                </div>
            </div>
        </figure>
    );
}

export function Landing() {
    useEffect(() => {
        if (!("IntersectionObserver" in window) || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
        const observer = new IntersectionObserver((entries) => {
            entries.forEach((entry) => {
                if (entry.isIntersecting) {
                    entry.target.classList.add("landing-revealed");
                    observer.unobserve(entry.target);
                }
            });
        }, { threshold: 0.1 });
        document.querySelectorAll(".landing-section").forEach((section) => observer.observe(section));
        return () => observer.disconnect();
    }, []);
    return (
        <div className="landing">
            <section className="landing-hero">
                <h1>
                    Your product images.
                    <br />
                    <em>Beautifully organized.</em>
                </h1>
                <p>
                    Turn your Shopify CSV into product folders, image files, and
                    useful reports - all in one ZIP.
                </p>
                <div className="landing-actions">
                    <PrimaryLink />
                    <a href="#how-it-works">
                        See how it works <ArrowRight size={16} />
                    </a>
                </div>
                <p className="landing-trust">
                    No Shopify login or app installation required.
                </p>
                <Transformation />
            </section>
            <section className="landing-section landing-how" id="how-it-works">
                <div className="landing-wrap">
                    <div className="landing-section-head">
                        <h2>
                            From catalogue
                            <br />
                            <em>to collection.</em>
                        </h2>
                        <p>
                            Three simple steps take your product images from a
                            spreadsheet to a package you can use.
                        </p>
                    </div>
                    <ol className="landing-steps">
                        {[
                            [
                                <FileText size={28} />,
                                "Upload the product CSV",
                                "Export your products from Shopify and bring the CSV to Framepack.",
                                "products.csv",
                            ],
                            [
                                <ListChecks size={28} />,
                                "Choose the products",
                                "Review your catalogue and select the products you need.",
                                "Linen Overshirt",
                            ],
                            [
                                <FolderArchive size={28} />,
                                "Download the organized ZIP",
                                "Get the available images and reports together in one package.",
                                "Framepack.zip",
                            ],
                        ].map(([icon, title, copy, label], i) => (
                            <li key={String(title)}>
                                <div className="step-visual">
                                    {icon}
                                    <span>{label}</span>
                                    <small>0{i + 1}</small>
                                </div>
                                <h3>{title}</h3>
                                <p>{copy}</p>
                            </li>
                        ))}
                    </ol>
                </div>
            </section>
            <section
                className="landing-section landing-inside"
                id="whats-inside"
            >
                <div className="landing-wrap inside-grid">
                    <div>
                        <h2>
                            Everything in its
                            <br />
                            <em>right place.</em>
                        </h2>
                        <p>
                            Hand off images to an agency or prepare a migration
                            with a package that keeps the connection to your
                            catalogue clear.
                        </p>
                        <Link to="/help#folders">
                            Explore naming and reports <ArrowRight size={16} />
                        </Link>
                    </div>
                    <div className="inside-list">
                        {[
                            [
                                "Product folders",
                                "Images grouped by product handle, with numbered files in a predictable order.",
                            ],
                            [
                                "manifest.csv",
                                "Maps product and image associations to exported files.",
                            ],
                            [
                                "errors.csv",
                                "Records relevant warnings and image download problems.",
                            ],
                            [
                                "README.txt",
                                "Explains the package, naming and spreadsheet protection.",
                            ],
                        ].map(([title, copy]) => (
                            <div key={title}>
                                <h3>
                                    {title.includes(".") ? (
                                        <code>{title}</code>
                                    ) : (
                                        title
                                    )}
                                </h3>
                                <p>{copy}</p>
                            </div>
                        ))}
                    </div>
                </div>
            </section>
            <section className="landing-section landing-faq">
                <div className="landing-wrap faq-grid">
                    <h2>Good to know.</h2>
                    <div>
                        {faqs.map(([q, a]) => (
                            <Disclosure key={q} title={q}>
                                <p>{a}</p>
                            </Disclosure>
                        ))}
                        <Link to="/help">
                            More answers in Help <ArrowRight size={16} />
                        </Link>
                    </div>
                </div>
            </section>
            <section className="landing-end">
                <h2>
                    Ready to bring your
                    <br />
                    <em>images together?</em>
                </h2>
                <PrimaryLink />
            </section>
        </div>
    );
}
