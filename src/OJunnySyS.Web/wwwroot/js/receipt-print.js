(() => {
    const styleId = "ojunnysy-receipt-page-size";
    let cleanupTimer;

    const cleanup = () => {
        window.clearTimeout(cleanupTimer);
        document.getElementById(styleId)?.remove();
    };

    window.printReceipt = (selector = ".receipt-paper") => {
        const receipt = document.querySelector(selector);
        if (!(receipt instanceof HTMLElement)) {
            throw new Error("No se encontró el recibo que se va a imprimir.");
        }

        const width = Number.parseFloat(getComputedStyle(receipt).getPropertyValue("--receipt-width"));
        const sheetHeight = Number.parseFloat(getComputedStyle(receipt).getPropertyValue("--receipt-height")) || (width === 210 ? 297 : 0);
        if (!Number.isFinite(width) || width < 58 || width > 356 || sheetHeight < 0 || sheetHeight > 356) {
            throw new Error("El ancho de papel configurado no es válido.");
        }

        cleanup();
        const style = document.createElement("style");
        style.id = styleId;

        if (sheetHeight > 0) {
            style.textContent = `@media print { @page { size: ${width}mm ${sheetHeight}mm; margin: 0; } }`;
        } else {
            const heightMm = Math.ceil(receipt.getBoundingClientRect().height * 25.4 / 96) + 3;
            style.textContent = `@media print { @page { size: ${width}mm ${heightMm}mm; margin: 0; } }`;
        }

        document.head.append(style);
        window.addEventListener("afterprint", cleanup, { once: true });
        cleanupTimer = window.setTimeout(cleanup, 5 * 60 * 1000);
        window.print();
    };

    window.printReportDocument = (selector, widthMm, heightMm, marginMm, continuous) => {
        const documentElement = document.querySelector(selector);
        if (!(documentElement instanceof HTMLElement)) throw new Error("No se encontró el documento imprimible.");
        if (![widthMm, heightMm, marginMm].every(Number.isFinite) || widthMm < 58 || widthMm > 356 ||
            heightMm < 0 || heightMm > 356 || marginMm < 0 || marginMm > 20)
            throw new Error("La configuración de papel no es válida.");
        const pageHeight = continuous
            ? Math.max(40, Math.ceil(documentElement.offsetHeight * 25.4 / 96) + 2 * marginMm + 4)
            : heightMm;
        if (pageHeight <= 2 * marginMm) throw new Error("Los márgenes superan la altura del papel.");
        cleanup();
        const style = document.createElement("style");
        style.id = styleId;
        style.textContent = `@media print { @page { size: ${widthMm}mm ${pageHeight}mm; margin: ${marginMm}mm; } }`;
        document.head.append(style);
        window.addEventListener("afterprint", cleanup, { once: true });
        cleanupTimer = window.setTimeout(cleanup, 5 * 60 * 1000);
        window.print();
    };
})();
