const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const path = require('node:path');
const { chromium } = require('@playwright/test');

async function main() {
  const markupPath = process.argv[2];
  const pdfPath = process.argv[3];
  if (!markupPath || !pdfPath) throw new Error('Uso: node print-fiscal-ri.js <marcado-renderizado.html> <salida.pdf>');

  const root = path.resolve(__dirname, '../..');
  const [markup, tailwind, appStyles] = await Promise.all([
    fs.readFile(markupPath, 'utf8'),
    fs.readFile(path.join(root, 'src/OJunnySyS.Web/wwwroot/tailwind.css'), 'utf8'),
    fs.readFile(path.join(root, 'src/OJunnySyS.Web/wwwroot/app.css'), 'utf8'),
  ]);
  const expectedPages = (markup.match(/class="fiscal-ri-page\b/g) || []).length;
  const browser = await chromium.launch({ headless: true });
  try {
    const page = await browser.newPage();
    await page.setContent(`<!doctype html><html lang="es"><head><meta charset="utf-8"></head><body class="print-fiscal-ri">${markup}</body></html>`);
    await page.addStyleTag({ content: tailwind });
    await page.addStyleTag({ content: appStyles.replace(/^@import\s+url\([^;]+;\s*/, '') });
    await page.locator('#fiscal-ri-preview').evaluate(element => element.classList.add('fiscal-print-target'));
    const renderedPages = await page.locator('.fiscal-ri-page').count();
    assert.equal(renderedPages, expectedPages, 'El marcado debe contener las páginas que planificó el paginador.');

    await page.emulateMedia({ media: 'print' });
    const layout = await page.locator('.electronic-fiscal-sheet table').first().evaluate(table => {
      const bounds = table.getBoundingClientRect();
      return {
        tableLayout: getComputedStyle(table).tableLayout,
        bodyBackground: getComputedStyle(document.body).backgroundColor,
        htmlBackground: getComputedStyle(document.documentElement).backgroundColor,
        cells: [...table.querySelectorAll('tbody tr:first-child td')].map(cell => {
          const cellBounds = cell.getBoundingClientRect();
          return { right: cellBounds.right, overflowWrap: getComputedStyle(cell).overflowWrap, whiteSpace: getComputedStyle(cell).whiteSpace };
        }),
        right: bounds.right,
      };
    });
    assert.equal(layout.tableLayout, 'fixed', 'La tabla fiscal debe respetar el ancho de impresión.');
    assert.equal(layout.bodyBackground, 'rgb(255, 255, 255)', 'El fondo de la hoja fiscal debe ser blanco.');
    assert.equal(layout.htmlBackground, 'rgb(255, 255, 255)', 'La página impresa debe tener el lienzo blanco.');
    assert.ok(layout.cells.every(cell => cell.right <= layout.right + 1 && cell.whiteSpace === 'normal'), 'Todas las columnas deben quedar dentro de A4 y permitir ajuste de texto.');

    const pdf = await page.pdf({ format: 'A4', printBackground: true, preferCSSPageSize: true });
    await fs.mkdir(path.dirname(path.resolve(pdfPath)), { recursive: true });
    await fs.writeFile(pdfPath, pdf);
    const actualPages = (pdf.toString('latin1').match(/\/Type\s*\/Page\b/g) || []).length;
    assert.equal(actualPages, expectedPages, `La impresión A4 produjo ${actualPages} páginas, el paginador calculó ${expectedPages}.`);
    process.stdout.write(`RI A4 verificada: ${actualPages} páginas físicas para ${renderedPages} páginas lógicas.\n`);
  } finally {
    await browser.close();
  }
}

main().catch(error => {
  process.stderr.write(`${error.stack || error}\n`);
  process.exitCode = 1;
});



