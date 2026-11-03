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
import { Help } from "./pages";
import { Landing } from "./Landing";
import { Exporter } from "./Exporter";
import "./styles.css";
import "./redesign.css";
import "./landing.css";
import "./app-system.css";

export function App() {
    const location = useLocation();
    const [jobProgress, setJobProgress] = useState<{
        id: string;
        status: "active" | "ready" | "stopped";
    } | null>(null);
    const currentJob =
        location.pathname === `/exports/${jobProgress?.id}`
            ? jobProgress
            : null;
    const terminal = currentJob?.status === "stopped";
    const step =
        location.pathname === "/export"
            ? 0
            : /^\/imports\/[^/]+$/.test(location.pathname)
              ? 1
              : /^\/exports\/[^/]+$/.test(location.pathname)
                ? terminal
                    ? undefined
                    : currentJob?.status === "ready"
                      ? 3
                      : 2
                : undefined;
    useEffect(() => {
        document.title = `${location.pathname === "/" ? "Your product images. Neatly packed." : location.pathname === "/help" ? "Help" : "Image exporter"} - Framepack`;
    }, [location.pathname, step]);
    useEffect(() => {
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
    }, [location.pathname, location.hash]);
    return (
        <>
            <a className="skip-link" href="#main">
                Skip to content
            </a>
            <Header
                step={step}
                landing={location.pathname === "/"}
                terminal={terminal}
            />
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
                            <Exporter mode="job" onTerminal={setJobProgress} />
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
