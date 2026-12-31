const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

test.use({ hasTouch: true, viewport: { width: 1280, height: 850 } });
test.describe.configure({ timeout: 145_000 });
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const order = page => page.locator('#pos-order-panel');
const quantity = page => order(page).getByRole('spinbutton', { name: /Cantidad de Artículo POS/ });
const token = () => randomUUID().slice(0, 8).toUpperCase();

test.beforeEach(async ({ page, baseURL, context }) => {
  const base = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(base.hostname);
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === base.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, '/app/sales');
});

async function terminal(page) {
  await page.goto('/app/pos');
  await expect(page.locator('#pos-search')).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('#pos-register')).toBeEnabled();
}

async function create(page, path, data) {
  const response = await page.request.post('/api/v1/' + path, { data });
  expect(response.status()).toBe(201);
  return response.json();
}

async function sale(page, clear = false) {
  const id = token();
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const { code, warehouseId } = await create(page, 'pos/registers', {
    code: 'Z' + id, name: 'Caja POS ' + id, warehouseId: registers[0].warehouseId,
  });
  const item = await create(page, 'products', {
    sku: 'POS-' + id, name: 'Artículo POS ' + id, category: 'Pruebas',
    unitPrice: 100, stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0, initialWarehouseId: warehouseId,
  });
  await terminal(page);
  const register = page.locator('#pos-register');
  const path = '/api/v1/pos/parked-sales/?registerCode=' + code;
  if (await register.inputValue() !== code) {
    const ready = page.waitForResponse(r => r.url().endsWith(path) && r.ok());
    await register.selectOption(code);
    await ready;
  }
  await expect(order(page)).toContainText('Turno cerrado · ' + code);
  const search = page.locator('#pos-search');
  if (clear) {
    const lookup = button(page,'Buscar');
    const before = await lookup.boundingBox();
    await search.fill('SIN-COINCIDENCIAS-' + id);
    const clearButton = button(page,'Limpiar búsqueda');
    await expect(clearButton).toBeVisible();
    const after = await lookup.boundingBox();
    for (const k of ['x','y','width','height']) expect(Math.abs(before[k]-after[k])).toBeLessThanOrEqual(1);
    await button(page, 'Buscar').click();
    await expect(page.getByText('No encontramos productos disponibles para esta terminal.')).toBeVisible();
    await button(page, 'Limpiar búsqueda').click();
    await expect(search).toHaveValue('');
    await expect(search).toBeFocused();
    await expect(clearButton).toHaveCount(0);
    await expect(page.locator('.pos-product-action').first()).toBeVisible();
  }
  await search.fill(item.sku);
  await Promise.all([
    page.waitForResponse(r => r.url().endsWith(path) && r.ok()),
    button(page,'Buscar').click()
  ]);
  await page.locator('.pos-product-action').filter({ hasText: item.name }).click();
  await expect(page.locator('.pos-draft-state')).toBeVisible();
  await expect(quantity(page)).toHaveValue('1');
  return { code, path, item };
}

async function geometry(page, controls) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  for (const control of controls) {
    await expect(control).toBeVisible();
    const box = await control.boundingBox();
    expect(Math.min(box.width, box.height)).toBeGreaterThanOrEqual(44);
    expect(box.x).toBeGreaterThanOrEqual(0);
    expect(box.x + box.width).toBeLessThanOrEqual(page.viewportSize().width + 1);
  }
  await expect(page.locator('#pos-checkout')).toBeInViewport({ ratio: 1 });
}

test('POS navega desde la terminal al historial de ventas a caja y al resumen', async ({ page }) => {
  await terminal(page);
  await page.locator('#primary-navigation a[href="/app/sales"]').click();
  await expect(page).toHaveURL('/app/sales');
  await expect(page.getByRole('heading', { name: 'Historial de ventas', exact: true })).toBeVisible();
  await terminal(page);
  await page.locator('header a[aria-label="Caja y arqueo"]').click();
  await expect(page).toHaveURL('/app/cash');
  await expect(page.getByRole('heading', { name: 'Caja y arqueo', exact: true })).toBeVisible();
  await terminal(page);
  await page.getByRole('link', { name: 'Volver al resumen de OJunnySyS' }).click();
  await expect(page).toHaveURL('/app');
  await expect(page.getByRole('heading', { name: 'Resumen del negocio', exact: true })).toBeVisible();
});

test('POS inscribe y revoca exclusivamente el dispositivo de este navegador de prueba', async ({ page }) => {
  await terminal(page);
  const label = 'Ensayo POS ' + token();
  const security = page.locator('details.pos-security');
  const name = security.getByLabel('Nombre del dispositivo POS');
  await expect(name).toBeHidden();
  await security.locator('summary').click();
  await expect(name).toBeVisible();
  await expect(name).toBeEditable();
  await name.fill(label);
  await button(security, 'Inscribir dispositivo').click();
  const row = security.getByText(label, { exact: true }).locator('../..');
  await expect(row).toContainText('Activo');
  await expect(button(security, 'Dispositivo inscrito')).toBeDisabled();
  await button(row, 'Revocar').click();
  await expect(row).toContainText('Revocado');
  await expect(button(security, 'Inscribir dispositivo')).toBeEnabled();
  const devices = await (await page.request.get('/api/v1/pos/client/devices')).json();
  expect(devices.filter(d => d.label === label).map(d => d.isActive)).toEqual([false]);
});

test('POS limpia una consulta vacía y retoma y elimina el borrador de su terminal', async ({ page }) => {
  const { code } = await sale(page, true);
  const save = button(order(page), 'Guardar');
  await save.click();
  await expect(quantity(page)).toHaveCount(0);
  const local = page.locator('details.pos-drafts');
  await local.locator('summary').click();
  const row = local.locator('article').filter({ hasText: 'terminal ' + code });
  await expect(row).toBeVisible();
  await button(row, 'Retomar').click();
  await expect(page.getByText(/Borrador retomado/)).toBeVisible();
  await expect(quantity(page)).toHaveValue('1');
  await expect(button(row, 'Eliminar')).toBeDisabled();
  await save.click();
  await expect(quantity(page)).toHaveCount(0);
  if (!(await row.isVisible())) await local.locator('summary').click();
  await button(row, 'Eliminar').click();
  await expect(local).toHaveCount(0);
  await terminal(page);
  await expect(local).toHaveCount(0);
  await expect(page.locator('#pos-checkout')).toBeDisabled();
});

test('POS actualiza una espera cancelada por API y permite editar y cancelar la nueva', async ({ page }) => {
  const { item, path } = await sale(page);
  const park = button(order(page), 'En espera');
  const summary = page.locator('summary').filter({ hasText: 'Ventas en espera' });
  const row = page.locator('article[data-parked-sale-id]').filter({ hasText: item.name });
  const current = async () => (await page.request.get(path)).json();
  const expand = async () => {
    await expect(row).toHaveCount(1);
    if (!(await row.isVisible())) await summary.click();
    await expect(row).toBeVisible();
  };
  await park.click();
  await expand();
  const [held] = await current();
  expect(held.id).toBe(await row.getAttribute('data-parked-sale-id'));
  expect(held.lines[0].productId).toBe(item.id);
  const cancelled = await page.request.post('/api/v1/pos/parked-sales/' + held.id + '/cancel', {
    data: { expectedRevision: held.revision },
  });
  expect(cancelled.ok()).toBe(true);
  await expect(row).toBeVisible();
  await button(page, 'Actualizar').click();
  await expect(row).toHaveCount(0);
  await expect(summary).toHaveCount(0);

  await page.locator('.pos-product-action').filter({ hasText: item.name }).click();
  await expect(page.locator('.pos-draft-state')).toBeVisible();
  await park.click();
  await expand();
  await button(row, 'Editar').click();
  await expect(row).toHaveCount(0);
  await expect(quantity(page)).toHaveValue('1');
  await expect(quantity(page)).toBeEditable();
  expect(await current()).toHaveLength(0);
  await order(page).getByRole('button', { name: /Agregar uno de Artículo POS/ }).click();
  await expect(quantity(page)).toHaveValue('2');
  await park.click();
  await expand();
  expect((await current())[0].lines[0].quantity).toBe(2);
  await button(row, 'Cancelar').click();
  await expect(page.getByText('Venta en espera cancelada')).toBeVisible();
  await expect(row).toHaveCount(0);
  expect(await current()).toHaveLength(0);
});

test('POS distribuye cien en dos medios y recupera el total al quitar uno y cerrar la apertura', async ({ page }, info) => {
  const { code } = await sale(page);
  const panel = order(page);
  const checkout = page.locator('#pos-checkout');
  const methods = panel.getByLabel('Medio de pago', { exact: true });
  const amounts = panel.getByLabel('Importe del medio de pago', { exact: true });
  const first = await methods.inputValue();
  const values = () => amounts.evaluateAll(list => list.map(el => el.valueAsNumber));
  await expect.poll(values).toEqual([100]);
  await button(panel, 'Dividir pago').click();
  await expect(methods).toHaveCount(2);
  expect(await methods.nth(1).inputValue()).not.toBe(first);
  await expect.poll(values).toEqual([100, 0]);
  await expect(checkout).toBeDisabled();
  await amounts.first().fill('40');
  await amounts.first().press('Tab');
  await expect.poll(values).toEqual([40, 60]);
  await expect(checkout).toBeEnabled();
  const remove = button(panel, 'Quitar medio de pago').nth(1);
  await remove.scrollIntoViewIfNeeded();
  await geometry(page, [remove, checkout]);
  await page.screenshot({ path: info.outputPath('pos-reparto-1280.png'), animations: 'disabled' });
  await remove.click();
  await expect(methods).toHaveCount(1);
  await expect(methods).toHaveValue(first);
  await expect.poll(values).toEqual([100]);
  const dialog = page.getByRole('dialog', { name: 'Abre el turno para cobrar' });
  for (const backdrop of [true, false]) {
    await checkout.click();
    await expect(dialog).toBeVisible();
    if (backdrop) await page.mouse.click(3, 3);
    else await button(dialog, 'Volver a la venta').click();
    await expect(dialog).toBeHidden();
    await expect(checkout).toBeFocused();
    await expect(quantity(page)).toHaveValue('1');
    await expect.poll(values).toEqual([100]);
    const session = await page.request.get('/api/v1/cash/session?registerCode=' + code);
    expect(session.ok()).toBe(true);
    expect((await session.text()).trim()).toMatch(/^(null)?$/);
  }
  await page.setViewportSize({ width: 390, height: 844 });
  const open = page.locator('#pos-order-open');
  const close = button(panel, 'Cerrar panel de venta');
  await open.tap();
  await expect(close).toBeFocused();
  const secondary = ['En espera','Guardar','Vaciar'].map(label=>button(panel,label));
  await geometry(page, [close, checkout, ...secondary]);
  for (const control of secondary) {
    await expect(control.locator('svg')).toBeVisible();
    expect(await control.evaluate(el=>el.scrollWidth<=el.clientWidth+1)).toBe(true);
  }
  await expect(secondary[0].locator('svg circle')).toBeVisible();
  await page.screenshot({ path: info.outputPath('pos-venta-390.png'), animations: 'disabled' });
  const backdrop = page.locator('.pos-ui-shell div.fixed.inset-0[aria-hidden="true"]');
  const bounds = await panel.boundingBox();
  expect(bounds.y).toBeGreaterThan(30);
  await backdrop.tap({ position: { x: 20, y: Math.floor(bounds.y) - 15 } });
  await expect(panel).toBeHidden();
  await expect(open).toBeFocused();
  await open.tap();
  await expect(quantity(page)).toHaveValue('1');
  await expect.poll(values).toEqual([100]);
});

test('POS recupera el recibo confirmado tras cancelar la navegación automática del navegador', async ({ page }) => {
  const { item } = await sale(page);
  await page.locator('#pos-checkout').click();
  const opening = page.getByRole('dialog', { name: 'Abre el turno para cobrar' });
  await expect(opening).toBeVisible();
  // Cancelar únicamente la primera salida. La venta y el recibo usan el servidor local real.
  await page.evaluate(() => window.addEventListener('beforeunload', e => {
    e.preventDefault();
    e.returnValue = '';
  }, { once: true }));
  const interrupted = page.waitForEvent('dialog', { timeout: 25_000 }).then(async prompt => {
    const kind = prompt.type();
    await prompt.dismiss();
    expect(kind).toBe('beforeunload');
  });
  const confirmed = page.waitForResponse(r => r.url().endsWith('/api/v1/pos/checkout') && r.ok());
  const [response] = await Promise.all([confirmed, interrupted,
    button(opening, 'Abrir turno y cobrar').click({ noWaitAfter: true })]);
  const receipt = await response.json();
  expect(receipt.total).toBe(100);
  const reopen = page.getByRole('link', { name: 'Volver a abrir el recibo · ' + receipt.number, exact: true });
  await expect(reopen).toHaveAttribute('href', '/app/receipts/' + receipt.id);
  await reopen.click();
  await expect(page).toHaveURL('/app/receipts/' + receipt.id);
  const paper = page.locator('article.receipt-paper');
  await expect(paper).toContainText(receipt.number);
  await expect(paper).toContainText(item.name);
});
