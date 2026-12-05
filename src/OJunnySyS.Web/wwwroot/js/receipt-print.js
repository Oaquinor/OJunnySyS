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
        if (![58, 80, 210].includes(width)) {
            throw new Error("El ancho de papel configurado no es válido.");
        }

        cleanup();
        const style = document.createElement("style");
        style.id = styleId;

        if (width === 210) {
            style.textContent = "@media print { @page { size: A4 portrait; margin: 5mm; } }";
        } else {
            const heightMm = Math.ceil(receipt.getBoundingClientRect().height * 25.4 / 96) + 3;
            style.textContent = `@media print { @page { size: ${width}mm ${heightMm}mm; margin: 0; } }`;
        }

        document.head.append(style);
        window.addEventListener("afterprint", cleanup, { once: true });
        cleanupTimer = window.setTimeout(cleanup, 5 * 60 * 1000);
        window.print();
    };
})();
