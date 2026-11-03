import { PrimaryLink } from "./components";
export function Help() {
    return (
        <div className="help container">
            <header>
                <h1>A little help, neatly organized.</h1>
                <p className="lead">
                    Everything you need to get from Shopify CSV to image
                    folders.
                </p>
            </header>
            <div className="help-layout">
                <nav aria-label="Help topics">
                    {[
                        ["shopify", "Export from Shopify"],
                        ["format", "Supported CSV"],
                        ["limits", "Limits"],
                        ["folders", "Folders & variants"],
                        ["failures", "Missing images"],
                        ["privacy", "Availability & deletion"],
                    ].map(([id, title]) => (
                        <a key={id} href={`#${id}`}>
                            {title}
                        </a>
                    ))}
                    <PrimaryLink />
                </nav>
                <article>
                    <section id="shopify">
                        <h2>Export your products from Shopify</h2>
                        <ol>
                            <li>
                                In your Shopify admin, open{" "}
                                <strong>Products</strong>.
                            </li>
                            <li>
                                Choose <strong>Export</strong> and the products
                                you want to include.
                            </li>
                            <li>
                                Choose a CSV export and save the file. Keep it
                                as UTF-8 CSV.
                            </li>
                            <li>
                                Open Framepack, choose your file and review the
                                products before exporting images.
                            </li>
                        </ol>
                        <p>
                            No Shopify connection or credentials are required.
                            Framepack processes the file on the server.
                        </p>
                    </section>
                    <section id="format">
                        <h2>Supported CSV and images</h2>
                        <p>
                            Use UTF-8, with or without BOM. Quoted commas,
                            multiline fields and LF or CRLF line endings are
                            supported. Extra columns are ignored.
                        </p>
                        <p>
                            A handle column and at least one recognized image
                            column are required. Headers are trimmed and matched
                            without case sensitivity.
                        </p>
                        <dl className="definition-list">
                            <dt>Product handle</dt>
                            <dd>Handle · URL handle</dd>
                            <dt>Gallery image</dt>
                            <dd>Image Src · Product image URL</dd>
                            <dt>Variant image</dt>
                            <dd>Variant Image · Variant image URL</dd>
                            <dt>Optional fields</dt>
                            <dd>Title · Variant SKU or SKU · Image Position</dd>
                        </dl>
                        <p>
                            Only HTTPS images on <code>cdn.shopify.com</code>,
                            port 443, are supported. Redirects and unsafe
                            destinations are blocked. JPEG, PNG and WebP need
                            matching content types and signatures. Images are
                            kept unchanged; no conversion or full image decoding
                            is promised.
                        </p>
                    </section>
                    <section id="limits">
                        <h2>Keep exports within these limits</h2>
                        <dl className="definition-list">
                            <dt>CSV file</dt>
                            <dd>5 MiB · 10,000 parsed records</dd>
                            <dt>One export</dt>
                            <dd>
                                100 selected products · 500 unique source URLs ·
                                1,000 planned image files
                            </dd>
                            <dt>Images</dt>
                            <dd>
                                20 MiB per attempt · 250 MiB response bytes in
                                total, including retries
                            </dd>
                            <dt>Archive</dt>
                            <dd>
                                500 MiB uncompressed image bytes, counting
                                product copies · 20 MiB reports
                            </dd>
                            <dt>Duration</dt>
                            <dd>10 minutes, including time in the queue</dd>
                            <dt>Session</dt>
                            <dd>
                                One active export · five export starts per hour
                                · five imports
                            </dd>
                        </dl>
                        <p>
                            Shared queue, storage and request limits can also
                            delay admission. If a limit is reached, reduce the
                            selection or wait before trying again.
                        </p>
                    </section>
                    <section id="folders">
                        <h2>Product folders and variant links</h2>
                        <p>
                            Products are grouped by handle. Folder names use
                            safe characters and stay within 80 characters.
                            Colliding names receive stable suffixes. Gallery
                            positions determine image order, followed by
                            unpositioned and variant-only images.
                        </p>
                        <p>
                            Each distinct image appears once per product. A
                            source shared by several products is downloaded once
                            and copied into their folders. A product can have
                            several SKUs, including missing or repeated SKUs.
                            Gallery images are never automatically assigned to
                            all variants.
                        </p>
                        <p>
                            Explicit variant-image associations are preserved by
                            source record in <code>manifest.csv</code>. Selected
                            products without images get a <code>no_image</code>{" "}
                            record in a mixed export. They do not create empty
                            image folders.
                        </p>
                        <p>
                            Review shows the image count per product and lazily
                            loads one representative image through Framepack’s
                            protected API. Preview failures do not affect
                            selection or export. Images above the 1 MiB preview
                            limit use a placeholder. Final paths and types are
                            confirmed during export; the finished preview reads
                            the actual ZIP.
                        </p>
                    </section>
                    <section id="failures">
                        <h2>When some images are missing</h2>
                        <p>
                            A partial result is still useful: download the ZIP
                            with the successful images and inspect{" "}
                            <code>errors.csv</code>. The manifest connects files
                            to their source references; <code>README.txt</code>{" "}
                            explains naming and spreadsheet protection. Failed
                            images leave numbering gaps.
                        </p>
                        <p>
                            If every source fails, there is no download.
                            Temporary transport failures, timeouts, 429 and
                            selected server errors can be retried up to twice. A
                            404, unsupported source, invalid image or size
                            violation is not retried.
                        </p>
                        <p>
                            Processed sources are a work counter, not archive
                            completion. Wait for the finished result before
                            downloading. Cancellation is confirmed only after
                            the backend stops the job.
                        </p>
                    </section>
                    <section id="privacy">
                        <h2>Availability, sessions and deletion</h2>
                        <p>
                            The raw CSV is discarded after parsing. Required
                            normalized fields remain for one hour, or while an
                            active job needs them. A completed result is
                            available for one hour after completion. Anonymous
                            browser sessions last 24 hours; switching browser or
                            losing the session prevents access to its resources.
                        </p>
                        <p>
                            Delete export immediately removes access and
                            requests cleanup. An already open download may
                            finish within five minutes. Cleanup runs every
                            minute and retries temporary deletion errors.
                            Deletion is not a guarantee of forensic erasure from
                            SQLite, backups or the underlying disk.
                        </p>
                        <p>
                            Content-free job metadata is retained for seven
                            days. Keep your downloaded ZIP private: reports
                            contain product details and full source URLs.
                            Refreshing or closing the page does not cancel an
                            accepted job; return in the same browser session to
                            its URL.
                        </p>
                    </section>
                </article>
            </div>
        </div>
    );
}
