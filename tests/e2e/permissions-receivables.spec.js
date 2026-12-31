const { measureAccount } = require('./measure-account');
const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

// Synthetic tenant, customer, invoice, user and roles; all accounting is test-only.
test('cartera separa consulta de historial y registro de cobros, incluso tras revocar el rol', async ({ page, browser }, testInfo) => {
  test.setTimeout(180_000);
  const base = testInfo.project.use.baseURL || process.env.OJUNNYSYS_E2E_BASE_URL || 'http://127.0.0.1:5162';
  const mailpit = process.env.OJUNNYSYS_E2E_MAILPIT_API;
  test.skip(!mailpit, 'Configura Mailpit local para invitaciones sintéticas.');
  for (const url of [base, mailpit]) expect(['127.0.0.1', 'localhost', '[::1]']).toContain(new URL(url).hostname);
  await login(page, 'e2e-admin@ojunny.test', 'E2e-local-2026!', '/app/users');
  const suffix = randomUUID().slice(0, 8);
  const email = 'receivables-c08-' + suffix + '@ojunny.test';
  const password = 'E2e-Cartera-2026!';
  const roleName = 'E2E Cartera ' + suffix;
  const invoice = await createSyntheticInvoice(page, suffix);
  const createRole = await page.request.post('/api/v1/users/roles', {
    data: { name: roleName, permissions: ['receivables.view', 'receivables.history'] },
  });
  expect(createRole.ok()).toBeTruthy();
  const role = await createRole.json();
  const invitation = await page.request.post('/api/v1/users', {
    data: { displayName: 'Cartera QA ' + suffix, email, roleIds: [role.id] },
  });
  expect(invitation.ok()).toBeTruthy();
  let messageId;
  await expect.poll(async () => {
    const response = await page.request.get(mailpit + '/api/v1/search?query=' + encodeURIComponent(email));
    if (!response.ok()) return false;
    const messages = (await response.json()).messages || [];
    messageId = messages.find(x => x.Subject === 'Invitación a un espacio de OJunnySyS' &&
      x.To?.some(y => y.Address?.toLowerCase() === email.toLowerCase()))?.ID;
    return Boolean(messageId);
  }, { timeout: 30_000 }).toBe(true);
  const message = await (await page.request.get(mailpit + '/api/v1/message/' + messageId)).json();
  const invitationUrl = message.Text.match(/https?:\/\/[^\s]+account\/accept-invitation[^\s]*/)?.[0];
  expect(new URL(invitationUrl).origin).toBe(new URL(base).origin);
  const historyContext = await browser.newContext({ baseURL: base, viewport: { width: 390, height: 844 } });
  let collectContext;
  try {
    const history = await historyContext.newPage();
    await history.goto(invitationUrl);
    await measureAccount(history, 'P095');
    await history.getByLabel('Nueva contraseña').fill(password);
    await history.getByLabel('Confirma la contraseña').fill(password);
    await history.getByRole('button', { name: 'Guardar contraseña', exact: true }).click();
    await expect(history.getByRole('heading', { name: 'Contraseña actualizada' })).toBeVisible();
    await login(history, email, password, '/app/receivables');
    await waitForCarteraInteractive(history);
    await expect(history.getByRole('heading', { name: 'Cuentas por cobrar', exact: true })).toBeVisible();
    await expect(history.getByRole('region', { name: 'Historial de cobros' })).toBeVisible();
    const historyRow = history.getByRole('row').filter({ hasText: invoice.number });
    await expect(historyRow).toBeVisible();
    await expect(historyRow.getByRole('button', { name: 'Abonar', exact: true })).toHaveCount(0);
    await expect(history.getByRole('region', { name: 'Historial de cobros' })).toContainText('Cartera ' + suffix);
    await expect(history.getByRole('button', { name: 'Revertir cobro', exact: true })).toHaveCount(0);
    const randomSale = randomUUID();
    const absentReceipt = { idempotencyKey: randomUUID(), amount: 1, paymentMethodId: randomUUID() };
    const endpoint = '/api/v1/sales/' + randomSale + '/receipts';
    expect((await history.request.post(endpoint, { data: absentReceipt })).status()).toBe(403);
    await history.screenshot({ path: testInfo.outputPath('history-mobile.png'), fullPage: true });

    const changed = await page.request.put('/api/v1/users/roles/' + role.id, {
      data: { name: roleName, expectedRevision: role.revision, permissions: ['receivables.view', 'receivables.collect', 'sales-invoices.manage'] },
    });
    expect(changed.ok()).toBeTruthy();
    collectContext = await browser.newContext({ baseURL: base });
    const collector = await collectContext.newPage();
    await login(collector, email, password, '/app/receivables');
    await waitForCarteraInteractive(collector);
    await expect(collector.getByRole('heading', { name: 'Cuentas por cobrar', exact: true })).toBeVisible();
    await expect(collector.getByRole('region', { name: 'Historial de cobros' })).toHaveCount(0);
    await expect(collector.getByRole('row').filter({ hasText: invoice.number }).getByRole('button', { name: 'Abonar', exact: true })).toBeVisible();
    await expect(collector.getByRole('button', { name: 'Revertir cobro', exact: true })).toHaveCount(0);
    const allowed = await collector.request.post(endpoint, { data: absentReceipt });
    expect(allowed.status()).toBe(400);
    expect((await allowed.json()).error).toContain('La cuenta por cobrar no existe');
    await collector.screenshot({ path: testInfo.outputPath('collector-desktop.png'), fullPage: true });
    // Keep the invoice editor open while another session removes only collection permission.
    const invoiceInteractive = waitForInteractiveRender(collector);
    await collector.goto('/app/sales/invoices/new');
    await invoiceInteractive;
    await collector.getByLabel('Punto de facturación').selectOption(invoice.register.code);
    await collector.locator('#invoice-customer-search').fill(invoice.customer.email);
    await expect(collector.locator('#invoice-customer-search').locator('..').locator('..').getByRole('status')).toContainText('1 clientes');
    await collector.getByRole('combobox', { name: 'Cliente', exact: true }).selectOption(invoice.customer.id);
    await collector.locator('#invoice-product-search').fill(invoice.product.sku);
    await expect(collector.locator('#invoice-product-search').locator('..').locator('..').getByRole('status')).toContainText('1 productos');
    await collector.getByRole('combobox', { name: 'Artículo', exact: true }).selectOption(invoice.product.id);
    await collector.getByRole('button', { name: 'Agregar artículo' }).click();
    await collector.getByRole('button', { name: 'Revisar factura' }).click();
    await collector.getByLabel('Registrar cobro inicial').check();
    await collector.getByLabel('Importe del cobro').fill('15');
    await collector.getByLabel('Medio del cobro').selectOption(invoice.method.id);
    await collector.getByLabel('Referencia del cobro').fill('C08-' + suffix);
    // Blur the text input before checking that all state survived component re-renders.
    await collector.getByRole('heading', { name: 'Revisión y emisión' }).click();
    await expect(collector.getByLabel('Importe del cobro')).toHaveValue('15');
    await expect(collector.getByLabel('Medio del cobro')).toHaveValue(invoice.method.id);
    await expect(collector.getByLabel('Referencia del cobro')).toHaveValue('C08-' + suffix);
    const readStock = async () => (await (await page.request.get('/api/v1/products?search=' + encodeURIComponent(invoice.product.sku))).json())[0].stockOnHand;
    const stockBefore = await readStock();
    const updatedRole = await changed.json();
    const revoked = await page.request.put('/api/v1/users/roles/' + role.id, {
      data: { name: roleName, expectedRevision: updatedRole.revision, permissions: ['receivables.view', 'sales-invoices.manage'] },
    });
    expect(revoked.ok()).toBeTruthy();
    const emit = collector.getByRole('button', { name: 'Emitir factura', exact: true });
    if (await emit.isVisible()) await emit.click();
    // A revoked session can be redirected or rejected by live authorization in its open circuit.
    await expect.poll(async () => {
      if (collector.url().includes('/account/login')) return true;
      return await collector.getByText(/Ya no tienes permiso para registrar el cobro inicial|No tienes acceso|sesión.*expir/i).isVisible().catch(() => false);
    }, { timeout: 15_000 }).toBe(true);
    await expect(collector.getByRole('region', { name: 'Factura emitida' })).toHaveCount(0);
    expect(await readStock()).toBe(stockBefore);
    const denied = await collector.request.post(endpoint, { data: absentReceipt, maxRedirects: 0 });
    expect([302, 401, 403]).toContain(denied.status());
  } finally {
    await historyContext.close();
    await collectContext?.close();
  }
});

async function login(page, email, password, path) {
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(path));
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña').fill(password);
  await page.getByRole('button', { name: 'Iniciar sesión', exact: true }).click();
  await expect(page).toHaveURL(url => url.pathname === path);
}
async function waitForCarteraInteractive(page) {
  const interactive = waitForInteractiveRender(page);
  await page.reload();
  await interactive;
  await expect(page.getByRole('button', { name: 'Consultar corte', exact: true })).toBeEnabled();
  await expect(page.getByText('Actualizando cartera…', { exact: true })).toHaveCount(0);
}
function waitForInteractiveRender(page) {
  return new Promise((resolve, reject) => {
    const timeout = setTimeout(() => finish(new Error('Blazor no completó el render de cartera.')), 30_000);
    const onWebSocket = socket => {
      if (!socket.url().includes('/_blazor')) return;
      socket.on('framereceived', frame => {
        if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
      });
    };
    const finish = error => {
      clearTimeout(timeout);
      page.off('websocket', onWebSocket);
      if (error) reject(error); else resolve();
    };
    page.on('websocket', onWebSocket);
  });
}

async function createSyntheticInvoice(page, suffix) {
  const customerResponse = await page.request.post('/api/v1/customers', { data: {
    firstName: 'Cartera ' + suffix, lastName: 'QA', email: 'c08-' + suffix + '@example.test', phone: '8095550109'
  } });
  expect(customerResponse.status()).toBe(201);
  const customer = await customerResponse.json();
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const registerResponse = await page.request.post('/api/v1/pos/registers', { data: {
    code: 'C8' + suffix, name: 'Cartera QA ' + suffix, warehouseId: registers[0].warehouseId,
  } });
  expect(registerResponse.status()).toBe(201);
  const register = await registerResponse.json();
  const productResponse = await page.request.post('/api/v1/products', { data: {
    sku: 'C8-' + suffix, name: 'Artículo cartera ' + suffix, category: 'Pruebas', unitPrice: 100,
    stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0, initialWarehouseId: register.warehouseId,
  } });
  expect(productResponse.status()).toBe(201);
  const product = await productResponse.json();
  const invoice = { customerId: customer.id, registerCode: register.code, dueDate: '2099-12-31', lines: [{ productId: product.id, quantity: 1 }] };
  const review = await page.request.post('/api/v1/sales/invoices/preview', { data: invoice });
  expect(review.status()).toBe(200);
  const preview = await review.json();
  expect(preview.total).toBe(100);
  const method = (await (await page.request.get('/api/v1/pos/client/payment-options')).json()).find(item => item.code === 'transfer');
  expect(method).toBeTruthy();
  const issuance = await page.request.post('/api/v1/sales/invoices/', { data: {
    idempotencyKey: randomUUID(), invoice, expectedPricingVersion: preview.pricingVersion,
    initialReceipt: { idempotencyKey: randomUUID(), amount: 25, paymentMethodId: method.id, registerCode: register.code },
  } });
  expect(issuance.status()).toBe(200);
  const sale = await issuance.json();
  expect(sale.balanceDue).toBe(75);
  return { ...sale, customer, register, product, method };
}
