window.printElectronicFiscalRepresentation = (elementId) => {
    const target = document.getElementById(elementId);
    if (!target?.classList.contains('electronic-fiscal-sheet')) return;

    const reset = () => {
        target.classList.remove('fiscal-print-target');
        document.body.classList.remove('print-fiscal-ri');
    };

    target.classList.add('fiscal-print-target');
    document.body.classList.add('print-fiscal-ri');
    window.addEventListener('afterprint', reset, { once: true });
    window.print();
    window.setTimeout(reset, 3000);
};
