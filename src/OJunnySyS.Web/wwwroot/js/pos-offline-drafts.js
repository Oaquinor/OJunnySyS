let databasePromise;
let currentScope;

function openDatabase() {
    if (databasePromise) return databasePromise;
    let blocked = false;
    databasePromise = new Promise((resolve, reject) => {
        const request = indexedDB.open("ojunnysy-pos-private-v1", 2);
        request.onupgradeneeded = () => {
            const db = request.result;
            if (!db.objectStoreNames.contains("keys")) db.createObjectStore("keys");
            if (!db.objectStoreNames.contains("drafts")) db.createObjectStore("drafts");
            if (!db.objectStoreNames.contains("draftItems")) db.createObjectStore("draftItems");
            if (!db.objectStoreNames.contains("catalogs")) db.createObjectStore("catalogs");
        };
        request.onsuccess = () => {
            const db = request.result;
            if (blocked) { db.close(); return; }
            db.onversionchange = () => { db.close(); databasePromise = undefined; };
            resolve(db);
        };
        request.onerror = () => { databasePromise = undefined; reject(request.error || new Error("No se pudo abrir el almacenamiento local.")); };
        request.onblocked = () => { blocked = true; databasePromise = undefined; reject(new Error("Cierra las otras pestañas del POS para actualizar el almacenamiento local.")); };
    });
    return databasePromise;
}

function requestResult(request) {
    return new Promise((resolve, reject) => {
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error || new Error("Falló una operación de almacenamiento local."));
    });
}

async function read(storeName, key) {
    const db = await openDatabase();
    return requestResult(db.transaction(storeName, "readonly").objectStore(storeName).get(key));
}

async function write(storeName, key, value) {
    const db = await openDatabase();
    const transaction = db.transaction(storeName, "readwrite");
    transaction.objectStore(storeName).put(value, key);
    return new Promise((resolve, reject) => {
        transaction.oncomplete = resolve;
        transaction.onerror = () => reject(transaction.error || new Error("No se pudo guardar el borrador."));
        transaction.onabort = () => reject(transaction.error || new Error("Se canceló el guardado local."));
    });
}

async function addIfAbsent(storeName, key, value) {
    const db = await openDatabase();
    const transaction = db.transaction(storeName, "readwrite");
    const request = transaction.objectStore(storeName).add(value, key);
    let alreadyExists = false;
    return new Promise((resolve, reject) => {
        request.onerror = event => {
            if (request.error?.name === "ConstraintError") {
                alreadyExists = true;
                event.preventDefault();
                event.stopPropagation();
            }
        };
        transaction.oncomplete = () => resolve(!alreadyExists);
        transaction.onerror = () => reject(transaction.error || new Error("No se pudo inicializar el almacenamiento local."));
        transaction.onabort = () => reject(transaction.error || new Error("Se canceló la inicialización del almacenamiento local."));
    });
}

async function remove(storeName, key) {
    const db = await openDatabase();
    const transaction = db.transaction(storeName, "readwrite");
    transaction.objectStore(storeName).delete(key);
    return new Promise((resolve, reject) => {
        transaction.oncomplete = resolve;
        transaction.onerror = () => reject(transaction.error || new Error("No se pudo borrar el borrador local."));
    });
}

export async function initialize(userId, tenantId) {
    if (!globalThis.crypto?.subtle || !globalThis.indexedDB || !userId || !tenantId)
        throw new Error("Este navegador no permite guardar borradores POS cifrados para esta sesión.");
    const scopeBytes = new TextEncoder().encode(`${tenantId}:${userId}`);
    const scopeHash = await crypto.subtle.digest("SHA-256", scopeBytes);
    currentScope = Array.from(new Uint8Array(scopeHash), byte => byte.toString(16).padStart(2, "0")).join("");
    let key = await read("keys", currentScope);
    if (!key) {
        const generatedKey = await crypto.subtle.generateKey({ name: "AES-GCM", length: 256 }, false, ["encrypt", "decrypt"]);
        if (await addIfAbsent("keys", currentScope, generatedKey)) key = generatedKey;
        else key = await read("keys", currentScope);
        if (!key) throw new Error("No se pudo recuperar la clave cifrada de esta sesión.");
    }
}

async function encrypt(value) {
    if (!currentScope) throw new Error("El almacenamiento POS no está asociado a la sesión actual.");
    const key = await read("keys", currentScope);
    const iv = crypto.getRandomValues(new Uint8Array(12));
    const plainText = new TextEncoder().encode(JSON.stringify(value));
    const cipherText = await crypto.subtle.encrypt({ name: "AES-GCM", iv }, key, plainText);
    return { iv: Array.from(iv), cipherText };
}

async function decrypt(record) {
    if (!record || !currentScope) return null;
    const key = await read("keys", currentScope);
    const plainText = await crypto.subtle.decrypt({ name: "AES-GCM", iv: new Uint8Array(record.iv) }, key, record.cipherText);
    return JSON.parse(new TextDecoder().decode(plainText));
}

async function getLegacyDraftId(draft, index) {
    const payload = JSON.stringify(draft);
    const input = new TextEncoder().encode(`${currentScope}:legacy:${index}:${payload}`);
    const digest = await crypto.subtle.digest("SHA-256", input);
    const fingerprint = Array.from(new Uint8Array(digest), byte => byte.toString(16).padStart(2, "0")).join("");
    return `legacy-${fingerprint}`;
}

function sanitizeDraft(draft) {
    const safe = { ...draft };
    delete safe.customerId;
    delete safe.sellerId;
    delete safe.isCredit;
    delete safe.dueDate;
    delete safe.tenders;
    return safe;
}

function hasTransientCheckoutDetails(draft) {
    return "customerId" in draft || "sellerId" in draft || "isCredit" in draft || "dueDate" in draft || "tenders" in draft;
}

async function generateSigningIdentity() {
    const generated = await crypto.subtle.generateKey({ name: "ECDSA", namedCurve: "P-256" }, true, ["sign", "verify"]);
    const publicKey = new Uint8Array(await crypto.subtle.exportKey("spki", generated.publicKey));
    const privateBytes = await crypto.subtle.exportKey("pkcs8", generated.privateKey);
    const privateKey = await crypto.subtle.importKey("pkcs8", privateBytes, { name: "ECDSA", namedCurve: "P-256" }, false, ["sign"]);
    const device = {
        deviceId: crypto.randomUUID(),
        privateKey,
        publicKey: btoa(String.fromCharCode(...publicKey)),
    };
    await write("keys", `${currentScope}:signing`, device);
    return { deviceId: device.deviceId, publicKey: device.publicKey };
}

export async function getDeviceIdentity() {
    if (!currentScope) throw new Error("El almacenamiento POS no está asociado a la sesión actual.");
    const device = await read("keys", `${currentScope}:signing`);
    return device ? { deviceId: device.deviceId, publicKey: device.publicKey } : null;
}

export async function enrollDeviceIdentity() {
    if (!currentScope) throw new Error("El almacenamiento POS no está asociado a la sesión actual.");
    return (await getDeviceIdentity()) ?? await generateSigningIdentity();
}

export async function rotateDeviceIdentity() {
    if (!currentScope) throw new Error("El almacenamiento POS no está asociado a la sesión actual.");
    return generateSigningIdentity();
}

export async function signOfflinePayload(payload) {
    if (!currentScope || typeof payload !== "string") throw new Error("No se pudo preparar la firma del borrador POS.");
    const device = await read("keys", `${currentScope}:signing`);
    if (!device?.privateKey) throw new Error("Este navegador no tiene una clave de dispositivo inscrita.");
    const signature = await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, device.privateKey, new TextEncoder().encode(payload));
    return btoa(String.fromCharCode(...new Uint8Array(signature)));
}

export async function clearDeviceIdentity() {
    if (!currentScope) return;
    await remove("keys", `${currentScope}:signing`);
    await remove("keys", currentScope);
    await clearDraft();
    await remove("catalogs", currentScope);
    const key = await crypto.subtle.generateKey({ name: "AES-GCM", length: 256 }, false, ["encrypt", "decrypt"]);
    await write("keys", currentScope, key);
}

export async function saveDraft(draft) {
    if (!draft?.lines?.length) return clearDraft();
    const draftId = draft.draftId || crypto.randomUUID();
    const nextDraft = sanitizeDraft({ ...draft, draftId });
    await write("draftItems", `${currentScope}:${draftId}`, await encrypt(nextDraft));
    return draftId;
}

export async function loadDraft() {
    const drafts = await loadDrafts();
    return drafts.sort((left, right) => Number(right.pendingCheckout != null) - Number(left.pendingCheckout != null)
        || Date.parse(right.savedAtUtc) - Date.parse(left.savedAtUtc))[0] ?? null;
}

export async function loadDrafts() {
    try {
        const db = await openDatabase();
        const keys = await requestResult(db.transaction("draftItems", "readonly").objectStore("draftItems").getAllKeys());
        const prefix = `${currentScope}:`;
        const drafts = [];
        for (const key of keys.filter(value => typeof value === "string" && value.startsWith(prefix))) {
            try {
                const stored = await read("draftItems", key);
                const draft = await decrypt(stored);
                if (draft?.lines?.length) {
                    const restored = { ...draft, draftId: draft.draftId || key.slice(prefix.length) };
                    const safe = sanitizeDraft(restored);
                    if (hasTransientCheckoutDetails(restored)) await write("draftItems", key, await encrypt(safe));
                    drafts.push(safe);
                }
            }
            catch {
                throw new Error("No se pudo recuperar una orden cifrada. Sus datos se conservaron; vuelve a intentar desde este dispositivo.");
            }
        }

        // Migrate the v1 aggregate record lazily. Each order becomes an independent
        // encrypted record so concurrent tabs cannot overwrite one another's queue.
        let legacy;
        try { legacy = await decrypt(await read("drafts", currentScope)); }
        catch {
            throw new Error("No se pudo recuperar la cola anterior de órdenes. Sus datos se conservaron.");
        }
        if (legacy) {
            const legacyDrafts = await Promise.all((Array.isArray(legacy) ? legacy : [legacy])
                .filter(draft => draft?.lines?.length)
                .map(async (draft, index) => sanitizeDraft({
                    ...draft,
                    draftId: draft.draftId || await getLegacyDraftId(draft, index),
                })));
            for (const draft of legacyDrafts) {
                if (!drafts.some(item => item.draftId === draft.draftId)) {
                    await write("draftItems", `${prefix}${draft.draftId}`, await encrypt(draft));
                    drafts.push(draft);
                }
            }
            await remove("drafts", currentScope);
        }
        return drafts;
    }
    catch (error) {
        throw error instanceof Error ? error : new Error("No se pudo leer la cola local de órdenes.");
    }
}

export async function deleteDraft(draftId) {
    if (!currentScope || !draftId) return;
    await remove("draftItems", `${currentScope}:${draftId}`);
    const legacy = await decrypt(await read("drafts", currentScope));
    if (legacy) {
        const drafts = (Array.isArray(legacy) ? legacy : [legacy]).filter(draft => draft?.draftId !== draftId);
        if (drafts.length) await write("drafts", currentScope, await encrypt(drafts));
        else await remove("drafts", currentScope);
    }
}

export async function clearDraft() {
    if (!currentScope) return;
    const db = await openDatabase();
    const store = db.transaction("draftItems", "readwrite").objectStore("draftItems");
    const keys = await requestResult(store.getAllKeys());
    const prefix = `${currentScope}:`;
    const transaction = db.transaction("draftItems", "readwrite");
    for (const key of keys.filter(value => typeof value === "string" && value.startsWith(prefix)))
        transaction.objectStore("draftItems").delete(key);
    await new Promise((resolve, reject) => {
        transaction.oncomplete = resolve;
        transaction.onerror = () => reject(transaction.error || new Error("No se pudieron borrar los borradores locales."));
        transaction.onabort = () => reject(transaction.error || new Error("Se canceló la limpieza de borradores."));
    });
    await remove("drafts", currentScope);
}

export async function saveCatalog(catalog) {
    await write("catalogs", currentScope, await encrypt(catalog));
}

export async function loadCatalog() {
    try { return await decrypt(await read("catalogs", currentScope)); }
    catch { await remove("catalogs", currentScope); return null; }
}
