let registrations = 0;
let observer;
let activeLayer;
let returnId;
let pendingFocus;
let pendingChange;
let focusedOrderControl;

function rememberFocus(event) {
    focusedOrderControl = event.target.closest?.("#pos-order-panel") ? event.target : undefined;
}

// On touch devices the keyboard can resize the visual viewport only. Leave
// pinch zoom and the desktop dock alone, and revert to CSS once it closes.
function fitOrderToViewport() {
    const order = document.getElementById("pos-order-panel");
    if (!order) return;
    const view = window.visualViewport;
    const keyboard = view?.scale === 1 && activeLayer === order && view.height < window.innerHeight - 1;
    order.style.bottom = keyboard ? Math.max(0, window.innerHeight - view.height - view.offsetTop) + "px" : "";
    order.style.maxHeight = keyboard ? view.height + "px" : "";
}

function repairOrderFocus() {
    if (!focusedOrderControl || (focusedOrderControl.isConnected && visible(focusedOrderControl))) return;
    const replacement = focusedOrderControl.id && document.getElementById(focusedOrderControl.id);
    if (available(replacement)) {
        if (!focusedOrderControl.isConnected) replacement.focus();
        return;
    }
    const toggle = document.getElementById("pos-order-open");
    const fallback = activeLayer?.querySelector("[data-pos-close]") ?? (available(toggle) ? toggle : document.getElementById("pos-search"));
    if (available(fallback)) fallback.focus();
}

function visible(element) {
    if (!(element instanceof HTMLElement) || element.closest("[hidden], [inert], [aria-hidden=true]")) return false;
    return element.checkVisibility
        ? element.checkVisibility({ checkVisibilityCSS: true, checkOpacity: true })
        : element.getClientRects().length > 0 && getComputedStyle(element).visibility === "visible";
}

function available(element) {
    return visible(element) && !element.matches(":disabled, [aria-disabled=true]");
}

function shortcutTarget(key) {
    // A split payment can have more than one selector, including a locked first row.
    const candidates = document.querySelectorAll(`.pos-ui-shell [aria-keyshortcuts~="${key}"]`);
    return Array.from(candidates).find(element => !element.matches(":disabled, [aria-disabled=true]"));
}

function requestClose(event) {
    event.preventDefault();
    event.currentTarget.querySelector("[data-pos-close]")?.click();
}

function syncLayers() {
    const dialog = document.querySelector("dialog[data-pos-return]");
    const menu = document.getElementById("module-switcher");
    const order = document.querySelector("#pos-order-panel[data-pos-return]");
    // The same aside is docked on desktop and only captures focus as a mobile sheet.
    const next = dialog ?? menu ?? (visible(order?.querySelector("[data-pos-close]")) ? order : null);
    if (next === activeLayer) {
        if (!dialog && !menu) repairOrderFocus();
        return;
    }

    const trigger = returnId && document.getElementById(returnId);
    activeLayer = next;
    returnId = next?.dataset.posReturn;
    fitOrderToViewport();
    if (dialog && !dialog.open) {
        dialog.addEventListener("cancel", requestClose);
        dialog.showModal();
        return;
    }

    const requested = pendingFocus && shortcutTarget(pendingFocus);
    pendingFocus = undefined;
    if (available(requested)) requested.focus();
    else if (available(trigger) && (!next || next.contains(trigger))) trigger.focus({ preventScroll: true });
    else if (next) {
        const close = next.querySelector("[data-pos-close]");
        (available(close) ? close : next.querySelector("button:not(:disabled), a[href]"))?.focus();
    } else repairOrderFocus();
}

function handleLayerKey(event) {
    if (event.key === "Escape") {
        event.preventDefault();
        if (activeLayer.id === "module-switcher") document.getElementById(returnId)?.click();
        else activeLayer.querySelector("[data-pos-close]")?.click();
    } else if (event.key === "Tab") {
        const controls = Array.from(activeLayer.querySelectorAll(
            'a[href], button, input, select, textarea, summary, [tabindex="0"]'
        )).filter(item => item.tabIndex >= 0 && available(item));
        const first = controls[0];
        const last = controls.at(-1);
        if (!activeLayer.contains(event.target) || event.target === (event.shiftKey ? first : last)) {
            event.preventDefault();
            (event.shiftKey ? last : first)?.focus();
        }
    }
}

function handleKey(event) {
    if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.repeat || event.isComposing) return;
    const layerKey = event.key === "Escape" || event.key === "Tab";
    if (!layerKey && !["F2", "F3", "F4", "F6", "F9"].includes(event.key)) return;
    if (document.querySelector('dialog[open], [aria-modal="true"]')) return;
    if (layerKey) {
        if (activeLayer) handleLayerKey(event);
        return;
    }
    if (event.shiftKey) return;
    if (document.getElementById("module-switcher") ||
        (document.getElementById("primary-navigation-toggle")?.checked &&
            visible(document.querySelector('label[for="primary-navigation-toggle"]')))) return;

    const target = shortcutTarget(event.key);
    if (!target) return;
    if (event.key === "F9") {
        // A synthetic click does not commit a pending edit or check occlusion.
        if (!available(target) || pendingChange?.isConnected ||
            target.closest("#pos-order-panel")?.querySelector('input:invalid, [aria-invalid="true"]')) return;
        const { left, top, width, height } = target.getBoundingClientRect();
        if (!target.contains(document.elementFromPoint(left + width / 2, top + height / 2))) return;
        event.preventDefault();
        target.click();
        return;
    }

    const toggle = event.key === "F2" && activeLayer?.id === "pos-order-panel"
        ? activeLayer.querySelector("[data-pos-close]")
        : !visible(target) && target.closest("#pos-order-panel") && document.getElementById("pos-order-open");
    if (available(toggle)) {
        event.preventDefault();
        pendingFocus = event.key;
        toggle.click();
    } else if (available(target)) {
        event.preventDefault();
        target.focus();
    }
}

function trackChange(event) {
    if (event.target.matches?.('[data-pos-commit="change"]'))
        pendingChange = event.type === "input" ? event.target : undefined;
}

export function register() {
    if (registrations++ > 0) return;
    document.addEventListener("keydown", handleKey);
    document.addEventListener("focusin", rememberFocus);
    window.visualViewport?.addEventListener("resize", fitOrderToViewport);
    window.visualViewport?.addEventListener("scroll", fitOrderToViewport);
    document.addEventListener("input", trackChange);
    document.addEventListener("change", trackChange);
    window.addEventListener("resize", syncLayers);
    observer = new MutationObserver(syncLayers);
    observer.observe(document.body, { childList: true, subtree: true, attributeFilter: ["data-pos-return"] });
    syncLayers();
}

export function unregister() {
    if (!registrations || --registrations > 0) return;
    observer.disconnect();
    document.removeEventListener("keydown", handleKey);
    document.removeEventListener("focusin", rememberFocus);
    window.visualViewport?.removeEventListener("resize", fitOrderToViewport);
    window.visualViewport?.removeEventListener("scroll", fitOrderToViewport);
    document.removeEventListener("input", trackChange);
    document.removeEventListener("change", trackChange);
    window.removeEventListener("resize", syncLayers);
    activeLayer?.removeEventListener("cancel", requestClose);
    activeLayer = returnId = pendingFocus = pendingChange = focusedOrderControl = undefined;
    fitOrderToViewport();
}
