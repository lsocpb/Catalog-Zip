import { StrictMode, useEffect, useState } from "react";
import { createRoot } from "react-dom/client";
import {
    BrowserRouter,
    Link,
    Route,
    Routes,
    useLocation,
} from "react-router-dom";
import "@fontsource-variable/inter";
import { Header, Footer } from "./components";
import { Landing, Help } from "./pages";
import { Exporter } from "./Exporter";
import "./styles.css";
import "./redesign.css";

export function App() {
    const location = useLocation();
    const [finishedJob, setFinishedJob] = useState<string | null>(null);
    const step =
        location.pathname === "/export"
            ? 0
            : /^\/imports\/[^/]+$/.test(location.pathname)
              ? 1
              : /^\/exports\/[^/]+$/.test(location.pathname)
                ? location.pathname === `/exports/${finishedJob}`
                    ? 3
                    : 2
                : undefined;
    useEffect(() => {
        document.title = `${step === undefined ? (location.pathname === "/help" ? "Help" : "Your product images. Neatly packed.") : "Image exporter"} — Framepack`;
        if (location.hash)
            requestAnimationFrame(() =>
                document
                    .getElementById(location.hash.slice(1))
                    ?.scrollIntoView(),
            );
        else {
            window.scrollTo(0, 0);
            document.querySelector<HTMLElement>("main")?.focus();
        }
    }, [location.pathname, location.hash, step]);
    return (
        <>
            <a className="skip-link" href="#main">
                Skip to content
            </a>
            <Header step={step} />
            <main id="main" tabIndex={-1}>
                <Routes>
                    <Route path="/" element={<Landing />} />
                    <Route path="/help" element={<Help />} />
                    <Route
                        path="/export"
                        element={<Exporter mode="upload" />}
                    />
                    <Route
                        path="/imports/:id"
                        element={<Exporter mode="review" />}
                    />
                    <Route
                        path="/exports/:id"
                        element={
                            <Exporter mode="job" onTerminal={setFinishedJob} />
                        }
                    />
                    <Route
                        path="*"
                        element={
                            <div className="narrow outcome-page">
                                <h1>Page not found</h1>
                                <Link className="button primary" to="/">
                                    Return to Framepack
                                </Link>
                            </div>
                        }
                    />
                </Routes>
            </main>
            <Footer />
        </>
    );
}
createRoot(document.getElementById("root")!).render(
    <StrictMode>
        <BrowserRouter>
            <App />
        </BrowserRouter>
    </StrictMode>,
);
