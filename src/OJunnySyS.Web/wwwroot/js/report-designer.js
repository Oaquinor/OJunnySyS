window.ojunny = window.ojunny || {};
window.ojunny.downloadText = (fileName, content, contentType) => {
    const blob = new Blob([content], { type: contentType });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(url);
};

window.ojunnyReportDesigner = {
    pointerDragStates: new Map(),
    enablePointerDragging(containerId, dotnetReference) {
        const canvas = document.getElementById(containerId);
        if (!canvas) return false;
        const existing = this.pointerDragStates.get(containerId);
        if (existing) return true;

        const state = { canvas, dotnetReference, active: null };
        state.pointerDown = event => {
            const handle = event.target.closest("[data-designer-drag-handle]");
            const element = handle?.closest("[data-designer-id]");
            if (!handle || !element || !document.getElementById(containerId)?.contains(handle)) return;
            event.preventDefault();
            event.stopPropagation();
            state.active = {
                id: Number(element.dataset.designerId),
                pointerId: event.pointerId,
                handle,
                element,
                startX: event.clientX,
                startY: event.clientY
            };
            element.classList.add("dragging");
        };
        state.pointerMove = event => {
            const drag = state.active;
            if (!drag || drag.pointerId !== event.pointerId) return;
            event.preventDefault();
            drag.element.style.translate = `${event.clientX - drag.startX}px ${event.clientY - drag.startY}px`;
        };
        state.pointerUp = async event => {
            const drag = state.active;
            if (!drag || drag.pointerId !== event.pointerId) return;
            state.active = null;
            drag.element.style.removeProperty("translate");
            drag.element.classList.remove("dragging");
            try {
                await state.dotnetReference.invokeMethodAsync("CompletePointerMove", drag.id, event.clientX, event.clientY);
            } catch (error) {
                console.error("No se pudo guardar la posición del control del reporte.", error);
            }
        };
        state.pointerCancel = event => {
            if (!state.active || state.active.pointerId !== event.pointerId) return;
            state.active.element.style.removeProperty("translate");
            state.active.element.classList.remove("dragging");
            state.active = null;
        };

        document.addEventListener("pointerdown", state.pointerDown);
        document.addEventListener("pointermove", state.pointerMove);
        document.addEventListener("pointerup", state.pointerUp);
        document.addEventListener("pointercancel", state.pointerCancel);
        this.pointerDragStates.set(containerId, state);
        return true;
    },
    disablePointerDragging(containerId) {
        const state = this.pointerDragStates.get(containerId);
        if (!state) return;
        document.removeEventListener("pointerdown", state.pointerDown);
        document.removeEventListener("pointermove", state.pointerMove);
        document.removeEventListener("pointerup", state.pointerUp);
        document.removeEventListener("pointercancel", state.pointerCancel);
        if (state.active) state.pointerCancel({ pointerId: state.active.pointerId });
        this.pointerDragStates.delete(containerId);
    },
    getGridCell(containerId, clientX, clientY) {
        const canvas = document.getElementById(containerId);
        if (!canvas) return { column: 1, row: 1 };
        const rect = canvas.getBoundingClientRect();
        const scale = rect.width / Math.max(1, canvas.offsetWidth);
        const localX = (clientX - rect.left) / Math.max(scale, 0.01);
        const localY = (clientY - rect.top) / Math.max(scale, 0.01);
        const column = Math.min(12, Math.max(1, Math.floor(localX / Math.max(1, canvas.clientWidth / 12)) + 1));
        const styles = getComputedStyle(canvas);
        const gap = Number.parseFloat(styles.rowGap) || 0;
        const rows = styles.gridTemplateRows.split(" ").map(value => Number.parseFloat(value)).filter(Number.isFinite);
        let row = 1;
        let cursor = 0;
        for (const height of rows) {
            if (localY < cursor + height) break;
            cursor += height + gap;
            row++;
        }
        return { column, row: Math.max(1, row) };
    },
    printDocument(paper, orientation, margin) {
        const thermalWidth = paper === "Térmico 58 mm" ? "58mm" : paper === "Térmico 80 mm" ? "80mm" : null;
        const dimensions = paper === "Legal" ? ["216mm", "356mm"] : paper === "Carta" ? ["216mm", "279mm"] : ["210mm", "297mm"];
        if (orientation === "Horizontal" && !thermalWidth) dimensions.reverse();
        const size = thermalWidth ? `${thermalWidth} auto` : dimensions.join(" ");
        const pageMargin = margin === "Compacto" ? "3mm" : margin === "Amplio" ? "18mm" : "12mm";
        const style = document.createElement("style");
        style.dataset.reportDesignerPage = "true";
        style.textContent = `@page { size: ${size} !important; margin: ${thermalWidth ? "0" : pageMargin} !important; }`;
        document.head.append(style);
        window.addEventListener("afterprint", () => style.remove(), { once: true });
        window.print();
    }
};
