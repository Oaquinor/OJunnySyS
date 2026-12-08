// Keep the exact command until the server confirms its result. A second tab must recover it first.
function read(key) {
    const raw = localStorage.getItem(key);
    if (!raw) return null;
    const pending = JSON.parse(raw);
    if (!pending?.request?.idempotencyKey || !pending?.request?.invoice?.lines?.length || !pending?.preview?.pricingVersion)
        throw new Error("La emisión pendiente no se puede interpretar; se conserva para recuperación.");
    return pending;
}

export function load(key) { return read(key); }

async function exclusive(key, action) {
    if (!navigator.locks) throw new Error("Se requiere un navegador compatible con bloqueos de almacenamiento.");
    return navigator.locks.request(key, { mode: "exclusive" }, action);
}

export async function save(key, pending) {
    return exclusive(key, () => {
        const existing = read(key);
        if (existing && existing.request.idempotencyKey !== pending.request.idempotencyKey)
            throw new Error("Existe otra emisión pendiente. Recupérala antes de iniciar otra factura.");
        localStorage.setItem(key, JSON.stringify(pending));
    });
}

export async function clear(key, idempotencyKey) {
    return exclusive(key, () => {
        const existing = read(key);
        if (existing && existing.request.idempotencyKey !== idempotencyKey)
            throw new Error("Otra emisión está pendiente; no se elimina su recuperación.");
        localStorage.removeItem(key);
    });
}
