const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');
const { newReceipt } = require('./local-receipt');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
test.describe.configure({ timeout: 140_000 });
const key = () => randomUUID().slice(0, 8).toUpperCase();
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const open = (page, path) => Promise.all([waitForInteractiveRender(page), page.goto(path)]);

test.beforeEach(async ({ page, baseURL }) => {
  const target = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(target.hostname);
  await page.context().route(/^https?:/, route => new URL(route.request().url()).origin === target.origin
    ? route.continue() : route.abort());
});

async function seedProduct(page, sku) {
  async function create(path, data) {
    const reply = await page.request.post('/api/v1/' + path, { data, maxRedirects: 0 });
    expect(reply.status()).toBe(201);
    return reply.json();
  }
  const warehouse = await create('inventory/warehouses', { code: 'D' + key(), name: 'Depósito ' + sku });
  const product = await create('products', { sku, name: 'Repuesto ' + sku, category: 'Ensayo', unitPrice: 48,
    initialUnitCost: 10, initialWarehouseId: warehouse.id, stockOnHand: 3, taxRateOverride: 0 });
  return { product, warehouse };
}

async function get(page, path) {
  const reply = await page.request.get('/api/v1/' + path, { maxRedirects: 0 });
  expect(reply.status()).toBe(200);
  return reply.json();
}

async function fits(page, region) {
  for (const width of [320, 390, 768, 1366]) {
    await page.setViewportSize({ width, height: 850 });
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(1);
    await expect.poll(() => region.evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
  }
}

test('ajustes conserva el borrador al consultar cuentas y concilia tres movimientos', async ({ page, baseURL }) => {
  const path = '/app/inventory/adjustments';
  await openLocalWorkspace(page, baseURL, path);
  const suffix = key(), sku = 'AJ-' + suffix;
  const { warehouse, product } = await seedProduct(page, sku);
  const form = page.locator('form').filter({ has: page.getByLabel('Buscar por SKU o nombre') });
  const reason = form.getByLabel('Motivo');
  await reason.fill('Borrador ' + suffix);
  await reason.blur();
  const [accounting] = await Promise.all([
    page.context().waitForEvent('page'),
    page.getByRole('link', { name: 'Revisar contabilidad', exact: true }).click(),
  ]);
  await expect(accounting).toHaveURL('/app/accounting#catalogo');
  const catalog = accounting.locator('#catalogo');
  await expect(button(catalog, 'Agregar cuenta')).toBeVisible();
  await Promise.all([waitForInteractiveRender(accounting), accounting.reload()]);
  const revenue = '4I-' + suffix, expense = '5G-' + suffix;
  for (const [code, type] of [[revenue, 'Revenue'], [expense, 'Expense']]) {
    const title = 'Cuenta ' + code;
    await catalog.getByLabel('Código').fill(code);
    await catalog.getByLabel('Nombre').fill(title);
    await catalog.getByLabel('Tipo').selectOption(type);
    await button(catalog, 'Agregar cuenta').click();
    await expect(catalog.locator('tbody tr').filter({ hasText: code })).toContainText(title);
  }
  await accounting.close();
  await expect(reason).toHaveValue('Borrador ' + suffix);
  // Una nueva consulta incorpora las dos cuentas, el almacén y el producto propios.
  await open(page, path);
  await form.getByLabel(/^Almacén/).selectOption(warehouse.id);
  await form.getByLabel('Buscar por SKU o nombre').fill(sku);
  const history = page.getByRole('region', { name: 'Ajustes recientes' });
  for (const [direction, label, qty, action, account, before, after] of [
    ['1', 'Cantidad a agregar', '2', 'Registrar sobrante', revenue, 3, 5],
    ['-1', 'Cantidad a retirar', '1', 'Registrar pérdida', expense, 5, 4],
    ['0', 'Cantidad contada físicamente', '4', 'Conciliar conteo', expense, 4, 4],
  ]) {
    const memo = action + ' ' + suffix;
    await form.getByLabel(/^Movimiento/).selectOption(direction);
    await form.getByRole('combobox', { name: /^Producto/ }).selectOption(product.id);
    await form.getByLabel(label).fill(qty);
    if (direction === '1') await form.getByLabel('Costo unitario de entrada').fill('10');
    await form.getByLabel('Cuenta de contrapartida').selectOption({ label: account + ' · Cuenta ' + account });
    await reason.fill(memo);
    await reason.blur();
    await expect(form).toContainText('Saldo previsto');
    await button(form, action).click();
    const row = history.locator('tbody tr').filter({ hasText: memo });
    await expect(row).toContainText(sku);
    const items = (await get(page, 'inventory/adjustments?count=150')).filter(x => x.productId === product.id && x.reason === memo);
    expect(items).toHaveLength(1);
    expect(items[0]).toMatchObject({ warehouseId: warehouse.id, balanceBefore: before, balanceAfter: after,
      quantityDelta: after - before, valuationAmount: Math.abs(after - before) * 10, counterAccountCode: account });
    if (direction === '0') {
      // El DTO de alta sí incluye la lectura física. La consulta de historial solo proyecta saldos y variación.
      const notice = page.getByRole('status').filter({ hasText: 'Conteo ' + items[0].number });
      await expect(notice).toContainText(/Físico: 4(?:[,.]0+)? · Diferencia: 0/);
      expect(items[0].journalEntryNumber ?? null).toBeNull();
      await expect(row).toContainText('Sin asiento');
    } else {
      expect(items[0].journalEntryNumber).toBeTruthy();
      await expect(row).toContainText(items[0].journalEntryNumber);
    }
  }
  const filter = page.getByLabel('Filtrar ajustes recientes');
  await filter.fill(sku);
  await expect(history.locator('tbody tr')).toHaveCount(3);
  await fits(page, history);
  await filter.fill('Conciliar conteo ' + suffix);
  await expect(history.locator('tbody tr')).toHaveCount(1);
});

test('importación usa la plantilla descargada para actualizar y crear variantes sin cambiar el saldo', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/products/import');
  const suffix = key(), first = 'IM-' + suffix, second = 'IN-' + suffix;
  const { product } = await seedProduct(page, first);
  const [download] = await Promise.all([page.waitForEvent('download'),
    page.getByRole('link', { name: 'Descargar plantilla CSV' }).click()]);
  expect(download.suggestedFilename()).toBe('ojunnysys-productos.csv');
  const chunks = [];
  for await (const chunk of await download.createReadStream()) chunks.push(chunk);
  const header = Buffer.concat(chunks).toString('utf8').replace(/^\uFEFF/, '').trim();
  expect(header).toBe('SKU,Nombre,Grupo,Subgrupo,Familia de variantes,Variante,Precio,Código de barras,Impuesto %');
  const family = 'Filtro ' + suffix;
  const row = (sku, variant, price) => [sku, family, 'Grupo ' + suffix, 'Filtros', family, variant, price, '', '0'].join(',');
  const upload = price => page.getByLabel('Archivo CSV de productos').setInputFiles({
    name: 'catalogo-' + suffix + '.csv', mimeType: 'text/csv',
    buffer: Buffer.from([header, row(first, 'Azul', '29.50'), row(second, 'Gris', price)].join('\n')),
  });
  const find = async sku => (await get(page, 'products?search=' + sku)).filter(x => x.sku === sku);
  const preview = page.getByRole('region', { name: 'Vista previa del CSV' });
  const submit = button(page, 'Importar 2 productos');
  await upload('invalido');
  await expect(submit).toBeDisabled();
  await page.getByLabel('Solo filas con errores').check();
  await expect(preview.locator('tbody tr')).toHaveCount(1);
  await expect(preview).toContainText(second);
  await button(page, 'Quitar archivo').click();
  await expect(preview).toHaveCount(0);
  await upload('36.25');
  await expect(preview.locator('tbody tr').filter({ hasText: first })).toContainText('Actualizar');
  await expect(preview.locator('tbody tr').filter({ hasText: second })).toContainText('Crear');
  await fits(page, preview);
  expect(await find(second)).toHaveLength(0);
  expect((await find(first))[0].unitPrice).toBe(48);
  await submit.click();
  await expect(page.getByRole('status').filter({ hasText: 'Importación completada' })).toContainText('Altas 1 · Actualizaciones 1');
  await expect(preview).toHaveCount(0);
  await expect(page.getByLabel('Archivo CSV de productos')).toHaveValue('');
  const changed = await find(first), added = await find(second);
  expect(changed).toHaveLength(1);
  expect(added).toHaveLength(1);
  expect(changed[0]).toMatchObject({ id: product.id, unitPrice: 29.5, stockOnHand: 3, variantFamily: family, variantLabel: 'Azul' });
  expect(added[0]).toMatchObject({ unitPrice: 36.25, stockOnHand: 0, variantFamily: family, variantLabel: 'Gris' });
});

test('conduce emite e imprime el documento de la venta y confirma una sola recepción', async ({ page, baseURL, browserName }) => {
  test.skip(browserName !== 'chromium', 'La salida PDF requiere Chromium.');
  const sale = await newReceipt(page, baseURL, 2, true);
  const path = '/app/sales/' + sale.id + '/delivery';
  const destination = 'Muelle ' + key(), recipient = 'Recepción ' + key();
  await open(page, path);
  const paper = page.locator('article.delivery-paper');
  const emit = button(page, 'Emitir conduce'), confirm = button(page, 'Confirmar recepción');
  const print = button(page, 'Imprimir conduce');
  await expect(paper).toContainText('Vista previa · sin emitir');
  await expect(print).toHaveCount(0);
  await expect(emit).toBeDisabled();
  await page.getByLabel('Destino de entrega').fill(destination);
  await emit.click();
  await expect(paper).toContainText('Pendiente de recepción');
  await expect(paper).toContainText('CD-' + sale.number);
  await expect(paper).toContainText(destination);
  await expect(paper.locator('tbody tr')).toHaveCount(2);
  await expect(emit).toHaveCount(0);
  await expect(confirm).toBeDisabled();
  await fits(page, paper);
  // Observa el ciclo nativo antes de generar en memoria el PDF con los estilos reales de impresión.
  await page.evaluate(() => window.addEventListener('beforeprint', () => {
    document.documentElement.dataset.printObserved = 'yes';
  }, { once: true }));
  await print.focus();
  await print.press('Enter');
  await expect(page.locator('html')).toHaveAttribute('data-print-observed', 'yes');
  await page.emulateMedia({ media: 'print' });
  await expect(print).toBeHidden();
  await expect(confirm).toBeHidden();
  await expect(paper.getByText('Firma de entrega')).toBeVisible();
  await expect(paper.getByText('Firma de recepción')).toBeVisible();
  await expect(paper).toHaveCSS('display', 'block');
  const pdf = await page.pdf({ format: 'A4', preferCSSPageSize: true });
  expect(pdf.subarray(0, 5).toString()).toBe('%PDF-');
  await page.emulateMedia({ media: 'screen' });
  await page.getByLabel('Nombre de quien recibe').fill(recipient);
  await confirm.click();
  await expect(paper).toContainText('Recibido por ' + recipient);
  await open(page, path);
  await expect(paper).toContainText('CD-' + sale.number);
  await expect(paper).toContainText(destination);
  await expect(paper).toContainText('Recibido por ' + recipient);
  await expect(confirm).toHaveCount(0);
  await expect(emit).toHaveCount(0);
  await expect(print).toBeEnabled();
});
