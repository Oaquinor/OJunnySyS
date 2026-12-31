const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');
const { newReceipt } = require('./local-receipt');

test.use({ viewport: { width: 1366, height: 880 } });
test.describe.configure({ timeout: 115_000 });
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const csv = page => page.getByRole('link', { name: 'Descargar CSV', exact: true });
const key = () => randomUUID().slice(0, 8).toUpperCase();
const dateLabel = day => day.split('-').reverse().join('/');
const compact = day => day.replaceAll('-', '');
const yesterday = day => new Date(Date.parse(day + 'T00:00:00Z') - 86400000).toISOString().slice(0, 10);
const cents = amount => Math.round(Number(amount) * 100);
const reports = '/app/reports';

test.beforeEach(async ({ baseURL, context }) => {
  const base = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(base.hostname);
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === base.origin
    ? route.continue() : route.abort());
});
async function visit(page, path) {
  await Promise.all([waitForInteractiveRender(page), page.goto(path)]);
  await expect(page).toHaveURL(path);
}
async function fill(input, value) {
  await input.fill(value);
  await input.blur();
}
async function api(page, path, data, status = data ? 201 : 200) {
  const result = await page.request.fetch('/api/v1/' + path, { method: data ? 'POST' : 'GET', data, maxRedirects: 0 });
  expect(result.status(), path).toBe(status);
  return result.json();
}
async function download(page, control, filename) {
  const [file] = await Promise.all([page.waitForEvent('download'), control.click()]);
  expect(file.suggestedFilename()).toBe(filename);
  expect(await file.failure()).toBeNull();
  const chunks = [];
  for await (const part of await file.createReadStream()) chunks.push(part);
  return parse(Buffer.concat(chunks).toString('utf8').replace(/^\uFEFF/, ''));
}

function parse(text) {
  const rows = [];
  let row = [], value = '', quoted = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (c === '"') {
      if (quoted && text[i + 1] === '"') { value += '"'; i++; }
      else quoted = !quoted;
    } else if (!quoted && c === ',') {
      row.push(value);
      value = '';
    } else if (!quoted && c === '\n') {
      rows.push([...row, value]);
      row = []; value = '';
    } else if (c !== '\r') value += c;
  }
  expect(quoted).toBe(false);
  if (row.length || value.length) rows.push([...row, value]);
  return rows;
}


test('Salidas vuelve de rentabilidad al reporte de ventas y concilia el CSV del documento aplicado', async ({ page, baseURL }) => {
  const sale = await newReceipt(page, baseURL, 2);
  await visit(page, reports + '/product-profitability');
  await page.locator('[aria-label="Reportes relacionados"] a[href="/app/reports"]').click();
  await expect(page).toHaveURL(reports);
  await expect(page.getByRole('heading', { name: 'Reportes', exact: true })).toBeVisible();
  const summary = page.locator('#sales-overview');
  await expect(summary).toContainText('VENTAS NETAS');
  const from = await page.getByLabel('Desde', { exact: true }).inputValue();
  const to = await page.getByLabel('Hasta', { exact: true }).inputValue();
  const doc = page.getByLabel('Número de venta o nota', { exact: true });
  await fill(doc, sale.number);
  await button(page, 'Generar reporte').click();
  const endpoint = '/api/v1/reports/sales.csv?from=' + from + '&to=' + to + '&documentNumber=' + encodeURIComponent(sale.number);
  await expect(csv(page)).toHaveAttribute('href', endpoint);
  await expect(summary).toContainText(sale.number);
  await fill(doc, 'SIN-APLICAR-' + key());
  await expect(page.getByText(/Filtros sin aplicar/)).toBeVisible();
  await expect(csv(page)).toHaveAttribute('href', endpoint);
  const rows = await download(page, csv(page), 'ojunny-ventas-' + compact(from) + '-' + compact(to) + '.csv');
  const totals = rows.find(r => r[0] === 'Resumen' && r[2] === 'Ventas');
  expect(totals.slice(1, 6)).toEqual([from + ' a ' + to, 'Ventas', '', '1', '60.00']);
  const matches = rows.filter(r => r[0] === sale.number);
  expect(matches).toHaveLength(1);
  expect(matches[0].slice(9, 12)).toEqual(['60.00', '0.00', '60.00']);
  expect(cents(sale.total)).toBe(6000);
});

test('Salidas coteja la antigüedad por pagar contra el corte y los subtotales descargados', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/payables');
  const region = page.getByRole('region', { name: 'Corte de cartera' });
  const input = region.getByLabel('Fecha de corte');
  const today = await input.getAttribute('max');
  const prior = yesterday(today);
  const link = region.locator('a[download]');
  await fill(input, prior);
  await button(region, 'Consultar corte').click();
  await expect(region.getByText('Corte histórico de solo consulta.')).toBeVisible();
  await fill(input, today);
  await expect(region.getByText(/Fecha sin aplicar/)).toContainText(dateLabel(prior));
  const source = await api(page, 'reports/payables-aging?asOf=' + prior + '&page=1&pageSize=100');
  const paged = source.openItems > 100;
  const pageSize = paged ? 25 : 100;
  const pages = Math.max(1, Math.ceil(source.openItems / pageSize));
  const endpoint = '/api/v1/reports/payables-aging.csv?asOf=' + prior + (paged ? '&page=1' : '');
  await expect(link).toHaveAttribute('href', endpoint);
  await expect(link).toContainText(dateLabel(prior));
  const rows = await download(page, link, 'cxp-' + prior + (paged ? '-pagina-1-de-' + pages : '') + '.csv');
  expect(rows[0]).toEqual(['Tipo', 'Corte', 'Página', 'Páginas', 'Documento', 'Tercero', 'Vencimiento', 'Importe',
    'Pagado', 'Créditos y anticipos', 'Devoluciones', 'Saldo', 'Cantidad', 'Saldo del resumen', 'GRNI fuera de deuda']);
  expect(rows.every(row => row.length === 15)).toBe(true);
  const items = rows.slice(1, -2);
  expect(items).toHaveLength(Math.min(source.openItems, pageSize));
  expect(items.every(row => row[0] === 'Factura' && row[1] === prior)).toBe(true);
  const [subtotal, global] = rows.slice(-2);
  expect(subtotal.slice(0, 2)).toEqual(['Resumen de página', prior]);
  expect(Number(subtotal[12])).toBe(items.length);
  expect(cents(subtotal[13])).toBe(items.reduce((n, row) => n + cents(row[11]), 0));
  expect(global.slice(0, 2)).toEqual(['Resumen global', prior]);
  expect(Number(global[12])).toBe(source.openItems);
  expect(cents(global[13])).toBe(cents(source.totalBalance));
  expect(cents(global[14])).toBe(cents(source.goodsReceivedNotInvoicedBalance));
});

test('Salidas descarga el estado del proveedor con la factura y el período confirmados', async ({ page, baseURL }, info) => {
  await openLocalWorkspace(page, baseURL, '/app/purchase-invoices');
  const today = await page.getByLabel('Fecha de emisión').inputValue();
  const id = key();
  const supplier = await api(page, 'suppliers', {
    name: 'Ensayo, proveedor ' + id, email: 'salida-' + id + '@example.test', phone: '8095550126',
  });
  const warehouseId = (await api(page, 'pos/registers?includeInactive=false'))[0].warehouseId;
  const product = await api(page, 'products', { sku: 'S62-' + id, name: 'Pieza ' + id, category: 'Ensayo',
    unitPrice: 50, initialUnitCost: 25, stockOnHand: 1, taxRateOverride: 0, initialWarehouseId: warehouseId });
  const purchase = await api(page, 'purchases', { supplierId: supplier.id, warehouseId, reference: id,
    lines: [{ productId: product.id, quantity: 3, unitCost: 25, taxRate: 0 }] });
  const lineId = purchase.lines[0].id;
  await api(page, 'purchases/' + purchase.id + '/receive', { idempotencyKey: randomUUID(), lines: [{ lineId, quantity: 3 }] }, 200);
  const invoice = await api(page, 'supplier-invoices/', { purchaseOrderId: purchase.id, invoiceNumber: 'FC-' + id,
    issuedOn: today, dueDate: today, lines: [{ purchaseOrderLineId: lineId, quantity: 3 }] });
  expect(invoice.total).toBe(75);
  await visit(page, reports + '/supplier-statement');
  const filters = page.getByRole('region', { name: 'Filtros del estado de proveedor' });
  await fill(filters.getByLabel('Buscar proveedor por nombre o RNC'), id);
  await button(filters, 'Buscar').click();
  const select = filters.getByLabel('Proveedor', { exact: true });
  await expect(select.locator('option')).toHaveCount(2);
  await select.selectOption(supplier.id);
  const from = filters.getByLabel('Desde', { exact: true });
  await fill(from, today);
  await fill(filters.getByLabel('Hasta', { exact: true }), today);
  await button(filters, 'Generar estado').click();
  await expect(page.locator('tbody tr').filter({ hasText: invoice.invoiceNumber })).toContainText(/75[.,]00/);
  const url = '/api/v1/suppliers/' + supplier.id + '/statement.csv?from=' + today + '&to=' + today;
  await fill(from, yesterday(today));
  await expect(filters.getByRole('status')).toContainText('Filtros sin aplicar');
  await expect(filters.getByRole('status')).toContainText(supplier.name);
  await expect(csv(page)).toHaveAttribute('href', url);
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await filters.screenshot({ path: info.outputPath('estado-proveedor-390.png'), animations: 'disabled' });
  const rows = await download(page, csv(page), 'ojunny-estado-proveedor-' + compact(today) + '-' + compact(today) + '.csv');
  expect(rows[0]).toEqual(['Fecha registrada', 'Referencia', 'Tipo', 'Detalle', 'Débito', 'Crédito', 'Saldo']);
  expect(rows[1]).toEqual(['Proveedor', supplier.name]);
  expect(rows[2]).toEqual(['Período', today + ' a ' + today]);
  expect(rows[3]).toEqual(['Saldo de apertura', '0.00']);
  expect(rows[4].slice(1, 3)).toEqual([invoice.invoiceNumber, 'Factura']);
  expect(rows[4].slice(4)).toEqual(['75.00', '0.00', '75.00']);
  expect(rows[5]).toEqual(['Saldo al corte', '75.00']);
});


test('Salidas vuelve a consultar el mayor antes de descargar la propuesta anual', async ({ page, baseURL }, info) => {
  await openLocalWorkspace(page, baseURL, '/app/accounting/annual-close');
  const fiscal = await page.getByRole('combobox', { name: 'Ejercicio', exact: true }).inputValue();
  const destination = page.getByRole('combobox', { name: 'Cuenta de resultados acumulados', exact: true });
  const label = 'Beneficios acumulados';
  const code = '3R-' + key();
  const choice = destination.locator('option').filter({ hasText: code });
  const exportBtn = button(page, 'Descargar propuesta CSV');
  await expect(exportBtn).toBeEnabled();
  await expect(choice).toHaveCount(0);
  const other = await page.context().newPage();
  await visit(other, '/app/accounting');
  const cat = other.locator('#catalogo');
  await fill(cat.getByLabel('Código'), code);
  await fill(cat.getByLabel('Nombre'), label);
  await cat.getByLabel('Tipo').selectOption('Equity');
  await button(cat, 'Agregar cuenta').click();
  await expect(cat.locator('tbody tr').filter({ hasText: code })).toContainText(label);
  await other.close();
  await expect(choice).toHaveCount(0);
  const downloads = [];
  page.on('download', file => downloads.push(file.suggestedFilename()));
  await exportBtn.click();
  const stale = page.getByRole('alert').filter({ hasText: 'Los datos del ejercicio cambiaron' });
  await expect(stale).toBeVisible();
  expect(downloads).toHaveLength(0);
  await button(page, 'Actualizar vista previa').click();
  await expect(choice).toHaveCount(1);
  await expect(stale).toHaveCount(0);
  await destination.selectOption({ label: code + ' · ' + label });
  await expect(destination.locator('option:checked')).toContainText(code);
  await page.screenshot({ path: info.outputPath('propuesta-anual-1366.png'), animations: 'disabled' });
  const rows = await download(page, exportBtn, 'propuesta-cierre-anual-' + fiscal + '.csv');
  expect(downloads).toHaveLength(1);
  expect(rows[0]).toEqual(['Sección', 'Concepto', 'Cuenta', 'Ejercicio', 'Moneda', 'Cargo', 'Abono', 'Importe']);
  expect(rows.slice(1).every(r => r.length === 8 && r[3] === fiscal && r[4] === 'DOP')).toBe(true);
  const row = (section, concept) => rows.find(r => r[0] === section && r[1] === concept);
  expect(row('Cuenta seleccionada', label)[2]).toBe(code);
  expect(row('Control', 'PROPUESTA NO CONTABILIZADA')).toBeDefined();
  const amount = concept => cents(row('Resultado', concept)[7]);
  expect(amount('Ingresos netos') - amount('Gastos netos')).toBe(amount('Resultado del ejercicio'));
  const lines = rows.filter(r => r[0] === 'Línea');
  const totals = row('Totales', 'Propuesta');
  for (const column of [5, 6]) {
    expect(lines.reduce((sum, line) => sum + cents(line[column]), 0)).toBe(cents(totals[column]));
    expect(row('Conciliación', 'Mayor')[column]).toBe(row('Conciliación', 'Diario')[column]);
  }
  expect(totals[5]).toBe(totals[6]);
  expect(totals[7]).toBe('0.00');
  expect(row('Conciliación', 'Diferencia').slice(5, 7)).toEqual(['0.00', '0.00']);
});

test('Salidas cierra y restituye un mes antiguo sin movimientos de la semilla local', async ({ page, baseURL }) => {
  const path = '/app/accounting/periods';
  await openLocalWorkspace(page, baseURL, '/app/accounting/annual-close');
  const exercise = page.getByRole('combobox', { name: 'Ejercicio', exact: true });
  const year = String(Number(await exercise.inputValue()) - 5);
  await exercise.selectOption(year);
  await expect(page.getByRole('heading', { name: 'Revisión del ejercicio ' + year })).toBeVisible();
  const journal = await page.getByText(/^Diario · Cargos/).innerText();
  test.skip(!/^Diario · Cargos [^\d]*0[.,]00 · Abonos [^\d]*0[.,]00$/.test(journal), 'Solo se permite un ejercicio sin movimientos.');
  const calendar = async p => {
    await visit(p, path);
    await p.getByRole('combobox', { name: 'Año contable', exact: true }).selectOption(year);
    const months = p.getByRole('region', { name: 'Calendario de cierres contables' })
      .getByRole('article', { name: new RegExp(' ' + year + '$') });
    await expect(months).toHaveCount(12);
    return months;
  };
  const months = await calendar(page);
  const available = months.filter({ has: button(page, 'Cerrar mes'), hasNotText: 'Última reapertura' });
  test.skip(await available.count() === 0, 'No quedan meses sin cierre previo en el ejercicio de ensayo.');
  const name = await available.first().getAttribute('aria-label');
  const month = p => p.getByRole('article', { name, exact: true });
  const note = p => p.getByLabel('Motivo requerido para la operación');
  const token = key();
  const closeReason = 'Cierre de ensayo local ' + token;
  const reopenReason = 'Restitución del ensayo local ' + token;
  async function restore(p) {
    const own = month(p).filter({ hasText: 'Motivo de cierre · ' + closeReason });
    await expect(own).toHaveCount(1);
    await fill(note(p), reopenReason);
    await button(own, 'Reabrir mes').click({ timeout: 5000 });
    await expect(month(p)).toContainText(reopenReason);
    await expect(button(month(p), 'Cerrar mes')).toBeEnabled();
  }
  await fill(note(page), closeReason);
  try {
    await button(month(page), 'Cerrar mes').click({ timeout: 5000 });
    await expect(month(page)).toContainText('Motivo de cierre · ' + closeReason);
    await expect(button(month(page), 'Reabrir mes')).toBeEnabled();
  } finally {
    try {
      await restore(page);
    } catch {
      // Un circuito perdido no debe dejar un cierre. Comprobar su autoría antes de reintentar.
      const rescue = await page.context().newPage();
      await calendar(rescue);
      if ((await month(rescue).innerText()).includes(closeReason)) await restore(rescue);
      await expect(month(rescue)).toContainText(reopenReason);
      await rescue.close();
    }
  }
  await calendar(page);
  await expect(month(page)).toContainText(reopenReason);
  await expect(button(month(page), 'Cerrar mes')).toBeEnabled();
});
