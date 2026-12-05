let fiscalPageStyle;

window.printElectronicFiscalRepresentation = (elementId) => {
    const target = document.getElementById(elementId);
    if (!target?.classList.contains('electronic-fiscal-sheet')) return;

    const reset = () => {
        target.classList.remove('fiscal-print-target');
        document.body.classList.remove('print-fiscal-ri');
        fiscalPageStyle?.remove();
        fiscalPageStyle = undefined;
    };

    fiscalPageStyle = document.createElement('style');
    fiscalPageStyle.textContent = '@media print { @page { size: A4 portrait; margin: 5mm; } }';
    document.head.append(fiscalPageStyle);
    target.classList.add('fiscal-print-target');
    document.body.classList.add('print-fiscal-ri');
    window.addEventListener('afterprint', reset, { once: true });
    window.print();
    window.setTimeout(reset, 3000);
};
