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
            const resizeHandle = event.target.closest("[data-designer-resize-handle]");
            const handle = resizeHandle || event.target.closest("[data-designer-drag-handle]");
            const element = handle?.closest("[data-designer-id]");
            if (!handle || !element || !document.getElementById(containerId)?.contains(handle)) return;
            event.preventDefault();
            event.stopPropagation();
            state.active = {
                id: Number(element.dataset.designerId),
                mode: resizeHandle ? "resize" : "move",
                pointerId: event.pointerId,
                handle,
                element,
                startX: event.clientX,
                startY: event.clientY,
                columnStart: Number.parseInt(getComputedStyle(element).gridColumnStart, 10) || 1,
                columnSpan: Math.max(1, Number.parseInt(getComputedStyle(element).gridColumnEnd, 10) - (Number.parseInt(getComputedStyle(element).gridColumnStart, 10) || 1) || 1)
            };
            const spanMatch = getComputedStyle(element).gridColumnEnd.match(/span\s+(\d+)/);
            state.active.columnSpan = spanMatch ? Number.parseInt(spanMatch[1], 10) : state.active.columnSpan;
            state.active.columnSpan = Math.min(12 - state.active.columnStart + 1, state.active.columnSpan);
            element.classList.add(state.active.mode === "resize" ? "resizing" : "dragging");
        };
        state.pointerMove = event => {
            const drag = state.active;
            if (!drag || drag.pointerId !== event.pointerId) return;
            event.preventDefault();
            if (drag.mode === "resize") {
                const rect = state.canvas.getBoundingClientRect();
                const scale = rect.width / Math.max(1, state.canvas.offsetWidth);
                const localX = (event.clientX - rect.left) / Math.max(scale, 0.01);
                const column = Math.min(12, Math.max(1, Math.floor(localX / Math.max(1, state.canvas.clientWidth / 12)) + 1));
                drag.columnSpan = Math.min(12 - drag.columnStart + 1, Math.max(1, column - drag.columnStart + 1));
                drag.element.style.gridColumn = `${drag.columnStart} / span ${drag.columnSpan}`;
            } else {
                drag.element.style.translate = `${event.clientX - drag.startX}px ${event.clientY - drag.startY}px`;
            }
        };
        state.pointerUp = async event => {
            const drag = state.active;
            if (!drag || drag.pointerId !== event.pointerId) return;
            state.active = null;
            const destination = drag.mode === "move"
                ? this.getGridCell(containerId, event.clientX, event.clientY, drag.id, drag.element)
                : null;
            drag.element.style.removeProperty("translate");
            drag.element.style.removeProperty("grid-column");
            drag.element.classList.remove("dragging", "resizing");
            try {
                if (drag.mode === "resize") {
                    await state.dotnetReference.invokeMethodAsync("CompletePointerResize", drag.id, drag.columnSpan);
                } else {
                    await state.dotnetReference.invokeMethodAsync("CompletePointerMove", drag.id, destination.column, destination.row);
                }
            } catch (error) {
                console.error("No se pudo guardar la posición del control del reporte.", error);
            }
        };
        state.pointerCancel = event => {
            if (!state.active || state.active.pointerId !== event.pointerId) return;
            state.active.element.style.removeProperty("translate");
            state.active.element.style.removeProperty("grid-column");
            state.active.element.classList.remove("dragging", "resizing");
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
    getGridCell(containerId, clientX, clientY, excludedElementId, movingElement = null) {
        const canvas = document.getElementById(containerId);
        if (!canvas) return { column: 1, row: 1 };
        const originalPointerEvents = movingElement?.style.pointerEvents;
        if (movingElement) movingElement.style.pointerEvents = "none";
        const target = document.elementFromPoint(clientX, clientY)?.closest("[data-designer-id]");
        if (movingElement) movingElement.style.pointerEvents = originalPointerEvents;
        if (target && Number(target.dataset.designerId) !== excludedElementId && canvas.contains(target)) {
            const targetStyle = getComputedStyle(target);
            const column = Number.parseInt(targetStyle.gridColumnStart, 10);
            const row = Number.parseInt(targetStyle.gridRowStart, 10);
            if (Number.isFinite(column) && Number.isFinite(row)) return { column, row };
        }
        const rect = canvas.getBoundingClientRect();
        const scale = rect.width / Math.max(1, canvas.offsetWidth);
        const styles = getComputedStyle(canvas);
        const localX = (clientX - rect.left) / Math.max(scale, 0.01) - (Number.parseFloat(styles.paddingLeft) || 0);
        const localY = (clientY - rect.top) / Math.max(scale, 0.01) - (Number.parseFloat(styles.paddingTop) || 0);
        const contentWidth = canvas.clientWidth - (Number.parseFloat(styles.paddingLeft) || 0) - (Number.parseFloat(styles.paddingRight) || 0);
        const column = Math.min(12, Math.max(1, Math.floor(localX / Math.max(1, contentWidth / 12)) + 1));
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
