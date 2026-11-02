const imageQueue: Array<() => void> = [];
let activeImages = 0;
export class TransientPreviewError extends Error {}

function imageSlot(signal: AbortSignal): Promise<() => void> {
    return new Promise((resolve, reject) => {
        const start = () => {
            if (signal.aborted) {
                reject(signal.reason);
                return;
            }
            activeImages++;
            resolve(() => {
                activeImages--;
                imageQueue.shift()?.();
            });
        };
        if (activeImages < 4) start();
        else {
            imageQueue.push(start);
            signal.addEventListener(
                "abort",
                () => {
                    const index = imageQueue.indexOf(start);
                    if (index >= 0) imageQueue.splice(index, 1);
                    reject(signal.reason);
                },
                { once: true },
            );
        }
    });
}

export async function loadPrivateImage(
    src: string,
    signal: AbortSignal,
): Promise<string> {
    for (let attempt = 0; attempt < 3; attempt++) {
        const release = await imageSlot(signal);
        let response: Response | null = null;
        let imageUrl: string | null = null;
        try {
            response = await fetch(src, {
                credentials: "same-origin",
                cache: "no-store",
                signal,
            });
            if (response.ok)
                imageUrl = URL.createObjectURL(await response.blob());
        } catch (error) {
            if (signal.aborted) throw error;
        } finally {
            release();
        }
        if (imageUrl) return imageUrl;
        if (response && ![429, 502, 503, 504].includes(response.status))
            throw new Error("Preview unavailable");
        if (attempt === 2)
            throw new TransientPreviewError("Preview temporarily unavailable");
        const header = response?.headers.get("Retry-After");
        const seconds = header ? Number(header) : NaN;
        const retryAfter = Number.isFinite(seconds)
            ? seconds * 1000
            : header
              ? Date.parse(header) - Date.now()
              : NaN;
        const delay =
            Number.isFinite(retryAfter) && retryAfter > 0
                ? Math.min(5000, retryAfter) + Math.random() * 300
                : 400 * 2 ** attempt + Math.random() * 300;
        await new Promise<void>((resolve, reject) => {
            const timer = setTimeout(resolve, delay);
            signal.addEventListener(
                "abort",
                () => {
                    clearTimeout(timer);
                    reject(signal.reason);
                },
                { once: true },
            );
        });
    }
    throw new Error("Preview unavailable");
}
