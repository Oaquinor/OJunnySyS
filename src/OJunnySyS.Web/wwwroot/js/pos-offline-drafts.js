let databasePromise;
let currentScope;

function openDatabase() {
    if (databasePromise) return databasePromise;
    databasePromise = new Promise((resolve, reject) => {
        const request = indexedDB.open("ojunnysy-pos-private-v1", 1);
        request.onupgradeneeded = () => {
            const db = request.result;
            db.createObjectStore("keys");
            db.createObjectStore("drafts");
            db.createObjectStore("catalogs");
        };
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error || new Error("No se pudo abrir el almacenamiento local."));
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
        key = await crypto.subtle.generateKey({ name: "AES-GCM", length: 256 }, false, ["encrypt", "decrypt"]);
        await write("keys", currentScope, key);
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
    const drafts = await loadDrafts();
    const draftId = draft.draftId || crypto.randomUUID();
    const nextDraft = { ...draft, draftId };
    await write("drafts", currentScope, await encrypt([...drafts.filter(item => item.draftId !== draftId), nextDraft]));
    return draftId;
}

export async function loadDraft() {
    const drafts = await loadDrafts();
    return drafts.sort((left, right) => Date.parse(right.savedAtUtc) - Date.parse(left.savedAtUtc))[0] ?? null;
}

export async function loadDrafts() {
    try {
        const stored = await decrypt(await read("drafts", currentScope));
        if (!stored) return [];
        const drafts = (Array.isArray(stored) ? stored : [stored])
            .filter(draft => draft?.lines?.length)
            .map(draft => ({ ...draft, draftId: draft.draftId || crypto.randomUUID() }));
        if (!Array.isArray(stored) || drafts.some((draft, index) => draft.draftId !== stored[index]?.draftId))
            await write("drafts", currentScope, await encrypt(drafts));
        return drafts;
    }
    catch { await remove("drafts", currentScope); return []; }
}

export async function deleteDraft(draftId) {
    if (!currentScope || !draftId) return;
    const drafts = (await loadDrafts()).filter(draft => draft.draftId !== draftId);
    if (drafts.length) await write("drafts", currentScope, await encrypt(drafts));
    else await clearDraft();
}

export async function clearDraft() {
    if (currentScope) await remove("drafts", currentScope);
}

export async function saveCatalog(catalog) {
    await write("catalogs", currentScope, await encrypt(catalog));
}

export async function loadCatalog() {
    try { return await decrypt(await read("catalogs", currentScope)); }
    catch { await remove("catalogs", currentScope); return null; }
}
