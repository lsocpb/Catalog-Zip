// Session-scoped recovery hints only. Cookies and CSRF secrets never enter storage.
export function readStored<T>(key: string): T | null {
    try {
        return JSON.parse(sessionStorage.getItem(key) ?? "null") as T | null;
    } catch {
        return null;
    }
}
export function store(key: string, value: unknown) {
    try {
        if (value === null) sessionStorage.removeItem(key);
        else sessionStorage.setItem(key, JSON.stringify(value));
    } catch {
        /* Routes still recover resources when browser storage is disabled. */
    }
}
