const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { newReceipt, loadReceipt } = require('./local-receipt');

const action = (scope,name) => scope.getByRole('button',{name,exact:true});
const quick = s => ({
  paperWidthMm:s.receiptPaperWidthMm, design:s.receiptDesign, header:s.receiptHeader,
  footer:s.receiptFooter, marginLeftMm:s.receiptMarginLeftMm, marginRightMm:s.receiptMarginRightMm
});

async function getSettings(page) {
  const response = await page.request.get('/api/v1/pos/client/business-settings',{maxRedirects:0});
  expect(response.status()).toBe(200);
  return response.json();
}

async function show(page) {
  await action(page,'Impresión rápida').click();
  const dialog = page.getByRole('dialog',{name:'Ajustes rápidos'});
  await expect(dialog.getByLabel('Ancho del papel')).toBeVisible();
  return {
    dialog, close:action(dialog,'Cerrar'), save:action(dialog,'Guardar opciones'),
    width:dialog.getByLabel('Ancho del papel'), header:dialog.getByLabel('Texto superior del recibo'),
    footer:dialog.getByLabel('Mensaje al pie'), left:dialog.getByLabel('Margen izquierdo')
  };
}

test('Recibo · ajustes de empresa, muestra aislada y protección de cambios concurrentes', async ({page,baseURL}, testInfo) => {
  test.setTimeout(135000);
  await page.setViewportSize({width:1366,height:900});
  const sale = await newReceipt(page,baseURL);
  const initial = await getSettings(page);
  const sample = 'Prueba de impresión ' + randomUUID().slice(0,8);
  const width = initial.receiptPaperWidthMm===58 ? 80 : 58;
  const expected = {...initial,receiptHeader:sample,receiptPaperWidthMm:width,receiptMarginLeftMm:3};
  await loadReceipt(page,sale);
  const first = await show(page);
  await expect(first.save).toBeDisabled();
  await expect(first.header).toHaveValue(initial.receiptHeader);
  await expect(first.width).toHaveValue(String(initial.receiptPaperWidthMm));
  await first.left.fill('11');
  await expect(first.dialog.getByRole('alert')).toContainText('0 a 10 mm');
  await expect(first.save).toBeDisabled();
  await first.left.fill('3');
  await first.width.selectOption(String(width));
  await first.header.fill(sample);
  await expect(first.save).toBeEnabled();
  await page.mouse.click(3,3);
  await expect(first.dialog).toBeVisible();
  await expect(first.header).toHaveValue(sample);
  await first.dialog.locator('summary').filter({hasText:'Vista previa del formato'}).click();
  const preview = first.dialog.locator('article.receipt-preview-paper');
  await expect(preview).toContainText('MUESTRA-001');
  await expect(preview).toContainText(sample);
  await expect(preview).not.toContainText(sale.number);
  await expect(preview).toHaveCSS('--receipt-width',width + 'mm');
  await expect(preview).toHaveCSS('--receipt-margin-left','3mm');
  // Observar la hoja @page de receipt-print.js sin sustituir window.print.
  await page.evaluate(() => {
    window.sampleSheets = [];
    const observer = new MutationObserver(changes => {
      for (const change of changes) for (const node of change.addedNodes) {
        if (node.id === 'ojunnysy-receipt-page-size') {
          window.sampleSheets.push(node.textContent);
          observer.disconnect();
        }
      }
    });
    observer.observe(document.head,{childList:true});
  });
  await action(first.dialog,'Imprimir muestra').click();
  await expect.poll(()=>page.evaluate(()=>window.sampleSheets.join(''))).toContain('size: ' + width + 'mm');
  await page.emulateMedia({media:'print'});
  await expect(page.locator('article.receipt-paper:not(.receipt-preview-paper)')).toBeHidden();
  await expect(preview.locator('.receipt-content')).toBeVisible();
  await page.emulateMedia({media:'screen'});
  expect(await getSettings(page)).toEqual(initial);
  await first.close.click();
  await action(first.dialog,'Seguir editando').click();
  await expect(first.header).toHaveValue(sample);
  await first.header.press('Escape');
  await action(first.dialog,'Descartar cambios').click();
  await expect(first.dialog).toHaveCount(0);
  expect(await getSettings(page)).toEqual(initial);

  const second = await page.context().newPage();
  try {
    await second.setViewportSize({width:1366,height:900});
    await loadReceipt(second,sale);
    const stale = await show(second);
    const note = 'Texto de otra pestaña ' + sample;
    await stale.footer.fill(note);
    await expect(stale.save).toBeEnabled();
    await page.bringToFront();
    const active = await show(page);
    await expect(active.header).toHaveValue(initial.receiptHeader);
    await active.header.fill(sample);
    await active.width.selectOption(String(width));
    await active.left.fill('3');
    await active.save.click();
    await expect(active.dialog.getByRole('status')).toContainText('Opciones guardadas');
    await expect(active.save).toBeDisabled();
    expect(await getSettings(page)).toEqual(expected);
    await active.close.click();
    await expect(active.dialog).toHaveCount(0);

    await second.bringToFront();
    await stale.save.click();
    await expect(stale.dialog.getByRole('alert')).toContainText('La configuración de la empresa cambió');
    await expect(stale.footer).toHaveValue(note);
    await expect(stale.save).toBeDisabled();
    expect(await getSettings(page)).toEqual(expected);
    await second.screenshot({path:testInfo.outputPath('ajustes-conflicto-1366.png'),animations:'disabled'});
    await action(stale.dialog,'Descartar y recargar').click();
    await expect(stale.footer).toHaveValue(initial.receiptFooter);
    await expect(stale.header).toHaveValue(sample);
    await expect(stale.save).toBeDisabled();
    await stale.dialog.getByRole('link',{name:'Configuración completa'}).click();
    await expect(second).toHaveURL('/app/settings');
    await expect(second.getByRole('heading',{name:'Empresa y POS',exact:true})).toBeVisible();

    await page.bringToFront();
    await page.getByRole('link',{name:'Diseñar impresión',exact:true}).click();
    await expect(page).toHaveURL('/app/reports/designer');
    await expect(page.getByRole('heading',{name:'Diseñador de documentos',exact:true})).toBeVisible();
  } finally {
    await second.close();
    // No reemplazar otra edición de estos campos en la limpieza.
    const current = await getSettings(page);
    if (current.receiptHeader===sample) {
      expect(quick(current)).toEqual(quick(expected));
      const restored = await page.request.post('/api/v1/pos/client/receipt-settings',{data:quick(initial),maxRedirects:0});
      expect(restored.status()).toBe(200);
      expect(await getSettings(page)).toEqual(initial);
    }
  }
});
