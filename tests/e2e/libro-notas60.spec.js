const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ viewport: { width: 1366, height: 850 }, hasTouch: true });
test.describe.configure({ timeout: 165_000 });
const notes = '/app/purchase-credit-notes';
const apiNotes = 'supplier-credit-notes/';
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const option = (select, value) => select.locator('option[value="' + value + '"]');
const field = (scope, name) => scope.getByRole('combobox', { name, exact: true });

async function api(page, path, data, status = data ? 201 : 200) {
  const response = await page.request.fetch('/api/v1/' + path, {
    method: data ? 'POST' : 'GET', data, maxRedirects: 0,
  });
  expect(response.status(), path).toBe(status);
  return response.json();
}

async function showNotes(page) {
  await Promise.all([waitForInteractiveRender(page), page.goto(notes)]);
  await expect(page.locator('#note-create')).toBeVisible();
}

async function dataSet(page, baseURL) {
  const base = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(base.hostname);
  await page.context().route(/^https?:/, route => new URL(route.request().url()).origin === base.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, '/app/purchase-invoices');
  const issuedOn = await page.getByLabel('Fecha de emisión').inputValue();
  const key = 'NC60-' + randomUUID().slice(0, 8).toUpperCase();
  const supplier = await api(page, 'suppliers', {
    name: 'Proveedor ' + key, email: key.toLowerCase() + '@example.test', phone: '8095550132',
  });
  const registers = await api(page, 'pos/registers?includeInactive=false');
  const warehouseId = registers[0].warehouseId;
  const product = await api(page, 'products', { sku: key, name: 'Pieza ' + key, category: 'Ensayo',
    unitPrice: 50, initialUnitCost: 25, stockOnHand: 1, taxRateOverride: 0, initialWarehouseId: warehouseId });
  const stock = async () => (await api(page, 'products?search=' + key)).find(x => x.id === product.id).stockOnHand;
  const invoice = async (suffix, quantity) => {
    const purchase = await api(page, 'purchases', { supplierId: supplier.id, warehouseId,
      reference: key + suffix, lines: [{ productId: product.id, quantity, unitCost: 25, taxRate: 0 }] });
    const lineId = purchase.lines[0].id;
    await api(page, 'purchases/' + purchase.id + '/receive',
      { idempotencyKey: randomUUID(), lines: [{ lineId, quantity }] }, 200);
    const document = await api(page, 'supplier-invoices/', {
      purchaseOrderId: purchase.id, invoiceNumber: 'FC-' + key + suffix, issuedOn, dueDate: issuedOn,
      lines: [{ purchaseOrderLineId: lineId, quantity }],
    });
    expect(document).toMatchObject({ supplierId: supplier.id, purchaseOrderId: purchase.id, total: quantity * 25 });
    return document;
  };
  const available = () => api(page, apiNotes + 'available?search=' + key);
  const open = () => api(page, apiNotes + 'suppliers/' + supplier.id + '/open-invoices');
  return { key, supplier, product, warehouseId, stock, invoice, available, open };
}

test('Notas de proveedor devuelve tres unidades y concilia el crédito parcial con otra factura propia', async ({ page, baseURL }, info) => {
  const { key, supplier, product, warehouseId, stock, invoice, available, open } = await dataSet(page, baseURL);
  const original = await invoice('-A', 4);
  const target = await invoice('-B', 3);
  const register = await api(page, 'pos/registers', { code: 'R' + key.slice(-8), name: 'Caja ' + key, warehouseId });
  // El abono solo existe en el ERP desechable y se asocia a nuestra compra y nuestra factura.
  const paid = await api(page, 'purchases/' + original.purchaseOrderId + '/payments', {
    idempotencyKey: randomUUID(), amount: 75, method: 1, reference: key,
    registerCode: register.code, supplierInvoiceId: original.id,
  }, 200);
  expect(paid).toMatchObject({ amountPaid: 75, balanceDue: 25 });
  expect(await stock()).toBe(8);
  await showNotes(page);
  const form = page.locator('#note-create');
  await form.locator('#credit-note-invoice-search').fill(original.invoiceNumber);
  const source = field(form, 'Factura del proveedor');
  await expect(source.locator('option[value]:not([value=""])')).toHaveCount(1);
  await source.selectOption(original.id);
  const noteNumber = 'DEV-' + key;
  const number = form.getByLabel('Número de nota del proveedor');
  await number.fill(noteNumber);
  await number.blur();
  const quantity = form.getByRole('spinbutton', { name: 'Devolver ' + product.name, exact: true });
  const registerNote = button(form, 'Registrar nota de crédito');
  await quantity.fill('5');
  await expect(quantity).toHaveAttribute('aria-invalid', 'true');
  await expect(registerNote).toBeDisabled();
  await quantity.fill('3');
  await expect(form.locator('.oj-note-total')).toContainText(/Total de nota\s*RD\$\s*75[.,]00/);
  await registerNote.click();
  await expect(page.getByRole('status').filter({ hasText: noteNumber })).toContainText(/Crédito generado RD\$\s*50[.,]00/);
  const registered = (await api(page, apiNotes + '?search=' + noteNumber)).items;
  expect(registered).toHaveLength(1);
  const [note] = registered;
  expect(note).toMatchObject({ supplierId: supplier.id, supplierInvoiceId: original.id,
    total: 75, appliedToInvoiceAmount: 25, unappliedAmount: 50, lines: [{ productId: product.id, quantity: 3 }] });
  expect(await stock()).toBe(5);
  expect(await available()).toMatchObject([{ supplierCreditNoteId: note.id, remainingAmount: 50 }]);
  expect(await open()).toMatchObject([{ supplierInvoiceId: target.id, balanceDue: 75 }]);
  const list = page.locator('#note-list');
  const search = list.locator('#supplier-credit-note-search');
  await search.fill(noteNumber + '-AUSENTE');
  await expect(list.locator('article[data-credit-note]')).toHaveCount(0);
  await expect(list.getByText(/Ninguna nota coincide/)).toBeVisible();
  await search.fill(noteNumber);
  const entry = list.locator('article[data-credit-note="' + note.id + '"]');
  await entry.locator('summary').click();
  await expect(entry.getByText(product.name + ' × 3', { exact: true })).toBeVisible();
  await expect(entry.locator('details')).toContainText(/Aplicado a la factura original RD\$\s*25[.,]00/);
  await expect(entry.locator('details')).toContainText(/Crédito generado al registrar RD\$\s*50[.,]00/);
  await entry.screenshot({ path: info.outputPath('nota-detalle.png'), animations: 'disabled' });

  const apply = page.locator('#note-apply');
  const credit = field(apply, 'Nota y proveedor');
  const destination = field(apply, 'Factura abierta');
  const amount = apply.getByLabel('Monto a aplicar');
  const submit = button(apply, 'Aplicar crédito');
  const preview = apply.locator('.oj-note-preview');
  const selectPair = async () => {
    await credit.selectOption(note.id);
    await expect(destination.locator('option')).toHaveCount(2);
    await expect(option(destination, target.id)).toContainText(target.invoiceNumber);
    await destination.selectOption(target.id);
  };
  await selectPair();
  await amount.fill('51');
  await expect(submit).toBeDisabled();
  await expect(preview).toContainText(/Máximo aplicable RD\$\s*50[.,]00/);
  await amount.fill('30');
  await expect(preview.locator('dd')).toHaveText([/50[.,]00$/, /75[.,]00$/, /20[.,]00$/, /45[.,]00$/]);
  const tracks = () => apply.locator('.oj-note-apply').evaluate(el => getComputedStyle(el).gridTemplateColumns.split(' ').length);
  await expect.poll(tracks).toBe(4);
  expect(await apply.evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
  const edges = await apply.locator('.oj-note-apply :is(input,select,button)').evaluateAll(items => items.map(x => x.getBoundingClientRect().top));
  expect(edges).toHaveLength(4);
  expect(Math.max(...edges)-Math.min(...edges)).toBeLessThan(1);
  const applyBox = await apply.boundingBox();
  expect(applyBox.height).toBeLessThan(400);
  await apply.screenshot({ path: info.outputPath('nota-aplicar-1366.png'), animations: 'disabled' });
  await page.setViewportSize({ width: 390, height: 844 });
  await expect.poll(tracks).toBe(1);
  await expect(submit).toBeEnabled();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await apply.screenshot({ path: info.outputPath('nota-aplicar-390.png'), animations: 'disabled' });
  await submit.tap();
  const history = page.locator('#note-history article').filter({ hasText: noteNumber });
  await expect(history).toContainText(target.invoiceNumber);
  await expect(history).toContainText(/RD\$\s*30[.,]00/);
  expect(await available()).toMatchObject([{ supplierCreditNoteId: note.id, remainingAmount: 20 }]);
  expect(await open()).toMatchObject([{ supplierInvoiceId: target.id, balanceDue: 45 }]);
  await selectPair();
  await amount.fill('20');
  await expect(preview.locator('dd')).toHaveText([/20[.,]00$/, /45[.,]00$/, /RD\$\s*0[.,]00$/, /25[.,]00$/]);
  await submit.tap();
  await expect(apply.getByRole('status').filter({ hasText: target.invoiceNumber })).toContainText(/20[.,]00/);
  await expect(history).toHaveCount(2);
  expect(await available()).toEqual([]);
  expect(await open()).toMatchObject([{ supplierInvoiceId: target.id, balanceDue: 25 }]);
  expect(await stock()).toBe(5);
});

test('Notas de proveedor avanza y vuelve sin omitir ni repetir documentos de la serie filtrada', async ({ page, baseURL }) => {
  const { key, stock, invoice, available } = await dataSet(page, baseURL);
  const original = await invoice('-SERIE', 26);
  const [line] = await api(page, apiNotes + 'invoices/' + original.id + '/returnable-lines');
  expect(line.availableToReturn).toBe(26);
  const created = [];
  for (let i = 1; i <= 26; i++) {
    const note = await api(page, apiNotes, { idempotencyKey: randomUUID(), supplierInvoiceId: original.id,
      creditNoteNumber: key + '-' + String(i).padStart(2, '0'),
      lines: [{ supplierInvoiceLineId: line.supplierInvoiceLineId, quantity: 1 }] });
    expect(note.appliedToInvoiceAmount).toBe(25);
    created.push(note.id);
  }
  await showNotes(page);
  await page.locator('#supplier-credit-note-search').fill(key);
  const nav = page.getByRole('navigation', { name: 'Paginación de notas de crédito' });
  const rows = page.locator('#note-list article[data-credit-note]');
  const ids = () => rows.evaluateAll(entries => entries.map(row => row.dataset.creditNote));
  await expect(nav).toContainText('Mostrando 25 de 26 · página 1 de 2');
  await expect(button(nav, 'Anterior')).toBeDisabled();
  const first = await ids();
  await button(nav, 'Siguiente').click();
  await expect(nav).toContainText('Mostrando 1 de 26 · página 2 de 2');
  await expect(button(nav, 'Siguiente')).toBeDisabled();
  expect([...first, ...await ids()].sort()).toEqual(created.sort());
  await button(nav, 'Anterior').click();
  await expect(nav).toContainText('Mostrando 25 de 26 · página 1 de 2');
  expect(await ids()).toEqual(first);
  expect(await stock()).toBe(1);
  expect(await available()).toEqual([]);
});
