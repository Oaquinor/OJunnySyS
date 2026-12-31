const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

test('landing pública presenta identidad, SEO básico y acceso al registro', async ({ page }) => {
  await page.goto('/');
  await expect(page).toHaveTitle(/OJunnySyS/);
  await expect(page.locator('meta[name="description"]')).toHaveAttribute('content', /punto de venta/i);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await expect(page.getByRole('link', { name: /crear espacio de prueba/i }).first()).toHaveAttribute('href', '/account/register');
  await expect(page.getByRole('link', { name: /iniciar sesión/i }).first()).toHaveAttribute('href', /account\/login/);
});

test('liveness y readiness informan el estado sin revelar detalles internos', async ({ request }) => {
  const live = await request.get('/health/live');
  expect(live.status()).toBe(200);
  expect(await live.text()).toBe('alive');

  const ready = await request.get('/health/ready');
  expect(ready.status()).toBe(200);
  expect(await ready.text()).toBe('ready');
});

test('navegación móvil inicia compacta, se puede abrir y lleva al resumen', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page);

  const navigation = page.getByRole('navigation', { name: 'Navegación principal' });
  const menu = page.locator('label[for="primary-navigation-toggle"]');
  await expect(menu).toBeVisible();
  await expect(navigation).toBeHidden();
  await menu.click();
  await expect(page.getByRole('checkbox', { name: 'Mostrar menú' })).toBeChecked();
  await expect(navigation).toBeVisible();
  await expect(navigation.getByRole('link', { name: /Punto de venta/ })).toBeVisible();
  await selectModule(page, 'Gestión comercial');
  await expect(page).toHaveURL(/\/app$/);
  await expect(page.getByRole('heading', { name: 'Resumen del negocio', exact: true })).toBeVisible();
});

test('navegación de escritorio permanece disponible sin desplegar el menú', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await signIn(page);

  await expect(page.locator('label[for="primary-navigation-toggle"]')).toBeHidden();
  const navigation = page.getByRole('navigation', { name: 'Navegación principal' });
  await expect(navigation).toBeVisible();
  await expect(navigation.getByRole('link', { name: /Punto de venta/ })).toBeVisible();
  await expect(navigation.getByRole('link', { name: /Productos/ })).toHaveCount(0);
  await selectModule(page, 'Gestión comercial');
  const productsSection = navigation.locator('details', { hasText: 'Productos e inventario' });
  const productsLink = productsSection.getByRole('link', { name: 'Productos', exact: true, includeHidden: true });
  await expect(productsLink).toBeHidden();
  await productsSection.locator('summary').click();
  await expect(productsLink).toBeVisible();
  await productsLink.click();
  await expect(page).toHaveURL(/\/app\/products$/);
  await expect(productsSection).toHaveAttribute('open', '');
  await expect(productsLink).toHaveAttribute('aria-current', 'page');
  await expect(page.getByRole('navigation', { name: 'Navegación principal' }).getByRole('link', { name: /Punto de venta/ })).toHaveCount(0);
});

test('la ruta histórica del POS redirige a la única experiencia vigente', async ({ page }) => {
  await signIn(page);
  await page.goto('/app/pos/legacy');
  await expect(page).toHaveURL(/\/app\/pos$/);
  await expect(page.getByRole('heading', { name: 'Punto de venta' })).toBeVisible();
});

test('POS presenta el QR configurado para un medio de pago y su endpoint devuelve SVG protegido', async ({ page }) => {
  await signIn(page);
  const paymentsPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/settings/payments');
  await paymentsPageInteractive;

  const createPanel = page.locator('.settings-panel').nth(1);
  await createPanel.getByLabel('Nombre', { exact: true }).fill('Transferencia QR E2E');
  await createPanel.getByLabel('Clasificación').selectOption('Transfer');
  await createPanel.getByLabel('Nombre de cuenta').fill('Cuenta de prueba');
  await createPanel.getByLabel('Cuenta / referencia').fill('123456789');
  await createPanel.getByLabel(/Contenido QR opcional/).fill('bankapp://pay?account=123456789&amount=1250.00');
  await createPanel.getByRole('button', { name: 'Agregar medio' }).click();
  await expect(page.getByText(/Medio de pago creado\./)).toBeVisible();

  await page.goto('/app/pos');
  await waitForPosClient(page);
  await page.getByLabel('Medio de pago', { exact: true }).selectOption({ label: 'Transferencia QR E2E' });
  const qrImage = page.getByRole('img', { name: 'Código QR para pagar con Transferencia QR E2E' });
  await expect(qrImage).toBeVisible();
  await expect(page.getByText('Cuenta de prueba', { exact: true })).toBeVisible();
  await expect(page.getByText('123456789', { exact: true })).toBeVisible();
  await expect.poll(() => qrImage.evaluate(image => image.naturalWidth)).toBeGreaterThan(0);

  const qrUrl = await qrImage.getAttribute('src');
  const response = await page.request.get(new URL(qrUrl, page.url()).toString());
  expect(response.status()).toBe(200);
  expect(response.headers()['content-type']).toContain('image/svg+xml');
  expect(response.headers()['cache-control']).toContain('no-store');
  expect(await response.text()).toContain('<svg');
});

test('conciliación bancaria importa extractos con débito y crédito separados y exige revalidar cambios', async ({ page }) => {
  await signIn(page);
  const bankingPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/banking');
  await bankingPageInteractive;

  await page.getByLabel('Nombre de la cuenta').fill('Cuenta bancaria E2E');
  await page.getByLabel('Banco o institución').fill('Banco de prueba');
  await page.getByLabel('Cuenta contable').selectOption({ label: '1010 · Bancos' });
  await page.getByRole('button', { name: 'Agregar cuenta' }).click();
  await expect(page.getByText('La cuenta bancaria quedó vinculada al mayor contable.')).toBeVisible();

  await page.locator('input[type="file"]').setInputFiles({
    name: 'extracto-bancario.csv',
    mimeType: 'text/csv',
    buffer: Buffer.from('Fecha de transacción;Descripción;Débito RD$;Crédito RD$;No. Referencia\n27/11/2026;Pago a proveedor;15,00;;OP-8\n28/11/2026;Depósito;;125,50;DP-9', 'utf8'),
  });

  const debitColumn = page.getByLabel(/Columna de débitos/);
  const creditColumn = page.getByLabel(/Columna de créditos/);
  await expect(debitColumn).toHaveValue('2');
  await expect(creditColumn).toHaveValue('3');
  await expect(page.getByLabel('Formato de fecha')).toHaveValue('DayMonthYear');
  await expect(page.getByLabel('Formato decimal')).toHaveValue('DecimalComma');
  await page.getByRole('button', { name: 'Validar e importar 2 filas' }).click();
  await expect(page.getByText('2 movimientos CSV validados y cargados en el formulario.')).toBeVisible();

  await debitColumn.selectOption('');
  await expect(page.getByRole('button', { name: 'Guardar estado bancario' })).toBeDisabled();

  await debitColumn.selectOption('2');
  await page.getByRole('button', { name: 'Validar e importar 2 filas' }).click();
  await expect(page.getByText('2 movimientos CSV validados y cargados en el formulario.')).toBeVisible();
  await page.getByLabel('Cuenta bancaria').selectOption({ label: 'Cuenta bancaria E2E · 1010' });
  await page.getByLabel('Referencia del estado').fill('E2E-CONCILIACION-01');
  await page.getByLabel('Balance inicial').fill('0');
  await page.getByLabel('Balance final').fill('110.5');
  await page.getByRole('button', { name: 'Guardar estado bancario' }).click();
  await expect(page).toHaveURL(/\/app\/banking\/reconciliations\//);
  await expect(page.getByRole('heading', { name: 'Movimientos bancarios' })).toBeVisible();
  await expect(page.getByText('Conciliación aún presenta diferencia.')).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

test('venta en efectivo recorre POS, recibo y cierre de caja con saldo cuadrado', async ({ page }, testInfo) => {
  test.setTimeout(120_000);
  await page.addInitScript(() => {
    window.__ojunnySySPrintCalls = 0;
    window.print = () => { window.__ojunnySySPrintCalls++; };
  });
  await signIn(page);
  await ensureCashClosed(page);
  await page.goto('/app/pos');
  await waitForPosClient(page);

  await expect(page.getByRole('button', { name: /Café de origen · 250 g/ })).toBeVisible();
  await page.getByRole('button', { name: /Café de origen · 250 g/ }).click();
  await expect(page.getByRole('complementary', { name: 'Venta actual' }).getByRole('heading', { name: 'Venta', exact: true })).toBeVisible();
  await page.locator('#pos-checkout').click();
  const openingDialog = page.getByRole('dialog', { name: 'Abre el turno para cobrar' });
  await expect(openingDialog).toBeVisible();
  await openingDialog.getByLabel('Efectivo inicial').fill('1000');
  const receiptNavigation = page.waitForURL(/\/app\/receipts\/[^?]+\?print=true$/, { timeout: 60_000 });
  await openingDialog.getByRole('button', { name: 'Abrir turno y cobrar' }).click();
  await receiptNavigation;
  await expect(page.getByRole('heading', { name: 'Comprobante de venta' })).toBeVisible();
  await expect(page.locator('article.receipt-paper')).toContainText('N.º DE VENTA');
  await expect.poll(() => page.evaluate(() => window.__ojunnySySPrintCalls)).toBe(1);
  await expect(page.locator('article.receipt-paper')).toContainText('Café de origen · 250 g');
  await expect(page.locator('article.receipt-paper')).toContainText('RD$566.40');

  await page.getByLabel('Cantidad a devolver de Café de origen · 250 g').fill('1');
  await expect(page.getByText('Crédito estimado:').locator('..')).toContainText('RD$566.40');
  await page.getByText('Comparar con otro artículo',{exact:true}).click();
  await page.getByLabel('Total del reemplazo con impuestos').fill('600');
  await expect(page.locator('#exchange-preview')).toContainText('33.60 más caro');
  await page.locator('#exchange-preview').scrollIntoViewIfNeeded();
  await page.screenshot({ path: testInfo.outputPath('cambio-1280.png'), animations: 'disabled' });
  await page.getByLabel('Medio de reembolso (solo si el valor ya fue pagado)').selectOption({ label: 'Efectivo' });
  await page.getByRole('button', { name: 'Registrar devolución' }).click();
  await expect(page.getByText('Devolución registrada con su nota de crédito y movimiento contable.')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Notas de crédito registradas' })).toBeVisible();
  await expect(page.getByRole('navigation', { name: 'Documentos de posventa' })).toHaveCount(0);
  await expect(page.locator('article.receipt-paper')).toContainText('Café de origen · 250 g');

  await page.getByRole('link', { name: 'Volver al punto de venta' }).click();
  await expect(page).toHaveURL(/\/app\/pos$/);
  await expect(page.getByRole('heading', { name: 'Punto de venta' })).toBeVisible({ timeout: 60_000 });

  await page.goto('/app/cash');
  const countedCash = page.getByLabel('Efectivo contado');
  await expect(countedCash).toHaveValue('1000.00');
  await page.getByRole('button', { name: 'Cerrar caja y guardar arqueo' }).click();
  await expect(page.getByText(/Caja cerrada\. Diferencia: RD\$0\.00/)).toBeVisible();
  await expect(page.locator('table tbody tr').first()).toContainText('Cerrada');
});

test('POS responde a 320/390/1366 px y al ancho equivalente a zoom 200 %, con foco de teclado en búsqueda', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  await page.goto('/app/pos');
  await waitForPosClient(page);
  await expect(page.getByRole('textbox', { name: 'Buscar productos' })).toBeVisible({ timeout: 60_000 });

  const screenshots = process.env.OJUNNYSYS_QA_SCREENSHOT_DIR || require('node:path').resolve('test-results/pos-park-auth-responsive');
  await require('node:fs/promises').mkdir(screenshots, { recursive: true });
  for (const width of [320, 390, 683, 1366]) {
    await page.setViewportSize({ width, height: width === 1366 ? 900 : 760 });
    await expect(page.getByRole('heading', { name: 'Punto de venta' })).toBeVisible();
    const sizing = await page.evaluate(() => ({ viewport: window.innerWidth, content: document.documentElement.scrollWidth }));
    expect(sizing.content, `POS overflow at viewport ${width}px`).toBeLessThanOrEqual(sizing.viewport);
    await page.screenshot({ path: `${screenshots}/pos-${width}px.png`, fullPage: true });
  }
  await page.setViewportSize({ width: 390, height: 844 });
  const search = page.getByRole('textbox', { name: 'Buscar productos' });
  await search.focus();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('button', { name: 'Buscar', exact: true })).toBeFocused();
});

test('venta en espera se retoma en otro terminal con vendedor revalidado y se puede cancelar', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const sellers = await (await page.request.get('/api/v1/pos/client/sellers')).json();
  const paymentOptions = await (await page.request.get('/api/v1/pos/client/payment-options')).json();
  expect(sellers.length).toBeGreaterThan(0);
  const sellerId = sellers[0].id;
  const cardMethod = paymentOptions.find(method => method.type === 1 || method.type === 'Card');
  await page.goto('/app/pos');
  await waitForPosClient(page);
  await page.locator('#seller').selectOption(sellerId);
  if (cardMethod) await page.getByRole('combobox', { name: 'Medio de pago' }).selectOption(cardMethod.id);
  const product = page.getByRole('button', { name: /Café de origen · 250 g/ });
  await expect(product).toBeVisible();
  await product.click();
  const parkedId = await parkCurrentSale(page);

  const otherTerminal = await page.context().newPage();
  try {
    await otherTerminal.goto('/app/pos');
    await waitForPosClient(otherTerminal);
    const parkedSales = otherTerminal.locator('details').filter({ hasText: 'Ventas en espera' });
    await expect(parkedSales).toBeVisible();
    await parkedSales.locator('summary').click();
    const parked = parkedSales.locator(`[data-parked-sale-id="${parkedId}"]`);
    await expect(parked).toHaveCount(1);
    await parked.getByRole('button', { name: 'Retomar', exact: true }).click();
    await expect(otherTerminal.locator('div[role="status"]').filter({ hasText: 'Venta retomada' })).toBeVisible();
    await expect(otherTerminal.locator('#seller')).toHaveValue(sellerId);
    await expect(otherTerminal.locator('#seller')).toBeDisabled();
    if (cardMethod) await expect(otherTerminal.getByRole('combobox', { name: 'Medio de pago' })).toHaveValue(cardMethod.id);
    await otherTerminal.getByRole('button', { name: 'Confirmo las condiciones de la venta' }).click();
    await expect(otherTerminal.getByText(/Condiciones revisadas/)).toBeVisible();
    await otherTerminal.getByRole('button', { name: 'Vaciar' }).click();
    await expect(otherTerminal.getByText('Venta en espera cancelada', { exact: true })).toBeVisible();
  } finally {
    await otherTerminal.close();
  }
});

async function parkCurrentSale(page) {
  const savedResponse = page.waitForResponse(response =>
    response.request().method() === 'POST' &&
    new URL(response.url()).pathname.replace(/\/$/, '') === '/api/v1/pos/parked-sales');
  await page.getByRole('button', { name: 'En espera' }).click();
  const response = await savedResponse;
  expect(response.ok()).toBe(true);
  const parked = await response.json();
  expect(parked.id).toBeTruthy();
  await expect(page.getByText(/Venta guardada en espera/)).toBeVisible();
  return parked.id;
}

test('venta a crédito conserva cliente, vencimiento, lista y NCF al reanudarse', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const customerPage = await (await page.request.get('/api/v1/pos/client/customers?page=1&pageSize=1')).json();
  expect(customerPage.items.length).toBeGreaterThan(0);
  const customers = customerPage.items;
  const lists = await (await page.request.get('/api/v1/pos/client/price-lists')).json();
  const ncfTypes = await (await page.request.get('/api/v1/pos/client/ncf-types')).json();
  await page.goto('/app/pos');
  await waitForPosClient(page);
  await page.locator('#pos-customer-selection').selectOption(customers[0].id);
  await page.locator('#sale-mode').selectOption('True');
  const dueDate = new Date();
  dueDate.setDate(dueDate.getDate() + 40);
  const dueDateValue = `${dueDate.getFullYear()}-${String(dueDate.getMonth() + 1).padStart(2, '0')}-${String(dueDate.getDate()).padStart(2, '0')}`;
  await page.getByLabel('Vencimiento').fill(dueDateValue);
  if (lists.length > 0) await page.getByLabel('Lista de precios').selectOption(lists[0].id);
  if (ncfTypes.includes('B02')) await page.getByLabel('Comprobante de venta').selectOption('B02');
  const product = page.getByRole('button', { name: /Café de origen · 250 g/ });
  await expect(product).toBeVisible();
  await product.click();
  const parkedId = await parkCurrentSale(page);

  const otherTerminal = await page.context().newPage();
  try {
    await otherTerminal.goto('/app/pos');
    await waitForPosClient(otherTerminal);
    const parkedSales = otherTerminal.locator('details').filter({ hasText: 'Ventas en espera' });
    await expect(parkedSales).toBeVisible();
    await parkedSales.locator('summary').click();
    const parked = parkedSales.locator(`[data-parked-sale-id="${parkedId}"]`);
    await expect(parked).toHaveCount(1);
    await expect(parked).toContainText('Crédito · vence');
    await parked.getByRole('button', { name: 'Retomar', exact: true }).click();
    await expect(otherTerminal.locator('#sale-mode')).toHaveValue('True');
    await expect(otherTerminal.locator('#pos-customer-selection')).toHaveValue(customers[0].id);
    await expect(otherTerminal.getByLabel('Vencimiento')).toHaveValue(dueDateValue);
    if (lists.length > 0) await expect(otherTerminal.getByLabel('Lista de precios')).toHaveValue(lists[0].id);
    if (ncfTypes.includes('B02')) await expect(otherTerminal.getByLabel('Comprobante de venta')).toHaveValue('B02');
    await expect(otherTerminal.locator('p').filter({ hasText: /^Total guardado:/ })).toBeVisible();
    await otherTerminal.getByRole('button', { name: 'Confirmo las condiciones de la venta' }).click();
    await expect(otherTerminal.getByText(/Condiciones revisadas/)).toBeVisible();
    await otherTerminal.getByRole('button', { name: 'Vaciar' }).click();
    await expect(otherTerminal.getByText('Venta en espera cancelada', { exact: true })).toBeVisible();
  } finally {
    await otherTerminal.close();
  }
});

test('certificación e-CF muestra tipos de documento legibles y seleccionables', async ({ page }) => {
  await signIn(page);
  await page.goto('/app/settings/electronic-certification');
  await expect(page.getByRole('heading', { name: 'Certificación e-CF' })).toBeVisible();
  const documentType = page.getByLabel('Tipo de documento fiscal');
  await expect(documentType).toHaveValue('31');
  await expect(documentType.locator('option')).toHaveText([
    'E31 — Factura de Crédito Fiscal Electrónica',
    'E32 — Factura de Consumo Electrónica',
    'E33 — Nota de Débito Electrónica',
    'E34 — Nota de Crédito Electrónica',
    'E41 — Compras Electrónico',
    'E43 — Gastos Menores Electrónico',
    'E44 — Regímenes Especiales Electrónico',
    'E45 — Gubernamental Electrónico',
    'E46 — Comprobante de Exportaciones Electrónico',
    'E47 — Comprobante para Pagos al Exterior Electrónico',
    'ACECF — Aprobación comercial (validación local)',
  ]);
  await documentType.selectOption('34');
  await expect(documentType).toHaveValue('34');
});

test('CRM permite actualizar una oportunidad y reasignar a la persona responsable', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const suffix = randomUUID().slice(0, 8);
  const customerName = `Cliente CRM ${suffix}`;
  const email = `cliente-crm-${suffix}@example.test`;

  const customersInteractive = waitForInteractiveRender(page);
  await page.goto('/app/customers');
  await customersInteractive;
  await page.getByRole('button', { name: 'Nuevo cliente' }).click();
  const customerForm = page.locator('.modal-card');
  await customerForm.getByLabel('Nombre', { exact: true }).fill(customerName);
  await customerForm.getByLabel('Correo electrónico').fill(email);
  await customerForm.getByLabel('Teléfono').fill('809-555-8181');
  await customerForm.getByRole('button', { name: 'Guardar cliente' }).click();
  await expect(page.getByText('Cliente agregado correctamente')).toBeVisible();

  const crmInteractive = waitForInteractiveRender(page);
  await page.goto('/app/crm');
  await crmInteractive;
  await page.getByRole('button', { name: 'Nueva oportunidad' }).click();
  const opportunityForm = page.locator('.modal-card');
  await opportunityForm.getByRole('searchbox', { name: 'Buscar cliente' }).fill(email);
  await opportunityForm.getByRole('button', { name: 'Buscar clientes' }).click();
  await opportunityForm.getByLabel('Cliente', { exact: true }).selectOption({ label: customerName });
  await opportunityForm.getByLabel('Nombre del negocio').fill(`Contrato ${suffix}`);
  await opportunityForm.getByLabel('Valor estimado').fill('12500');
  await opportunityForm.getByLabel('Responsable').selectOption({ index: 1 });
  await opportunityForm.getByRole('button', { name: 'Crear oportunidad' }).click();
  await expect(page.getByText('Oportunidad creada')).toBeVisible();

  const opportunity = page.locator('article').filter({ hasText: `Contrato ${suffix}` }).first();
  await opportunity.getByRole('button', { name: 'Editar' }).click();
  const editForm = page.locator('.modal-card');
  await expect(editForm.getByText(customerName)).toBeVisible();
  await editForm.getByLabel('Nombre del negocio').fill(`Contrato renovado ${suffix}`);
  await editForm.getByLabel('Valor estimado').fill('18750');
  await editForm.getByLabel('Responsable').selectOption('');
  await editForm.getByRole('button', { name: 'Guardar cambios' }).click();

  await expect(page.getByText('Oportunidad actualizada')).toBeVisible();
  const updated = page.locator('article').filter({ hasText: `Contrato renovado ${suffix}` }).first();
  await expect(updated).toContainText('RD$18,750');
  await expect(updated).toContainText('Sin asignar');
});

test('facturación administrativa emite sin caja y recupera la misma factura tras una interrupción', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const suffix = randomUUID().slice(0, 8);
  const customers = await page.request.post('/api/v1/customers', { data: {
    firstName: `Factura ${suffix}`, lastName: 'Administrativa', email: `invoice-${suffix}@example.test`, phone: '8095553344',
  } });
  expect(customers.status()).toBe(201);
  const customer = await customers.json();
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const registerResponse = await page.request.post('/api/v1/pos/registers', { data: {
    code: `FA${suffix}`, name: `Facturación ${suffix}`, warehouseId: registers[0].warehouseId,
  } });
  expect(registerResponse.status()).toBe(201);
  const register = await registerResponse.json();
  const productResponse = await page.request.post('/api/v1/products', { data: {
    sku: `FA-${suffix}`, name: `Artículo factura ${suffix}`, category: 'Pruebas', unitPrice: 100,
    stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0.18, initialWarehouseId: register.warehouseId,
  } });
  expect(productResponse.status()).toBe(201);
  const product = await productResponse.json();
  await page.addInitScript(() => {
    const set = Storage.prototype.setItem;
    Storage.prototype.setItem = function(key, value) {
      if (key.startsWith('ojunny:invoice-submission:v1:')) window.__invoiceSubmission = { key, value };
      return set.call(this, key, value);
    };
  });
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/sales/invoices/new'); await interactive;
  await page.getByLabel('Punto de facturación').selectOption(register.code);
  await page.locator('#invoice-customer-search').fill(customer.email);
  await expect(page.locator('#invoice-customer-search').locator('..').locator('..').getByRole('status')).toContainText('1 clientes');
  await page.getByRole('combobox', { name: 'Cliente', exact: true }).selectOption(customer.id);
  await page.locator('#invoice-product-search').fill(product.sku);
  await expect(page.locator('#invoice-product-search').locator('..').locator('..').getByRole('status')).toContainText('1 productos');
  await page.getByRole('combobox', { name: 'Artículo', exact: true }).selectOption(product.id);
  await page.getByLabel('Cantidad', { exact: true }).fill('2');
  await page.getByRole('button', { name: 'Agregar artículo' }).click();
  const draftTitle = `Borrador factura ${suffix}`;
  await page.getByLabel(`Descuento de ${product.name}`, { exact: true }).fill('10');
  await page.getByLabel('Nombre del borrador').fill(draftTitle);
  await page.getByRole('button', { name: 'Guardar borrador', exact: true }).click();
  await expect(page.getByText('Borrador guardado en la empresa.')).toBeVisible();
  const draftResponse = await page.request.get('/api/v1/sales/invoices/drafts');
  const draft = (await draftResponse.json()).items.find(item => item.title === draftTitle);
  expect(draft).toBeTruthy();
  const draftReload = waitForInteractiveRender(page);
  await page.reload(); await draftReload;
  const drafts = page.getByRole('region', { name: 'Borradores de facturación' });
  await drafts.locator('div.rounded-xl').filter({ hasText: draftTitle }).getByRole('button', { name: 'Abrir borrador' }).click();
  await expect(page.getByText('Borrador recuperado. Guarda cualquier cambio antes de emitir.')).toBeVisible();
  await expect(page.getByLabel(`Descuento de ${product.name}`, { exact: true })).toHaveValue('10');
  await page.getByLabel('Nombre del borrador').fill(`${draftTitle} revisado`);
  await page.getByRole('button', { name: 'Guardar borrador', exact: true }).click();
  await expect(page.getByText('Borrador guardado en la empresa.')).toBeVisible();
  const revisedDraft = await (await page.request.get(`/api/v1/sales/invoices/drafts/${draft.id}`)).json();
  expect(revisedDraft.revision).toBe(1);
  expect(revisedDraft.title).toBe(`${draftTitle} revisado`);

  await expect(page.getByRole('combobox', { name: 'Cliente', exact: true })).toHaveValue(customer.id);
  await page.getByRole('button', { name: 'Revisar factura' }).click();
  const review = page.getByRole('complementary', { name: 'Resumen de facturación' });
  await expect(review).toContainText('RD$212.40');
  await expect(page.getByRole('region', { name: 'Detalle revisado' })).toContainText(product.name);
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: 'artifacts/invoice-mobile-review.png', fullPage: true });
  await page.getByRole('button', { name: 'Emitir factura', exact: true }).click();
  const result = page.getByRole('region', { name: 'Factura emitida' });
  await expect(result).toBeVisible();
  const heading = await result.getByRole('heading').innerText();
  const saved = await page.evaluate(() => window.__invoiceSubmission);
  expect(saved?.key).toBeTruthy();
  const command = JSON.parse(saved.value).request;
  const issued = await (await page.request.get('/api/v1/sales?limit=100')).json();
  const invoice = issued.find(item => item.number === heading.replace('Factura ', '').replace(' emitida', ''));
  expect(invoice.origin).toBe(1);
  const emittedDraft = await (await page.request.get(`/api/v1/sales/invoices/drafts/${draft.id}`)).json();
  expect(emittedDraft.status).toBe(1);
  expect(emittedDraft.issuedSaleId).toBe(invoice.id);
  expect(invoice.balanceDue).toBe(212.4);
  const cash = await page.request.get(`/api/v1/cash/session?registerCode=${register.code}`);
  expect(await cash.text()).toMatch(/^(null)?$/);
  // Simulate a response lost after the server committed: the exact saved command is still pending.
  await expect.poll(() => page.evaluate(key => localStorage.getItem(key), saved.key)).toBeNull();
  await page.evaluate(({ key, value }) => localStorage.setItem(key, value), saved);
  const recovery = waitForInteractiveRender(page);
  await page.reload(); await recovery;
  await expect(page.getByText('Hay una emisión pendiente de confirmar.', { exact: false })).toBeVisible();
  await page.getByRole('button', { name: 'Reintentar emisión' }).click();
  await expect(page.getByRole('region', { name: 'Factura emitida' }).getByRole('heading')).toHaveText(heading);
  const replay = await page.request.post('/api/v1/sales/invoices/', { data: command });
  expect(replay.status()).toBe(200);
  expect((await replay.json()).id).toBe(invoice.id);
  const catalog = await (await page.request.get(`/api/v1/products?search=${product.sku}`)).json();
  expect(catalog[0].stockOnHand).toBe(8);
  expect(await page.evaluate(key => localStorage.getItem(key), saved.key)).toBeNull();
  await page.getByRole('link', { name: 'Ver e imprimir factura' }).click();
  await expect(page.locator('#invoice-print-document')).toContainText(product.name);
  await expect(page.locator('#invoice-print-document')).toContainText('RD$212.40');
  await expect(page.locator('#invoice-print-document')).toContainText('Descuento 10%');
  await page.evaluate(() => { window.print = () => {}; });
  await page.getByRole('button', { name: 'Imprimir / guardar PDF' }).click();
  const pdf = (await page.pdf({ preferCSSPageSize: true })).toString('latin1');
  const box = pdf.match(/\/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]/);
  expect(Number(box[1])).toBeCloseTo(595.28, 0);
  expect(Number(box[2])).toBeCloseTo(841.89, 0);
  const cancelTitle = `Descartar ${suffix}`;
  const cancelResponse = await page.request.post('/api/v1/sales/invoices/drafts', { data: { title: cancelTitle, invoice: command.invoice } });
  expect(cancelResponse.status()).toBe(201);
  const cancelDraft = await cancelResponse.json();
  const cancelInteractive = waitForInteractiveRender(page);
  await page.goto('/app/sales/invoices/new'); await cancelInteractive;
  const cancelRow = page.getByRole('region', { name: 'Borradores de facturación' }).locator('div.rounded-xl').filter({ hasText: cancelTitle });
  await cancelRow.getByRole('button', { name: 'Abrir borrador' }).click();
  await expect(page.getByLabel('Nombre del borrador')).toHaveValue(cancelTitle);
  await cancelRow.getByRole('button', { name: 'Cancelar borrador' }).click();
  const cancelDialog = page.getByRole('dialog', { name: 'Cancelar borrador' });
  await cancelDialog.getByRole('button', { name: 'Volver', exact: true }).click();
  expect((await (await page.request.get(`/api/v1/sales/invoices/drafts/${cancelDraft.id}`)).json()).status).toBe(0);
  await cancelRow.getByRole('button', { name: 'Cancelar borrador' }).click();
  await cancelDialog.getByRole('button', { name: 'Confirmar cancelación' }).click();
  await expect(page.getByText('Borrador cancelado. Su historial se conserva.')).toBeVisible();
  await expect(cancelRow).toHaveCount(0);
  await page.getByLabel('Estado del borrador').selectOption('Cancelled');
  await expect(cancelRow).toContainText('Cancelado');
  await expect(cancelRow.getByRole('button', { name: 'Cancelar borrador' })).toHaveCount(0);

  await expect(page.getByLabel('Nombre del borrador')).toHaveValue('Factura en preparación');
  expect((await (await page.request.get(`/api/v1/sales/invoices/drafts/${cancelDraft.id}`)).json()).status).toBe(2);
  expect((await (await page.request.get(`/api/v1/products?search=${product.sku}`)).json())[0].stockOnHand).toBe(8);


});

for (const split of [false, true]) {
test(`facturación registra y recupera un cobro inicial ${split ? 'dividido' : 'único'} sin duplicar recibos`, async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const suffix = randomUUID().slice(0, 8);
  const customerResponse = await page.request.post('/api/v1/customers', { data: {
    firstName: `Cobro ${suffix}`, lastName: 'Inicial', email: `initial-${suffix}@example.test`, phone: '8095553344',
  } });
  expect(customerResponse.status()).toBe(201);
  const customer = await customerResponse.json();
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const registerResponse = await page.request.post('/api/v1/pos/registers', { data: {
    code: `CI${suffix}`, name: `Cobro inicial ${suffix}`, warehouseId: registers[0].warehouseId,
  } });
  expect(registerResponse.status()).toBe(201);
  const register = await registerResponse.json();
  const productResponse = await page.request.post('/api/v1/products', { data: {
    sku: `CI-${suffix}`, name: `Artículo cobro ${suffix}`, category: 'Pruebas', unitPrice: 100,
    stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0.18, initialWarehouseId: register.warehouseId,
  } });
  expect(productResponse.status()).toBe(201);
  const product = await productResponse.json();
  const method = (await (await page.request.get('/api/v1/pos/client/payment-options')).json()).find(item => item.code === 'transfer');
  expect(method).toBeTruthy();
  const card = split ? (await (await page.request.get('/api/v1/pos/client/payment-options')).json()).find(item => item.code === 'card') : null;
  if (split) expect(card).toBeTruthy();
  await page.addInitScript(() => {
    const set = Storage.prototype.setItem;
    Storage.prototype.setItem = function(key, value) {
      if (key.startsWith('ojunny:invoice-submission:v1:')) window.__invoiceSubmission = { key, value };
      return set.call(this, key, value);
    };
  });
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/sales/invoices/new'); await interactive;
  await page.getByLabel('Punto de facturación').selectOption(register.code);
  await page.locator('#invoice-customer-search').fill(customer.email);
  await expect(page.locator('#invoice-customer-search').locator('..').locator('..').getByRole('status')).toContainText('1 clientes');
  await page.getByRole('combobox', { name: 'Cliente', exact: true }).selectOption(customer.id);
  await page.locator('#invoice-product-search').fill(product.sku);
  await expect(page.locator('#invoice-product-search').locator('..').locator('..').getByRole('status')).toContainText('1 productos');
  await page.getByRole('combobox', { name: 'Artículo', exact: true }).selectOption(product.id);
  await page.getByLabel('Cantidad', { exact: true }).fill('2');
  await page.getByRole('button', { name: 'Agregar artículo' }).click();
  await page.getByRole('button', { name: 'Revisar factura' }).click();
  await page.getByLabel('Registrar cobro inicial').check();
  await page.getByLabel('Importe del cobro').fill('80');
  await page.getByLabel('Medio del cobro').selectOption(method.id);
  await page.getByLabel('Referencia del cobro').fill(`TR-${suffix}`);
  if (split) {
    await page.getByRole('button', { name: 'Agregar otro medio', exact: true }).click();
    await page.getByLabel('Importe adicional', { exact: true }).fill('20');
    await page.getByRole('combobox', { name: 'Medio adicional', exact: true }).selectOption(method.id);
    await page.getByRole('button', { name: 'Emitir factura', exact: true }).click();
    await expect(page.getByRole('alert')).toContainText('Cada medio de cobro y su clave deben aparecer una sola vez.');
    await expect(page.getByRole('complementary', { name: 'Resumen de facturación' })).toContainText('RD$236.00');
    expect(await page.evaluate(() => window.__invoiceSubmission ?? null)).toBeNull();
    await page.getByRole('combobox', { name: 'Medio adicional', exact: true }).selectOption(card.id);
    await page.getByLabel('Referencia adicional', { exact: true }).fill(`CARD-${suffix}`);
  }
  await page.getByRole('button', { name: 'Emitir factura', exact: true }).click();
  const result = page.getByRole('region', { name: 'Factura emitida' });
  // Wait for atomic posting to finish before asserting its monetary result.
  await result.waitFor({ state: 'visible', timeout: 30_000 });
  await expect(result).toContainText(split ? 'RD$136.00' : 'RD$156.00');
  await expect(result).toContainText(split ? 'Abonos registrados: RD$100.00' : 'Abonos registrados: RD$80.00');
  const saved = await page.evaluate(() => window.__invoiceSubmission);
  await expect.poll(() => page.evaluate(key => localStorage.getItem(key), saved.key)).toBeNull();
  const command = JSON.parse(saved.value).request;
  const first = await page.request.post('/api/v1/sales/invoices/', { data: command });
  expect(first.status()).toBe(200);
  const invoice = await first.json();
  expect(invoice.receiptHistory).toHaveLength(split ? 2 : 1);
  await page.evaluate(({ key, value }) => localStorage.setItem(key, value), saved);
  const recovery = waitForInteractiveRender(page);
  await page.reload(); await recovery;
  await expect(page.getByLabel('Registrar cobro inicial')).toBeChecked();
  await expect(page.getByLabel('Importe del cobro')).toHaveValue('80');
  if (split) {
    await expect(page.getByLabel('Importe adicional', { exact: true })).toHaveValue('20');
    await expect(page.getByRole('combobox', { name: 'Medio adicional', exact: true })).toHaveValue(card.id);
  }
  await page.getByRole('button', { name: 'Reintentar emisión' }).click();
  await result.waitFor({ state: 'visible', timeout: 30_000 });
  await expect(page.getByRole('region', { name: 'Factura emitida' })).toContainText(invoice.number);
  const replay = await (await page.request.post('/api/v1/sales/invoices/', { data: command })).json();
  expect(replay.id).toBe(invoice.id);
  expect(replay.receiptHistory).toHaveLength(split ? 2 : 1);
  expect(replay.balanceDue).toBe(split ? 136 : 156);
  const changed = await page.request.post('/api/v1/sales/invoices/', { data: { ...command,
    ...(split ? { initialReceipts: command.initialReceipts.map((item, index) => index === 0 ? { ...item, amount: 81 } : item) }
      : { initialReceipt: { ...command.initialReceipt, amount: 81 } }),
  } });
  expect(changed.status()).toBe(400);
  await page.getByRole('link', { name: 'Ver e imprimir factura' }).click();
  await expect(page.getByRole('region', { name: 'Abonos registrados' })).toContainText('RD$80.00');
  if (split) await expect(page.getByRole('region', { name: 'Abonos registrados' })).toContainText('RD$20.00');
  expect((await (await page.request.get(`/api/v1/products?search=${product.sku}`)).json())[0].stockOnHand).toBe(8);
});
}

test('precio manual conserva motivo, referencia, borrador y recuperación sin doble emisión', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const suffix = randomUUID().slice(0, 8);
  const customers = await page.request.post('/api/v1/customers', { data: {
    firstName: `Factura ${suffix}`, lastName: 'Administrativa', email: `invoice-${suffix}@example.test`, phone: '8095553344',
  } });
  expect(customers.status()).toBe(201);
  const customer = await customers.json();
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const registerResponse = await page.request.post('/api/v1/pos/registers', { data: {
    code: `FA${suffix}`, name: `Facturación ${suffix}`, warehouseId: registers[0].warehouseId,
  } });
  expect(registerResponse.status()).toBe(201);
  const register = await registerResponse.json();
  const productResponse = await page.request.post('/api/v1/products', { data: {
    sku: `FA-${suffix}`, name: `Artículo factura ${suffix}`, category: 'Pruebas', unitPrice: 100,
    stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0.18, initialWarehouseId: register.warehouseId,
  } });
  expect(productResponse.status()).toBe(201);
  const product = await productResponse.json();
  await page.addInitScript(() => {
    const set = Storage.prototype.setItem;
    Storage.prototype.setItem = function(key, value) {
      if (key.startsWith('ojunny:invoice-submission:v1:')) window.__invoiceSubmission = { key, value };
      return set.call(this, key, value);
    };
  });
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/sales/invoices/new'); await interactive;
  await page.getByLabel('Punto de facturación').selectOption(register.code);
  await page.locator('#invoice-customer-search').fill(customer.email);
  await expect(page.locator('#invoice-customer-search').locator('..').locator('..').getByRole('status')).toContainText('1 clientes');
  await page.getByRole('combobox', { name: 'Cliente', exact: true }).selectOption(customer.id);
  await page.locator('#invoice-product-search').fill(product.sku);
  await expect(page.locator('#invoice-product-search').locator('..').locator('..').getByRole('status')).toContainText('1 productos');
  await page.getByRole('combobox', { name: 'Artículo', exact: true }).selectOption(product.id);
  await page.getByLabel('Cantidad', { exact: true }).fill('2');
  await page.getByRole('button', { name: 'Agregar artículo' }).click();
  const draftTitle = `Borrador factura ${suffix}`;
  await page.getByRole('button', { name: 'Usar precio manual', exact: true }).click();
  // Apply both real change events without waiting for an intermediate Blazor render.
  // A stale immutable line snapshot must not discard the second edit.
  const priceField = await page.getByLabel(`Precio manual de ${product.name}`, { exact: true }).elementHandle();
  const reasonField = await page.getByLabel('Motivo del precio').elementHandle();
  await page.evaluate(([price, reason]) => {
    price.value = '90';
    reason.value = 'Acuerdo de precio autorizado';
    price.dispatchEvent(new Event('change', { bubbles: true }));
    reason.dispatchEvent(new Event('change', { bubbles: true }));
  }, [priceField, reasonField]);
  await page.getByLabel('Nombre del borrador').fill(draftTitle);
  await page.getByRole('button', { name: 'Guardar borrador', exact: true }).click();
  await expect(page.getByText('Borrador guardado en la empresa.')).toBeVisible();
  const draftResponse = await page.request.get('/api/v1/sales/invoices/drafts');
  const draft = (await draftResponse.json()).items.find(item => item.title === draftTitle);
  expect(draft).toBeTruthy();
  const draftReload = waitForInteractiveRender(page);
  await page.reload(); await draftReload;
  const drafts = page.getByRole('region', { name: 'Borradores de facturación' });
  await drafts.locator('div.rounded-xl').filter({ hasText: draftTitle }).getByRole('button', { name: 'Abrir borrador' }).click();
  await expect(page.getByText('Borrador recuperado. Guarda cualquier cambio antes de emitir.')).toBeVisible();
  await expect(page.getByLabel(`Precio manual de ${product.name}`, { exact: true })).toHaveValue('90');
  await expect(page.getByLabel('Motivo del precio')).toHaveValue('Acuerdo de precio autorizado');
  await page.getByLabel('Nombre del borrador').fill(`${draftTitle} revisado`);
  await page.getByRole('button', { name: 'Guardar borrador', exact: true }).click();
  await expect(page.getByText('Borrador guardado en la empresa.')).toBeVisible();
  const revisedDraft = await (await page.request.get(`/api/v1/sales/invoices/drafts/${draft.id}`)).json();
  expect(revisedDraft.revision).toBe(1);
  expect(revisedDraft.title).toBe(`${draftTitle} revisado`);

  await expect(page.getByRole('combobox', { name: 'Cliente', exact: true })).toHaveValue(customer.id);
  await page.getByRole('button', { name: 'Revisar factura' }).click();
  const review = page.getByRole('complementary', { name: 'Resumen de facturación' });
  await expect(review).toContainText('RD$212.40');
  await expect(page.getByRole('region', { name: 'Detalle revisado' })).toContainText('Precio manual');
  await expect(page.getByRole('region', { name: 'Detalle revisado' })).toContainText('Acuerdo de precio autorizado');
  await expect(page.getByRole('region', { name: 'Detalle revisado' })).toContainText(product.name);
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: 'artifacts/invoice-mobile-review.png', fullPage: true });
  await page.getByRole('button', { name: 'Emitir factura', exact: true }).click();
  const result = page.getByRole('region', { name: 'Factura emitida' });
  await expect(result).toBeVisible();
  const heading = await result.getByRole('heading').innerText();
  const saved = await page.evaluate(() => window.__invoiceSubmission);
  expect(saved?.key).toBeTruthy();
  const command = JSON.parse(saved.value).request;
  const issued = await (await page.request.get('/api/v1/sales?limit=100')).json();
  const invoice = issued.find(item => item.number === heading.replace('Factura ', '').replace(' emitida', ''));
  expect(invoice.origin).toBe(1);
  const emittedDraft = await (await page.request.get(`/api/v1/sales/invoices/drafts/${draft.id}`)).json();
  expect(emittedDraft.status).toBe(1);
  expect(emittedDraft.issuedSaleId).toBe(invoice.id);
  expect(invoice.balanceDue).toBe(212.4);
  const cash = await page.request.get(`/api/v1/cash/session?registerCode=${register.code}`);
  expect(await cash.text()).toMatch(/^(null)?$/);
  // Simulate a response lost after the server committed: the exact saved command is still pending.
  await expect.poll(() => page.evaluate(key => localStorage.getItem(key), saved.key)).toBeNull();
  await page.evaluate(({ key, value }) => localStorage.setItem(key, value), saved);
  const recovery = waitForInteractiveRender(page);
  await page.reload(); await recovery;
  await expect(page.getByText('Hay una emisión pendiente de confirmar.', { exact: false })).toBeVisible();
  await page.getByRole('button', { name: 'Reintentar emisión' }).click();
  await expect(page.getByRole('region', { name: 'Factura emitida' }).getByRole('heading')).toHaveText(heading);
  const replay = await page.request.post('/api/v1/sales/invoices/', { data: command });
  expect(replay.status()).toBe(200);
  expect((await replay.json()).id).toBe(invoice.id);
  const tampered = await page.request.post('/api/v1/sales/invoices/', { data: { ...command, invoice: { ...command.invoice, manualPrices: command.invoice.manualPrices.map(p => ({...p, reason: 'Otro motivo'})) } } });
  expect([400,409]).toContain(tampered.status());
  const catalog = await (await page.request.get(`/api/v1/products?search=${product.sku}`)).json();
  expect(catalog[0].stockOnHand).toBe(8);
  expect(await page.evaluate(key => localStorage.getItem(key), saved.key)).toBeNull();
  await page.getByRole('link', { name: 'Ver e imprimir factura' }).click();
  await expect(page.locator('#invoice-print-document')).toContainText(product.name);
  await expect(page.locator('#invoice-print-document')).toContainText('RD$212.40');
  await expect(page.locator('#invoice-print-document')).toContainText('Precio manual');
  await expect(page.locator('#invoice-print-document')).not.toContainText('Acuerdo de precio autorizado');
  await page.evaluate(() => { window.print = () => {}; });
  await page.getByRole('button', { name: 'Imprimir / guardar PDF' }).click();
  const pdf = (await page.pdf({ preferCSSPageSize: true })).toString('latin1');
  const box = pdf.match(/\/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]/);
  expect(Number(box[1])).toBeCloseTo(595.28, 0);
  expect(Number(box[2])).toBeCloseTo(841.89, 0);
  const cancelTitle = `Descartar ${suffix}`;
  const cancelResponse = await page.request.post('/api/v1/sales/invoices/drafts', { data: { title: cancelTitle, invoice: command.invoice } });
  expect(cancelResponse.status()).toBe(201);
  const cancelDraft = await cancelResponse.json();
  const cancelInteractive = waitForInteractiveRender(page);
  await page.goto('/app/sales/invoices/new'); await cancelInteractive;
  const cancelRow = page.getByRole('region', { name: 'Borradores de facturación' }).locator('div.rounded-xl').filter({ hasText: cancelTitle });
  await cancelRow.getByRole('button', { name: 'Abrir borrador' }).click();
  await expect(page.getByLabel('Nombre del borrador')).toHaveValue(cancelTitle);
  await cancelRow.getByRole('button', { name: 'Cancelar borrador' }).click();
  const cancelDialog = page.getByRole('dialog', { name: 'Cancelar borrador' });
  await cancelDialog.getByRole('button', { name: 'Volver', exact: true }).click();
  expect((await (await page.request.get(`/api/v1/sales/invoices/drafts/${cancelDraft.id}`)).json()).status).toBe(0);
  await cancelRow.getByRole('button', { name: 'Cancelar borrador' }).click();
  await cancelDialog.getByRole('button', { name: 'Confirmar cancelación' }).click();
  await expect(page.getByText('Borrador cancelado. Su historial se conserva.')).toBeVisible();
  await expect(cancelRow).toHaveCount(0);
  await page.getByLabel('Estado del borrador').selectOption('Cancelled');
  await expect(cancelRow).toContainText('Cancelado');
  await expect(cancelRow.getByRole('button', { name: 'Cancelar borrador' })).toHaveCount(0);

  await expect(page.getByLabel('Nombre del borrador')).toHaveValue('Factura en preparación');
  expect((await (await page.request.get(`/api/v1/sales/invoices/drafts/${cancelDraft.id}`)).json()).status).toBe(2);
  expect((await (await page.request.get(`/api/v1/products?search=${product.sku}`)).json())[0].stockOnHand).toBe(8);


});

test('CRM reprograma tareas, conserva cambios y protege el historial completado', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const suffix = randomUUID().slice(0, 8);
  const customerResponse = await page.request.post('/api/v1/customers', { data: {
    firstName: `Agenda ${suffix}`, lastName: 'Prueba', email: `agenda-${suffix}@example.test`, phone: '8095551234',
  } });
  expect(customerResponse.status()).toBe(201);
  const customerId = (await customerResponse.json()).id;
  const subject = `Reprogramar ${suffix}`;
  const response = await page.request.post('/api/v1/crm/activities', { data: {
    customerId, kind: 4, subject, details: 'Primera llamada', dueAtUtc: null,
  } });
  expect(response.status()).toBe(201);
  const original = await response.json();
  const interactive = waitForInteractiveRender(page);
  await page.goto(`/app/crm?customerId=${customerId}`);
  await interactive;
  const card = page.locator('article').filter({ has: page.getByText(subject, { exact: true }) });
  await card.getByRole('button', { name: 'Editar tarea' }).click();
  const form = page.locator('.modal-card');
  await expect(form.getByRole('heading', { name: 'Editar tarea' })).toBeVisible();
  await form.getByLabel('Asunto', { exact: true }).fill(`${subject} actualizada`);
  await form.getByLabel('Detalles').fill('Visitar al cliente');
  await form.getByLabel('Fecha de vencimiento').fill('2026-12-20');
  await form.getByLabel('Asignar a').selectOption({ index: 1 });
  await form.getByRole('button', { name: 'Guardar cambios' }).click();
  await expect(page.getByText('Tarea actualizada')).toBeVisible();
  const updatedCard = page.locator('article').filter({ has: page.getByText(`${subject} actualizada`, { exact: true }) });
  await expect(updatedCard).toContainText('Visitar al cliente');
  await expect(updatedCard).toContainText('20/12/2026');
  const stale = await page.request.put(`/api/v1/crm/activities/${original.id}/task`, { data: {
    subject: 'Cambio obsoleto', details: null, dueAtUtc: null, assignedToUserId: null,
    expectedVersion: original.editVersion,
  } });
  expect(stale.status()).toBe(409);
  await updatedCard.getByRole('button', { name: 'Completar' }).click();
  await expect(page.getByText('Tarea completada')).toBeVisible();
  await expect(updatedCard.getByRole('button', { name: 'Editar tarea' })).toHaveCount(0);
  const reloadInteractive = waitForInteractiveRender(page);
  await page.reload(); await reloadInteractive;
  await expect(updatedCard).toContainText('Visitar al cliente');
  await expect(updatedCard.getByRole('button', { name: 'Editar tarea' })).toHaveCount(0);
});

test('segmentos CRM pagina todos sus clientes y la API respeta el desplazamiento', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const runId = randomUUID();
  const createdCustomers = [];
  let createdSegment;

  try {
    for (let index = 0; index < 26; index++) {
      const response = await page.request.post('/api/v1/customers', { data: {
        firstName: `Audiencia ${String(index).padStart(2, '0')}`,
        lastName: runId.slice(0, 8),
        email: `segment-${runId}-${index}@ojunny.test`,
        phone: `829555${String(index).padStart(4, '0')}`,
        company: 'Prueba E2E de segmentación',
      } });
      expect(response.status()).toBe(201);
      createdCustomers.push(await response.json());
    }

    const interactive = waitForInteractiveRender(page);
    await page.goto('/app/crm/segments');
    await interactive;
    await page.getByRole('button', { name: 'Nuevo segmento' }).click();
    const segmentName = `Audiencia paginada ${runId}`;
    await page.getByLabel('Nombre del segmento').fill(segmentName);
    await page.getByRole('button', { name: 'Guardar segmento' }).click();
    const pagination = page.getByRole('navigation', { name: 'Paginación de clientes del segmento' });
    await expect(pagination).toContainText(/Mostrando 1–25 de \d+ clientes/);
    const firstPageSummary = await pagination.innerText();
    const totalCustomers = Number(firstPageSummary.match(/de (\d+) clientes/)?.[1]);
    const totalPages = Math.ceil(totalCustomers / 25);
    expect(totalCustomers).toBeGreaterThan(25);
    await expect(pagination).toContainText(`Página 1 de ${totalPages}`);

    const segmentsResponse = await page.request.get('/api/v1/crm/segments/');
    expect(segmentsResponse.status()).toBe(200);
    const savedSegment = (await segmentsResponse.json()).find(item => item.name === segmentName);
    expect(savedSegment).toBeTruthy();
    createdSegment = savedSegment;

    await pagination.getByRole('button', { name: 'Siguiente' }).click();
    await expect(pagination).toContainText(/Mostrando 26–\d+ de \d+ clientes/);
    await expect(pagination).toContainText(`Página 2 de ${totalPages}`);

    const apiPage = await page.request.get(`/api/v1/crm/segments/${savedSegment.id}/customers?offset=25&limit=25`);
    expect(apiPage.status()).toBe(200);
    const pageResult = await apiPage.json();
    expect(pageResult.offset).toBe(25);
    expect(pageResult.limit).toBe(25);
    expect(pageResult.customers).toHaveLength(Math.min(25, totalCustomers - 25));
    expect(pageResult.isTruncated).toBe(50 < totalCustomers);
    await expect(page.getByRole('table').getByRole('row')).toHaveCount(pageResult.customers.length + 1);

    await pagination.getByRole('button', { name: 'Anterior' }).click();
    await expect(pagination).toContainText(`Página 1 de ${totalPages}`);
    await expect(page.getByRole('table').getByRole('row')).toHaveCount(26);
  } finally {
    if (createdSegment) await page.request.delete(`/api/v1/crm/segments/${createdSegment.id}?expectedRevision=${createdSegment.revision}`).catch(() => {});
    for (const customer of createdCustomers)
      await page.request.delete(`/api/v1/customers/${customer.id}?expectedRevision=${customer.revision}`).catch(() => {});
  }
});

test('POS busca cualquier cliente y conserva la selección al cambiar de página', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const runId = randomUUID();
  const createdCustomers = [];

  try {
    for (let index = 0; index < 26; index++) {
      const response = await page.request.post('/api/v1/customers', { data: {
        firstName: `Cliente POS ${String(index).padStart(2, '0')}`,
        lastName: runId.slice(0, 8),
        email: `pos-search-${runId}-${index}@ojunny.test`,
        phone: `829556${String(index).padStart(4, '0')}`,
        company: 'Prueba E2E de búsqueda POS',
      } });
      expect(response.status()).toBe(201);
      createdCustomers.push(await response.json());
    }

    await page.goto('/app/pos');
    await waitForPosClient(page);
    const search = page.getByLabel('Buscar cliente');
    const selection = page.locator('#pos-customer-selection');
    const targetCustomer = createdCustomers.at(-1);
    const targetName = `Cliente POS 25 ${runId.slice(0, 8)}`;

    await search.fill(targetName);
    await expect(selection.locator('option', { hasText: targetName })).toHaveCount(1);
    await selection.selectOption(targetCustomer.id);
    await expect(selection).toHaveValue(targetCustomer.id);

    await search.fill('');
    await expect(selection).toHaveValue(targetCustomer.id);
    const nextPage = page.getByRole('button', { name: 'Siguiente' });
    await expect(nextPage).toBeEnabled();
    await nextPage.click();
    await expect(selection).toHaveValue(targetCustomer.id);
  } finally {
    for (const customer of createdCustomers)
      await page.request.delete(`/api/v1/customers/${customer.id}?expectedRevision=${customer.revision}`).catch(() => {});
  }
});

test('diseñador no imprime ni exporta ventas bajo un tipo sin fuente', async ({ page }) => {
  await page.addInitScript(() => { window.print = () => {}; });
  await signIn(page);
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/reports/designer');
  await interactive;

  const type = page.getByLabel('Tipo de documento');
  const paper = page.locator('.report-designer-page');
  await type.selectOption('Reporte de ventas');
  await page.locator('[data-report-component]').filter({ hasText: 'Gráfico' }).click();
  await expect(paper).toContainText('Ventas netas por día');
  const period = /Ventas del (\d{2}\/\d{2}\/\d{4}) al (\d{2}\/\d{2}\/\d{4})/;
  await expect(paper).toContainText(period);
  const [, first, last] = period.exec(await paper.innerText());
  const utcDay = day => Date.parse(day.split('/').reverse().join('-') + 'T00:00:00Z');
  expect((utcDay(last) - utcDay(first)) / 86400000).toBe(29);
  const downloading = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Exportar ventas CSV', exact: true }).click();
  const sales = await downloading;
  const csv = await require('node:fs/promises').readFile(await sales.path(), 'utf8');
  expect(csv).toMatch(/^\uFEFF?Fecha,Total/);
  await expect(page.getByRole('button', { name: 'Imprimir', exact: true })).toBeEnabled();

  for (const unsupported of ['Factura de servicios', 'Cotización comercial', 'Estado de resultados',
    'Inventario general', 'Recibo de pago']) {
    await type.selectOption(unsupported);
    await expect(page.getByText(/No tiene una fuente de datos para imprimir ni exportar/)).toBeVisible();
    await expect(page.getByRole('button', { name: 'Imprimir', exact: true })).toBeDisabled();
    await expect(page.getByRole('button', { name: 'Exportar CSV', exact: true })).toBeDisabled();
    await expect(paper).not.toContainText('Ventas netas por día');
    await expect(paper).not.toContainText('SUBTOTAL');
  }

  await type.selectOption('Factura de venta');
  await expect(page.getByRole('button', { name: 'Exportar CSV', exact: true })).toBeDisabled();
  await expect(paper).not.toContainText('Ventas netas por día');
});

test('diseñador permite mover controles y elegir rollo POS de 58 mm', async ({ page }) => {
  await signIn(page);
  await page.goto('/app/reports/designer');
  await expect(page.getByRole('heading', { name: 'Diseñador de documentos' })).toBeVisible();
  await expect.poll(() => page.evaluate(() => window.ojunnyReportDesigner?.pointerDragStates.size ?? 0)).toBe(1);
  await page.locator('[data-report-component]').filter({ hasText: 'Texto' }).click();
  await page.locator('[data-report-component]').filter({ hasText: 'Texto' }).click();
  const controls = page.locator('.report-designer-element');
  await expect(controls).toHaveCount(3);
  const dragHandle = controls.nth(0).locator('[data-designer-drag-handle]');
  await dragHandle.scrollIntoViewIfNeeded();
  const handleBox = await dragHandle.boundingBox();
  const targetBox = await controls.nth(2).boundingBox();
  await page.mouse.move(handleBox.x + handleBox.width / 2, handleBox.y + handleBox.height / 2);
  await page.mouse.down();
  await expect.poll(() => page.evaluate(() => window.ojunnyReportDesigner.pointerDragStates.get('report-designer-elements')?.active?.id ?? null)).not.toBeNull();
  await page.mouse.move(targetBox.x + 40, targetBox.y + 20, { steps: 8 });
  await expect.poll(() => controls.nth(0).evaluate(element => element.style.translate)).not.toBe('');
  await page.mouse.up();
  await expect.poll(() => controls.nth(0).evaluate(element => getComputedStyle(element).gridRowStart)).toBe('3');

  const resizeHandle = controls.nth(0).locator('[data-designer-resize-handle]');
  const resizeBox = await resizeHandle.boundingBox();
  const canvasBox = await page.locator('#report-designer-elements').boundingBox();
  await page.mouse.move(resizeBox.x + resizeBox.width / 2, resizeBox.y + resizeBox.height / 2);
  await page.mouse.down();
  await expect.poll(() => page.evaluate(() => window.ojunnyReportDesigner.pointerDragStates.get('report-designer-elements')?.active?.mode ?? null)).toBe('resize');
  await page.mouse.move(canvasBox.x + canvasBox.width - 4, resizeBox.y + resizeBox.height / 2, { steps: 8 });
  await page.mouse.up();
  await page.getByRole('navigation', { name: 'Propiedades' }).getByRole('button', { name: 'Diseño' }).click();
  await expect(page.getByLabel('Ancho del elemento (%)')).toHaveValue('100');

  await page.getByRole('navigation', { name: 'Herramientas del diseñador' }).getByRole('button', { name: 'Capas' }).click();
  await page.locator('[data-report-layer]').filter({ hasText: 'Gracias por su compra.' }).click();
  await page.getByLabel('Columna (1–12)').fill('4');
  await page.getByLabel('Fila', { exact: true }).fill('5');
  await page.getByLabel('Fila', { exact: true }).press('Tab');
  await page.getByLabel('Alto (filas)').evaluate(element => {
    element.value = '3';
    element.dispatchEvent(new Event('input', { bubbles: true }));
    element.dispatchEvent(new Event('change', { bubbles: true }));
  });
  await expect(controls.nth(0)).toHaveAttribute('style', /grid-column:4 \/ span/);
  await expect(controls.nth(0)).toHaveAttribute('style', /grid-row:5 \/ span 3/);

  await page.getByRole('navigation', { name: 'Propiedades' }).getByRole('button', { name: 'Página', exact: true }).click();
  const pageProperties = page.getByRole('region', { name: 'Configuración de página' });
  await pageProperties.getByLabel('Tamaño de papel').selectOption('Térmico 58 mm');
  await expect(page.locator('.report-designer-page')).toHaveAttribute('style', /--paper-width:58mm/);
});

test('la plantilla aplicada desde el diseñador controla el recibo real del POS', async ({ page }) => {
  test.setTimeout(120_000);
  await page.addInitScript(() => { window.print = () => {}; });
  await signIn(page);
  const designerInteractive = waitForInteractiveRender(page);
  await page.goto('/app/reports/designer');
  await designerInteractive;
  await page.getByLabel('Nombre del diseño').fill(`Recibo POS E2E ${randomUUID().slice(0, 8)}`);
  const designerTools = page.getByRole('navigation', { name: 'Herramientas del diseñador' });
  await designerTools.getByRole('button', { name: 'Campos' }).click();
  const saleDetailsField = page.locator('[data-report-field]').filter({ hasText: 'Detalle de artículos POS' });
  await expect(saleDetailsField).toBeVisible();
  await saleDetailsField.click();
  await page.getByRole('navigation', { name: 'Propiedades' }).getByRole('button', { name: 'Página', exact: true }).click();
  const pageProperties = page.getByRole('region', { name: 'Configuración de página' });
  const applyReceipt = pageProperties.getByRole('checkbox', { name: 'Usar en el recibo del POS', exact: true });
  await expect(applyReceipt).toBeDisabled();
  await pageProperties.getByLabel('Tamaño de papel').selectOption('Térmico 58 mm');
  await expect(applyReceipt).toBeEnabled();
  await applyReceipt.check();
  await page.getByRole('button', { name: 'Guardar diseño' }).click();
  await expect(page.getByText('Plantilla guardada y aplicada al recibo del POS.')).toBeVisible();
  const savedTemplateId = await page.getByLabel('Plantilla guardada').inputValue();
  expect(savedTemplateId).toBeTruthy();

  try {
    await ensureCashClosed(page);
    await ensureCashOpen(page);
    await page.goto('/app/pos');
    await waitForPosClient(page);
    await page.getByRole('button', { name: /Café de origen · 250 g/ }).click();
    await page.locator('#pos-checkout').click();
    const openingDialog = page.getByRole('dialog', { name: 'Abre el turno para cobrar' });
    if (await openingDialog.isVisible().catch(() => false)) {
      await openingDialog.getByLabel('Efectivo inicial').fill('1000');
      await openingDialog.getByRole('button', { name: 'Abrir turno y cobrar' }).click();
    }
    await expect(page).toHaveURL(/\/app\/receipts\/[^?]+\?print=true$/);
    const receipt = page.locator('article.receipt-paper');
    await expect(receipt).toHaveClass(/receipt-custom-layout/);
    await expect(receipt).toContainText('Café de origen · 250 g');
    await expect(receipt).toContainText('N.º DE VENTA');
    await expect(receipt).toHaveAttribute('style', /--receipt-width:58mm/);

    const designerPreview = waitForInteractiveRender(page);
    await page.goto('/app/reports/designer');
    await designerPreview;
    await page.getByLabel('Plantilla guardada').selectOption(savedTemplateId);
    const previewPage = page.locator('.report-designer-page');
    await expect(previewPage).toContainText('Café de origen · 250 g');
    await expect(previewPage).not.toContainText('V-000123');
  } finally {
    const cleanupReady = waitForInteractiveRender(page);
    await page.goto('/app/reports/designer');
    await cleanupReady;
    await page.getByLabel('Plantilla guardada').selectOption(savedTemplateId);
    await page.getByRole('navigation', { name: 'Propiedades' }).getByRole('button', { name: 'Página', exact: true }).click();
    const checkbox = page.getByRole('region', { name: 'Configuración de página' }).getByRole('checkbox', { name: 'Usar en el recibo del POS', exact: true });
    await expect(checkbox).toBeChecked();
    await checkbox.uncheck();
    await page.getByRole('button', { name: 'Guardar diseño', exact: true }).click();
    await expect(page.getByText('Diseño guardado para esta empresa.', { exact: false })).toBeVisible();
  }
});

test('POS cliente recupera un cobro confirmado cuya respuesta se perdió sin duplicar la venta', async ({ page }) => {
  test.setTimeout(120_000);
  await page.addInitScript(() => {
    window.__ojunnySySPrintCalls = 0;
    window.print = () => { window.__ojunnySySPrintCalls++; };
  });
  await signIn(page);
  await ensureCashClosed(page);
  await ensureCashOpen(page);

  let checkoutAttempts = 0;
  let firstIdempotencyKey;
  let firstSaleId;
  let resolveFirstAttemptLost;
  const firstAttemptLost = new Promise(resolve => { resolveFirstAttemptLost = resolve; });
  await page.route('**/api/v1/pos/checkout', async route => {
    checkoutAttempts++;
    const request = route.request().postDataJSON();
    const response = await route.fetch();
    const responseBody = await response.body();
    const sale = JSON.parse(responseBody.toString('utf8'));
    if (checkoutAttempts === 1) {
      firstIdempotencyKey = request.idempotencyKey;
      firstSaleId = sale.id;
      await route.abort('failed');
      resolveFirstAttemptLost();
      return;
    }
    expect(request.idempotencyKey).toBe(firstIdempotencyKey);
    expect(sale.id).toBe(firstSaleId);
    await route.fulfill({ status: response.status(), headers: response.headers(), body: responseBody });
  });

  await page.goto('/app/pos');
  const product = page.getByRole('button', { name: /Café de origen · 250 g/ });
  await expect(product).toBeVisible({ timeout: 60_000 });
  await product.click();
  await page.locator('#pos-checkout').click();
  await firstAttemptLost;
  await expect(page.getByRole('alert').filter({ hasText: 'Resultado del cobro pendiente' })).toBeVisible();
  expect(firstSaleId).toBeTruthy();

  await page.reload();
  await expect(page).toHaveURL(/\/app\/receipts\/[^?]+\?print=true$/, { timeout: 60_000 });
  await expect(page.getByRole('heading', { name: 'Comprobante de venta' })).toBeVisible();
  await expect(page.locator('article.receipt-paper')).toContainText('N.º DE VENTA');
  await expect.poll(() => page.evaluate(() => window.__ojunnySySPrintCalls)).toBe(1);
  expect(checkoutAttempts).toBe(2);
});

test('POS cliente conserva el borrador al perder la red y valida el catálogo al reconectar', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  await ensureCashClosed(page);
  await ensureCashOpen(page);

  await page.goto('/app/pos');
  await expect(page.getByRole('button', { name: 'Buscar', exact: true })).toBeVisible({ timeout: 60_000 });
  await page.locator('button.pos-product-action').filter({ hasText: 'Café de origen · 250 g' }).click();
  await expect(page.getByText(/Borrador cifrado guardado en este dispositivo/)).toBeVisible();

  await page.context().setOffline(true);
  await expect(page.getByText('Sin conexión', { exact: true })).toBeVisible();
  await expect(page.getByText(/Borrador cifrado guardado en este dispositivo/)).toBeVisible();
  await expect(page.getByText(/catálogo cifrado guardado en este dispositivo/i)).toBeVisible();
  await page.getByLabel('Buscar productos').fill('Café de origen');
  await page.getByRole('button', { name: 'Buscar', exact: true }).click();
  await expect(page.locator('button.pos-product-action').filter({ hasText: 'Café de origen · 250 g' })).toBeVisible();
  await page.getByLabel('Buscar productos').fill('ARTICULO-SIN-CACHE');
  await page.getByRole('button', { name: 'Buscar', exact: true }).click();
  await expect(page.getByText('No encontramos productos disponibles para esta terminal.')).toBeVisible();
  await page.getByLabel('Buscar productos').fill('Café de origen');
  await page.getByRole('button', { name: 'Buscar', exact: true }).click();
  await expect(page.locator('button.pos-product-action').filter({ hasText: 'Café de origen · 250 g' })).toBeVisible();

  await page.context().setOffline(false);
  await expect(page.getByText('Conectado', { exact: true })).toBeVisible({ timeout: 60_000 });
  await expect(page.getByRole('status').filter({ hasText: /Conexión restablecida · revisa el borrador/ })).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('button.pos-product-action').filter({ hasText: 'Café de origen · 250 g' })).toContainText('1 en la venta');
});

test('el historial conserva, busca y filtra la venta con devolución', async ({ page }) => {
  await signIn(page);
  await page.goto('/app/sales');

  const row = page.locator('table tbody tr').filter({ hasText: 'Consumidor final' }).filter({ hasText: 'Con devolución' }).first();
  await expect(row).toBeVisible();
  await expect(row).toContainText('Con devolución');
  await page.locator('#sales-search').fill('Consumidor final');
  await expect(row).toBeVisible();
  await page.getByLabel('Filtrar por estado').selectOption('Completed');
  await expect(row).toBeVisible();
  await page.getByLabel('Filtrar por estado').selectOption('Voided');
  await expect(page.getByText('No hay ventas para estos filtros')).toBeVisible();
  await page.getByRole('button', { name: 'Limpiar filtros' }).click();
  await expect(row).toBeVisible();
});

test('venta a crédito crea cartera y el cobro la liquida con recibo', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);

  await page.getByRole('button', { name: /Café de origen · 250 g/ }).click();
  await page.getByRole('combobox', { name: 'Cliente', exact: true }).selectOption({ label: 'Carlos Méndez' });
  await page.getByLabel('Forma de venta').selectOption({ label: 'A crédito' });
  await expect(page.getByLabel('Forma de venta')).toHaveValue('True');
  await expect(page.getByLabel('Vencimiento')).toBeVisible();
  await page.getByLabel('Vencimiento').fill(new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date(Date.now() + 7 * 86_400_000)));
  await expect(page.locator('#pos-checkout')).toBeEnabled();
  const receiptNavigation = page.waitForURL(/\/app\/receipts\/[^?]+\?print=true$/, { timeout: 60_000 });
  await page.locator('#pos-checkout').click();
  await receiptNavigation;
  const saleId = page.url().match(/\/app\/receipts\/([^?]+)/)[1];
  const issuedSale = await (await page.request.get(`/api/v1/sales/${saleId}/receipt`)).json();
  await expect(page.locator('article.receipt-paper')).toContainText('N.º DE VENTA');
  await expect(page.locator('article.receipt-paper')).toContainText('RD$566.40');
  await expect(page.getByText('Saldo por cobrar:')).toContainText('RD$566.40');

  await navigateMenu(page, 'Cuentas por cobrar', /\/app\/receivables$/);
  const receivable = page.locator('table tbody tr').filter({ hasText: 'Carlos Méndez' });
  await expect(receivable).toBeVisible();
  await expect(receivable).toContainText('RD$566.40');
  await receivable.getByLabel('Medio de cobro').selectOption({ label: 'Transferencia' });
  await receivable.getByRole('button', { name: 'Abonar' }).click();
  await expect(page.getByText(/Abono registrado para .* Saldo actualizado\./)).toBeVisible();
  await expect(page.locator('table tbody tr').filter({ hasText: issuedSale.number })).toHaveCount(0, { timeout: 20_000 });
});

test('compras conecta solicitud, aprobación, recepción, factura y pago', async ({ page, request: anonymousRequest }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const suffix = randomUUID().slice(0, 8);
  const supplierName = `Proveedor E2E de extremo a extremo ${suffix}`;
  const invoiceNumber = `E2E-FACTURA-${suffix}`;
  const justification = `Reposición validada por la prueba E2E ${suffix}`;

  await navigateMenu(page, 'Proveedores', /\/app\/suppliers$/);
  await page.getByRole('button', { name: /Nuevo proveedor/ }).click();
  const supplierDialog = page.getByRole('dialog', { name: 'Nuevo proveedor' });
  await expect(supplierDialog).toBeVisible();
  await supplierDialog.getByLabel('Nombre comercial').fill(supplierName);
  await supplierDialog.getByRole('button', { name: 'Guardar proveedor' }).click();
  await expect(page.getByRole('status')).toContainText('Proveedor creado y disponible para compras');
  await page.getByPlaceholder('Buscar por nombre, RNC, correo o teléfono…').fill(supplierName);
  await page.getByRole('button', { name: 'Consultar ficha de ' + supplierName }).click();
  const supplierFicha = page.getByRole('region', { name: supplierName });
  await expect(supplierFicha).toBeVisible();
  await expect(supplierFicha).toContainText('Activo');
  await supplierFicha.getByRole('button', { name: 'Editar ficha' }).click();
  const supplierEdit = page.getByRole('dialog', { name: 'Editar proveedor' });
  await expect(supplierEdit.getByLabel('Nombre comercial')).toHaveValue(supplierName);
  await supplierEdit.getByLabel('Notas').fill('Ficha de compra E2E ' + suffix);
  await supplierEdit.getByRole('button', { name: 'Guardar proveedor' }).click();
  await expect(supplierFicha).toContainText('Ficha de compra E2E ' + suffix);
  await supplierFicha.getByRole('button', { name: 'Cerrar ficha' }).click();
  await expect(supplierFicha).toBeHidden();

  await navigateMenu(page, 'Solicitudes de compra', /\/app\/purchase-requests$/);
  const product = page.getByRole('combobox', { name: 'Producto' });
  await product.selectOption({ label: 'Café de origen · 250 g · CAF-001' });
  const kardexProductId = await product.inputValue();
  await page.getByLabel('Cantidad').fill('2');
  await page.getByLabel('Costo estimado').fill('240');
  await page.getByRole('button', { name: 'Agregar', exact: true }).click();
  await page.getByLabel('Justificación Opcional').fill(justification);
  await page.getByRole('button', { name: 'Guardar borrador' }).click();
  const request = page.locator('table tbody tr').filter({ hasText: justification });
  await expect(request).toBeVisible();
  await request.getByRole('button', { name: 'Enviar' }).click();
  await expect(request).toContainText('Pendiente');
  await request.getByRole('button', { name: 'Aprobar' }).click();
  await expect(request).toContainText('Aprobada');
  await request.getByRole('button', { name: 'Crear orden' }).click();
  const conversion = page.getByRole('dialog', { name: /Convertir .* en orden/ });
  const supplier = conversion.getByRole('combobox', { name: 'Proveedor' });
  await expect(supplier).toBeEnabled();
  await supplier.selectOption({ label: supplierName });
  await expect(conversion.getByRole('button', { name: 'Crear orden de compra' })).toBeEnabled();
  await conversion.getByRole('button', { name: 'Crear orden de compra' }).click();
  await expect(page.getByText(/convertida en orden de compra/)).toBeVisible();

  await navigateMenu(page, 'Órdenes de compra', /\/app\/purchases$/);
  const order = page.locator('table tbody tr').filter({ hasText: supplierName });
  await expect(order).toContainText('Café de origen');
  const kardexOrderNumber = await order.locator('td').first().locator('strong').innerText();
  const printedPage = page.waitForEvent('popup');
  await order.getByRole('link', { name: 'Imprimir orden' }).click();
  const document = await printedPage;
  await expect(document.getByRole('heading', { name: 'Orden de compra', exact: true })).toBeVisible();
  await expect(document.locator('article')).toContainText(supplierName);
  await expect(document.locator('article')).toContainText('Café de origen');
  await document.close();
  await order.getByRole('button', { name: 'Recibir' }).click();
  await expect(page.getByText(/Recepción guardada y existencias actualizadas/)).toBeVisible();
  await expect(order).toContainText('2/2');
  await expect(order).toContainText('Recibida');

  await navigateMenu(page, 'Facturas de proveedores', /\/app\/purchase-invoices$/);
  const invoiceOrder = page.getByRole('combobox', { name: 'Orden recibida' });
  await expect(invoiceOrder).toBeEnabled();
  const invoiceOrderOption = invoiceOrder.locator('option').filter({ hasText: supplierName });
  const invoiceOrderId = await invoiceOrderOption.getAttribute('value');
  await invoiceOrder.selectOption(invoiceOrderId);
  await expect(invoiceOrder).toHaveValue(invoiceOrderId);
  await expect(page.getByText('CANTIDADES RECIBIDAS AÚN NO FACTURADAS')).toBeVisible();
  await page.getByLabel('Facturar').fill('2');
  await page.getByLabel('Número de factura del proveedor').fill(invoiceNumber);
  const registerInvoice = page.getByRole('button', { name: 'Registrar factura' });
  await expect(registerInvoice).toBeEnabled();
  await registerInvoice.click();
  await expect(page.getByText(`Factura ${invoiceNumber} conciliada por RD$ 566.40.`)).toBeVisible();

  await navigateMenu(page, 'Cuentas por pagar', /\/app\/payables$/);
  const payable = page.locator('table tbody tr').filter({ hasText: invoiceNumber });
  await expect(payable).toBeVisible();
  await payable.getByRole('button', { name: 'Registrar pago' }).click();
  const payment = page.getByRole('dialog', { name: 'Registrar pago' });
  await payment.getByLabel('Referencia Opcional').fill('E2E-TRANSFERENCIA');
  await payment.getByRole('button', { name: 'Confirmar pago' }).click();
  await expect(page.getByText(`Pago aplicado a la factura ${invoiceNumber}.`)).toBeVisible();
  await expect(payable).toHaveCount(0);

  // Validate both new read-only reports against the real records just persisted.
  const statementReady = waitForInteractiveRender(page);
  await page.goto('/app/reports/supplier-statement');
  await statementReady;
  const supplierFilters = page.getByRole('region', { name: 'Filtros del estado de proveedor' });
  await supplierFilters.getByPlaceholder('Buscar por nombre o RNC').fill(supplierName);
  await supplierFilters.getByRole('button', { name: 'Buscar', exact: true }).click();
  const supplierSelect = supplierFilters.getByRole('combobox');
  await expect(supplierSelect.locator('option').filter({ hasText: supplierName })).toHaveCount(1);
  await supplierSelect.selectOption({ label: supplierName });
  await supplierFilters.getByRole('button', { name: 'Generar estado' }).click();
  const statementRows = page.locator('table tbody tr');
  await expect(statementRows.filter({ hasText: invoiceNumber }).first()).toContainText('566.40');
  await expect(statementRows.filter({ hasText: 'E2E-TRANSFERENCIA' })).toContainText('566.40');
  const closing = page.getByRole('region', { name: 'Resumen del proveedor' }).locator('article').filter({ hasText: 'SALDO AL CORTE' });
  await expect(closing).toContainText('0.00');
  const statementExport = page.getByRole('link', { name: /Descargar CSV/ });
  const appliedStatementUrl = await statementExport.getAttribute('href');
  await expect(statementExport).toBeVisible();
  await supplierFilters.getByLabel('Desde').fill('2000-01-01');
  await expect(statementExport).toHaveAttribute('href', appliedStatementUrl);
  const statementCsv = await page.request.get(appliedStatementUrl);
  expect(statementCsv.ok()).toBe(true);
  expect(await statementCsv.text()).toContain(invoiceNumber);

  const kardexReady = waitForInteractiveRender(page);
  await page.goto('/app/inventory/kardex');
  await kardexReady;
  const kardexFilters = page.getByRole('region', { name: 'Filtros del Kardex' });
  const kardexProduct = kardexFilters.getByLabel('Producto');
  await expect(kardexProduct.locator('option[value="' + kardexProductId + '"]')).toHaveCount(1);
  await kardexProduct.selectOption(kardexProductId);
  await kardexFilters.getByRole('button', { name: 'Consultar', exact: true }).click();
  const receipt = page.locator('table tbody tr').filter({ hasText: kardexOrderNumber });
  await expect(receipt).toContainText('Recepción de compra');
  await expect(receipt.locator('td').nth(3)).toHaveText('2');
  await expect(receipt.locator('td').nth(5)).toHaveText(/^[0-9]+/);
  await expect(receipt.locator('td').nth(6)).toHaveText(/240[.,]0000/);
  await expect(receipt.locator('td').nth(8)).toHaveText(/480[.,]00/);
  await expect(receipt.locator('td').nth(9)).toHaveText('Con evidencia');
  await expect(page.getByRole('region', { name: 'Cobertura de valoración' })).toBeVisible();
  const kardexExport = page.getByRole('link', { name: /Exportar página/ });
  const appliedKardexUrl = await kardexExport.getAttribute('href');
  await kardexFilters.getByLabel('Desde').fill('2000-01-01');
  await expect(kardexExport).toHaveAttribute('href', appliedKardexUrl);
  const kardexCsv = await page.request.get(appliedKardexUrl);
  expect(kardexCsv.ok()).toBe(true);
  expect(await kardexCsv.text()).toContain(kardexOrderNumber);
  const csvBody = await kardexCsv.text();
  expect(csvBody).toContain('Costo unitario histórico');
  const csvReceipt = csvBody.split(/\r?\n/).find(line => line.includes(kardexOrderNumber));
  expect(csvReceipt).toContain(',240,2,480,Con evidencia,');
  // `request` has a separate unauthenticated cookie jar from page.request.
  for (const url of [appliedStatementUrl, appliedKardexUrl]) {
    const unauthorized = await anonymousRequest.get(url, { maxRedirects: 0 });
    expect([302, 401, 403]).toContain(unauthorized.status());
  }
});

test('payroll itemized manual adjustments preview once and persist by period', async ({ page }) => {
  await signIn(page);
  const suffix = randomUUID().slice(0, 8);
  const employeeName = `Persona nómina ${suffix}`;
  const employeeCode = `PAY-${suffix.toUpperCase()}`;
  const payrollInteractive = waitForInteractiveRender(page);
  await page.goto('/app/hr/payroll');
  await payrollInteractive;
  await expect(page.getByRole('heading', { name: 'Nómina', exact: true })).toBeVisible();
  const employeeDetails = page.locator('details').filter({ has: page.locator('summary', { hasText: 'Nuevo empleado' }) });
  if (!(await employeeDetails.evaluate(element => element.open))) {
    await employeeDetails.locator('summary').click();
  }
  await expect(employeeDetails.getByLabel('Código', { exact: true })).toBeVisible();

  await employeeDetails.getByLabel('Código', { exact: true }).fill(employeeCode);
  await page.getByLabel('Nombre completo', { exact: true }).fill(employeeName);
  await page.getByLabel('Tarifa diaria', { exact: true }).fill('100');
  await page.getByRole('button', { name: 'Guardar empleado' }).click();
  await expect(page.getByText('Empleado registrado.')).toBeVisible();

  const employeeSelect = page.locator('#payroll-employee');
  await expect(employeeSelect).toBeVisible();
  await expect(employeeSelect.locator('option').filter({ hasText: employeeCode })).toHaveCount(1);
  await employeeSelect.selectOption({ label: `${employeeCode} · ${employeeName}` });
  const dates = page.locator('input[type="date"]');
  await dates.nth(0).fill('2026-12-01');
  await dates.nth(1).fill('2026-12-01');
  await page.getByLabel('Días trabajados').fill('1');
  await page.getByLabel('Bonificación general manual (legado)').fill('25');
  await page.getByLabel('Deducción general manual (legado)').fill('20');

  const conceptSection = page.getByRole('region', { name: 'Conceptos manuales adicionales' });
  await conceptSection.getByRole('button', { name: 'Añadir concepto' }).click();
  const firstLine = conceptSection.locator('div.grid').nth(0);
  await firstLine.getByLabel('Tipo').selectOption('Earning');
  await firstLine.getByLabel('Descripción').fill('Turno extra');
  await firstLine.getByLabel('Importe').fill('10');
  await conceptSection.getByRole('button', { name: 'Añadir concepto' }).click();
  const secondLine = conceptSection.locator('div.grid').nth(1);
  await secondLine.getByLabel('Tipo').selectOption('Deduction');
  await secondLine.getByLabel('Descripción').fill('Anticipo manual');
  await secondLine.getByLabel('Importe').fill('5');

  const preview = page.getByRole('region', { name: 'Vista previa del cálculo' });
  await expect(preview).toContainText('Bruto: RD$135.00');
  await expect(preview).toContainText('Deducciones totales: RD$25.00');
  await expect(preview).toContainText('Neto estimado: RD$110.00');
  await page.getByRole('button', { name: 'Calcular período' }).click();
  await expect(page.getByText('Cálculo preparado para revisión.')).toBeVisible();

  const period = page.locator('article').filter({ hasText: employeeName });
  await expect(period).toContainText('Turno extra');
  await expect(period).toContainText('Anticipo manual');
  await expect(period).toContainText('Neto RD$110.00');
  await period.getByRole('button', { name: 'Corregir cálculo' }).click();
  await expect(employeeSelect).toBeDisabled();
  await page.getByLabel('Bonificación general manual (legado)').fill('30');
  await expect(preview).toContainText('Neto estimado: RD$115.00');
  await page.getByRole('button', { name: 'Guardar corrección' }).click();
  await expect(period).toContainText('Neto RD$115.00');
  await expect(period).toHaveCount(1);
  await period.getByRole('button', { name: 'Confirmar revisión' }).click();
  await expect(page.getByText('Revisión registrada.')).toBeVisible();
  await expect(period).toContainText('Revisada');

  await period.getByRole('button', { name: 'Contabilizar nómina' }).click();
  await expect(page.getByText('Asiento registrado sin desembolso.')).toBeVisible();
  await expect(period).toContainText('Contabilizada');
  await expect(period.getByRole('link', { name: 'Ver asiento' })).toBeVisible();
  await period.getByText('Recibo interno de devengo').click();
  await expect(period).toContainText('Pendiente de pago');
  await expect(period).toContainText('Este documento no acredita pago.');
});

async function signIn(page) {
  await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app\/pos$/);
  await waitForPosClient(page);
}

async function waitForPosClient(page) {
  // POS usa WebAssembly sin prerender. El circuito del HeadOutlet no indica que la caja esté lista.
  await expect(page.locator('#pos-search')).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('#pos-search')).toBeEnabled();
}

test('una plantilla del diseñador resuelve datos reales en la orden de compra imprimible', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const { product, register } = await createIsolatedPosProduct(page, 'ORD');
  const suffix = randomUUID().slice(0, 8);
  const supplierResponse = await page.request.post('/api/v1/suppliers', { data: {
    name: `Proveedor diseño ${suffix}`, email: `proveedor-${suffix}@example.test`, phone: '8095550140',
  } });
  expect(supplierResponse.status()).toBe(201);
  const supplier = await supplierResponse.json();
  const orderResponse = await page.request.post('/api/v1/purchases', { data: {
    supplierId: supplier.id, reference: `Diseño ${suffix}`, warehouseId: register.warehouseId,
    lines: [{ productId: product.id, quantity: 2, unitCost: 25, taxRate: 0.18 }],
  } });
  expect(orderResponse.status()).toBe(201);
  const order = await orderResponse.json();
  const designerInteractive = waitForInteractiveRender(page);
  await page.goto('/app/reports/designer');
  await designerInteractive;
  const name = `Compra personalizada ${randomUUID().slice(0, 8)}`;
  await page.getByRole('combobox', { name: /Tipo de documento/ }).selectOption('Orden de compra');
  await page.getByLabel('Nombre del diseño').fill(name);
  await page.getByRole('button', { name: 'Configurar página', exact: true }).click();
  const pageProperties = page.getByRole('region', { name: 'Configuración de página' });
  await expect(pageProperties.getByRole('checkbox', { name: 'Usar en el recibo del POS', exact: true })).toHaveCount(0);
  await pageProperties.getByLabel('Tamaño de papel').selectOption('Carta');
  await pageProperties.getByLabel('Orientación').selectOption('Horizontal');
  await page.getByRole('navigation', { name: 'Propiedades' }).getByRole('button', { name: 'Diseño', exact: true }).click();
  await page.locator('[data-report-component]').filter({ hasText: 'Texto' }).click();
  await page.getByLabel('Contenido', { exact: true }).fill('ORDEN PERSONALIZADA {{compra.numero}} · {{compra.proveedor}}');
  await page.getByRole('button', { name: 'Guardar diseño', exact: true }).click();
  await expect(page.getByText('Diseño guardado para esta empresa.', { exact: false })).toBeVisible();
  const printInteractive = waitForInteractiveRender(page);
  await page.goto(`/app/purchases/${order.id}/print`);
  await printInteractive;
  await page.getByLabel('Plantilla de impresión').selectOption({ label: name });
  await expect(page.getByRole('region', { name: 'Contenido de la plantilla' })).toContainText(`ORDEN PERSONALIZADA ${order.number}`);
  await expect(page.locator('article')).toContainText(order.supplierName);
  await expect(page.locator('article')).toContainText(order.lines[0].productName);
  const downloading = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Exportar compra CSV', exact: true }).click();
  const download = await downloading;
  const csv = await require('node:fs/promises').readFile(await download.path(), 'utf8');
  expect(csv).toContain(order.number);
  expect(csv).toContain('Costo unitario,Subtotal,Tasa impuesto,Impuesto,Total línea');
  expect(csv).toContain(order.lines[0].sku);
  await page.evaluate(() => { window.print = () => {}; });
  await page.getByRole('button', { name: 'Imprimir / guardar PDF' }).click();
  await expect(page.locator('#ojunnysy-receipt-page-size')).toBeAttached();
  const pdf = await page.pdf({ preferCSSPageSize: true });
  const mediaBox = pdf.toString('latin1').match(/\/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]/);
  expect(mediaBox).not.toBeNull();
  expect(Number(mediaBox[1])).toBeCloseTo(792, 0);
  expect(Number(mediaBox[2])).toBeCloseTo(612, 0);
  const templateId = await page.getByLabel('Plantilla de impresión').inputValue();
  for (const width of [58, 80]) {
    const editing = waitForInteractiveRender(page);
    await page.goto('/app/reports/designer');
    await editing;
    await page.getByRole('combobox', { name: /Plantilla guardada/ }).selectOption(templateId);
    await expect(page.getByLabel('Nombre del diseño')).toHaveValue(name);
    await page.getByRole('button', { name: 'Configurar página', exact: true }).click();
    await page.getByRole('region', { name: 'Configuración de página' }).getByLabel('Tamaño de papel').selectOption(`Térmico ${width} mm`);
    await page.getByRole('button', { name: 'Guardar diseño', exact: true }).click();
    await expect(page.getByText('Diseño guardado para esta empresa.', { exact: false })).toBeVisible();
    const printing = waitForInteractiveRender(page);
    await page.goto(`/app/purchases/${order.id}/print`);
    await printing;
    await page.getByLabel('Plantilla de impresión').selectOption(templateId);
    await page.evaluate(() => { window.print = () => {}; });
    await page.getByRole('button', { name: 'Imprimir / guardar PDF' }).click();
    await expect(page.locator('#ojunnysy-receipt-page-size')).toBeAttached();
    const article = page.locator('#purchase-print-document[data-paper="roll"]');
    await expect(article.locator('.purchase-roll-lines > div')).toHaveCount(order.lines.length);
    await expect(article).toContainText(order.lines[0].productName);
    expect(await article.evaluate(el => el.scrollWidth <= el.clientWidth + 1)).toBeTruthy();
    const roll = (await page.pdf({ preferCSSPageSize: true })).toString('latin1');
    const box = roll.match(/\/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]/);
    expect(Number(box[1])).toBeCloseTo(width * 72 / 25.4, 0);
    expect((roll.match(/\/Type\s*\/Page\b/g) || []).length).toBe(1);
  }
});

test('embudo CRM pagina oportunidades sin cambiar sus indicadores globales', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const customers = await (await page.request.get('/api/v1/customers')).json();
  for (let index = 0; index < 26; index++) {
    const created = await page.request.post('/api/v1/crm/opportunities', { data: {
      customerId: customers[0].id, title: `Negocio paginado ${randomUUID()}`, expectedValue: 100,
    } });
    expect(created.ok()).toBe(true);
  }
  const first = await (await page.request.get('/api/v1/crm/opportunities/page?page=1')).json();
  const second = await (await page.request.get('/api/v1/crm/opportunities/page?page=2')).json();
  expect(first.totalCount).toBeGreaterThanOrEqual(26);
  expect(first.openValue).toBe(second.openValue);
  expect(first.openCount).toBe(second.openCount);
  expect(first.items.some(item => second.items.some(other => item.id === other.id))).toBe(false);
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/crm');
  await interactive;
  const paging = page.getByRole('navigation', { name: 'Paginación de oportunidades CRM' });
  await paging.getByRole('button', { name: 'Siguiente' }).click();
  await expect(paging).toContainText('página 2');
});

test('seguimiento CRM permite consultar páginas posteriores con filtros de cliente', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const customers = await (await page.request.get('/api/v1/customers')).json();
  const customerId = customers[0].id;
  for (let index = 0; index < 26; index++) {
    const response = await page.request.post('/api/v1/crm/activities', { data: {
      customerId, kind: 4, subject: `Seguimiento paginado ${randomUUID()}`, details: null,
    } });
    expect(response.ok()).toBe(true);
  }
  const first = await (await page.request.get(`/api/v1/crm/activities/page?customerId=${customerId}&page=1`)).json();
  const second = await (await page.request.get(`/api/v1/crm/activities/page?customerId=${customerId}&page=2`)).json();
  expect(first.totalCount).toBeGreaterThanOrEqual(26);
  expect(first.items).toHaveLength(25);
  expect(first.items.some(item => second.items.some(other => item.id === other.id))).toBe(false);
  const interactive = waitForInteractiveRender(page);
  await page.goto(`/app/crm?customerId=${customerId}`);
  await interactive;
  const paging = page.getByRole('navigation', { name: 'Paginación del seguimiento CRM' });
  await paging.getByRole('button', { name: 'Siguiente' }).click();
  await expect(paging).toContainText('página 2');
  await paging.getByRole('button', { name: 'Anterior' }).click();
  await expect(paging).toContainText('página 1');
});

test('POS deja el catálogo visible al entrar y se ajusta al móvil sin desbordamiento', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 768 });
  await signIn(page);
  await page.getByLabel('Buscar productos').fill('CAF-001');
  await page.getByRole('button', { name: 'Buscar', exact: true }).click();
  const product = page.getByRole('button', { name: /Café de origen · 250 g/ });
  await expect(product).toBeVisible();
  await product.click({ timeout: 15_000 });
  await expect(page.locator('#pos-checkout')).toBeEnabled();
  await page.getByLabel('Forma de venta').scrollIntoViewIfNeeded();
  await expect(page.getByLabel('Forma de venta')).toBeInViewport();
  await expect(page.locator('#pos-checkout')).toBeInViewport();
  await page.setViewportSize({ width: 390, height: 844 });
  await expect(product).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  await page.getByRole('button', { name: 'Ver venta', exact: true }).click();
  const orderPanel = page.getByRole('complementary', { name: 'Venta actual' });
  await expect(orderPanel).toBeVisible();
  await expect(orderPanel.locator('#pos-checkout')).toBeInViewport();
  await orderPanel.getByRole('button', { name: 'Cerrar panel de venta', exact: true }).click();
  await page.getByRole('button', { name: 'Impresión rápida', exact: true }).click();
  await expect(page.getByRole('dialog', { name: 'Impresión rápida' })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

test('impresión rápida del POS guarda el ancho y textos sin cambiar la identidad de empresa', async ({ page }) => {
  await signIn(page);
  const settingsUrl = '/api/v1/pos/client/business-settings';
  const previous = await (await page.request.get(settingsUrl)).json();
  try {
    await page.getByRole('button', { name: 'Impresión rápida', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'Impresión rápida' });
    await dialog.getByLabel('Ancho del papel').selectOption('58');
    await dialog.getByLabel('Mensaje al pie').fill('Gracias · impresión POS E2E');
    await dialog.getByRole('button', { name: 'Guardar opciones' }).click();
    await expect(dialog.getByRole('status').filter({ hasText: 'Opciones guardadas' })).toContainText('Opciones guardadas para los próximos recibos.');
    await dialog.getByRole('button', { name: 'Cerrar impresión rápida' }).click();
    await page.getByRole('button', { name: 'Impresión rápida', exact: true }).click();
    await expect(dialog.getByLabel('Ancho del papel')).toHaveValue('58');
    await expect(dialog.getByLabel('Mensaje al pie')).toHaveValue('Gracias · impresión POS E2E');
    const saved = await (await page.request.get(settingsUrl)).json();
    expect(saved.currencyCode).toBe(previous.currencyCode);
    expect(saved.legalName).toBe(previous.legalName);
    expect(saved.defaultTaxRate).toBe(previous.defaultTaxRate);
    expect(saved.receiptFontFamily).toBe(previous.receiptFontFamily);
  } finally {
    const response = await page.request.post('/api/v1/pos/client/receipt-settings', { data: {
      paperWidthMm: previous.receiptPaperWidthMm, design: previous.receiptDesign,
      header: previous.receiptHeader, footer: previous.receiptFooter,
    } });
    expect(response.ok()).toBe(true);
  }
});

test('POS emite B02 desde un rango disponible y lo conserva en el recibo', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/settings/fiscal-sequences');
  await interactive;
  const first = 20_000_000 + Math.floor(Math.random() * 60_000_000);
  await page.getByLabel('Tipo de NCF').selectOption('B02');
  await page.getByLabel('Primer secuencial').fill(String(first));
  await page.getByLabel('Último secuencial').fill(String(first + 5));
  await page.getByLabel('Válido hasta').fill('2030-12-31');
  await page.getByRole('button', { name: 'Registrar rango autorizado' }).click();
  await expect(page.getByRole('status')).toContainText(/registrad/i);
  const ncfReady = page.waitForResponse(response => new URL(response.url()).pathname === '/api/v1/pos/client/ncf-types');
  await page.goto('/app/pos');
  const ncfResponse = await ncfReady;
  expect(ncfResponse.ok()).toBe(true);
  expect(await ncfResponse.json()).toContain('B02');
  const type = page.getByRole('combobox', { name: /Comprobante de venta/ });
  await expect(type.locator('option[value="B02"]')).toHaveCount(1);
  await type.selectOption('B02');
  await page.getByRole('button', { name: /Café de origen · 250 g/ }).click();
  const checkout = page.waitForRequest(request => request.url().endsWith('/api/v1/pos/checkout') && request.method() === 'POST');
  await page.locator('#pos-checkout').click();
  const opening = page.getByRole('dialog', { name: 'Abre el turno para cobrar' });
  if (await opening.isVisible()) await opening.getByRole('button', { name: 'Abrir turno y cobrar' }).click();
  expect((await checkout).postDataJSON().fiscalNcfType).toBe('B02');
  await expect(page).toHaveURL(/\/app\/receipts\//);
  await expect(page.locator('article.receipt-paper')).toContainText(/B02\d{8}/);
});

async function navigateMenu(page, linkName, expectedUrl) {
  const managementLinks = ['Proveedores', 'Solicitudes de compra', 'Órdenes de compra', 'Facturas de proveedores', 'Empresa'];
  const accountingLinks = ['Cuentas por pagar'];
  const module = managementLinks.includes(linkName) ? 'Gestión comercial'
    : accountingLinks.includes(linkName) ? 'Contabilidad' : 'Ventas y caja';
  const nav = page.getByRole('navigation', { name: 'Navegación principal' });
  let link = nav.getByRole('link', { name: new RegExp(linkName) });
  if (await link.count() === 0) {
    await selectModule(page, module);
    link = nav.getByRole('link', { name: new RegExp(linkName), includeHidden: true });
  }
  const sectionName = ({
    'Cuentas por cobrar': 'Cobros y anticipos',
    'Cuentas por pagar': 'Pagos a proveedores',
    'Proveedores': 'Compras',
    'Solicitudes de compra': 'Compras',
    'Órdenes de compra': 'Compras',
    'Facturas de proveedores': 'Compras',
    'Empresa': 'Administración de empresa',
  })[linkName];
  if (sectionName) {
    const summary = nav.locator('summary').filter({ hasText: sectionName }).first();
    if (await summary.count() && !(await link.isVisible().catch(() => false)))
      await summary.click();
  }
  link = nav.getByRole('link', { name: new RegExp(linkName) });
  await expect(link).toBeVisible();
  const href = await link.getAttribute('href');
  const interactive = waitForInteractiveRender(page);
  await page.goto(href);
  await expect(page).toHaveURL(expectedUrl);
  await interactive;
}

async function selectModule(page, moduleName) {
  const moduleMenu = page.getByRole('navigation', { name: 'Cambiar de módulo' });
  if (!(await moduleMenu.isVisible().catch(() => false))) {
    await page.getByRole('button', { name: 'Módulos' }).click();
  }
  const moduleLink = moduleMenu.getByRole('link', { name: new RegExp(moduleName) });
  const destination = new URL(await moduleLink.getAttribute('href'), page.url()).href;
  // POS is a WASM route: navigation data arrives asynchronously after the URL.
  const navigationReady = new URL(destination).pathname === '/app/pos' && page.url() !== destination
    ? page.waitForResponse(response => new URL(response.url()).pathname === '/api/v1/pos/client/navigation') : null;
  await moduleLink.click();
  await expect(page).toHaveURL(destination);
  if (navigationReady) expect((await navigationReady).ok()).toBe(true);
  await expect(moduleMenu).toBeHidden();
  // The mobile navigation is initially collapsed on a new route. Wait for
  // the destination module before deciding whether its menu needs opening.
  const navigation = page.locator('#primary-navigation');
  await expect(navigation).toContainText(moduleName.toUpperCase());
  const toggle = page.locator('label[for="primary-navigation-toggle"]');
  if (await toggle.isVisible() && !(await navigation.isVisible()))
    await toggle.click();
  await expect(navigation).toBeVisible();
  await expect(navigation).toContainText(moduleName.toUpperCase());
}

function waitForInteractiveRender(page) {
  return new Promise((resolve, reject) => {
    const timeout = setTimeout(() => finish(new Error('Blazor no completó el render interactivo.')), 15_000);
    const onWebSocket = socket => {
      if (!socket.url().includes('/_blazor')) return;
      socket.on('framereceived', frame => {
        if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
      });
    };
    const finish = error => {
      clearTimeout(timeout);
      page.off('websocket', onWebSocket);
      if (error) reject(error);
      else resolve();
    };
    page.on('websocket', onWebSocket);
  });
}


test('anticipos de clientes abre su formulario y cartera', async ({ page }) => {
  await signIn(page);
  await page.goto('/app/customer-advances');
  await expect(page.getByRole('heading', { name: 'Anticipos de clientes' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Registrar anticipo' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Aplicar a una cuenta de crédito' })).toBeVisible();
  await expect(page.getByText('No hay anticipos pendientes')).toBeVisible();
});

test('configuración fiscal guarda provincia y municipio DGII y los conserva al volver', async ({ page }) => {
  await signIn(page);
  await navigateMenu(page, 'Empresa', /\/app\/settings$/);

  const province = page.getByLabel('Provincia fiscal');
  const municipality = page.getByLabel('Municipio fiscal');
  await expect(municipality).toBeDisabled();
  await province.selectOption({ label: 'DISTRITO NACIONAL' });
  await expect(municipality).toBeEnabled();
  await municipality.selectOption({ label: 'MUNICIPIO SANTO DOMINGO DE GUZMÁN' });
  await page.getByRole('button', { name: 'Guardar configuración' }).click();
  await expect(page.getByText('La configuración se guardó correctamente.')).toBeVisible();

  await page.reload();
  await expect(page.getByLabel('Provincia fiscal')).toHaveValue('010000');
  await expect(page.getByLabel('Municipio fiscal')).toHaveValue('010100');
});

test('cotización imprimible mantiene su diseño con utilidades Tailwind y abre sin el menú del sistema', async ({ page }) => {
  await signIn(page);
  const quotesPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/sales/quotes');
  await quotesPageInteractive;

  const quoteForm = page.locator('section.panel').first();
  const lookups = quoteForm.locator('select');
  await expect(lookups.nth(0)).toContainText('Carlos Méndez');
  const customerValue = await lookups.nth(0).locator('option').filter({ hasText: 'Carlos Méndez' }).getAttribute('value');
  await lookups.nth(0).selectOption(customerValue);
  await expect(lookups.nth(0)).toHaveValue(customerValue);
  await expect(lookups.nth(1)).toContainText(/Café de origen/);
  const productValue = await lookups.nth(1).locator('option').filter({ hasText: 'Café de origen' }).first().getAttribute('value');
  await lookups.nth(1).selectOption(productValue);
  await expect(lookups.nth(0)).toHaveValue(customerValue);
  await page.getByRole('button', { name: 'Agregar línea' }).click();
  await page.getByRole('button', { name: 'Guardar borrador' }).click();
  await expect(page.getByRole('status').filter({ hasText: /Borrador .* guardado/ })).toBeVisible();

  const quoteRow = page.locator('table tbody tr').filter({ hasText: 'Carlos Méndez' }).first();
  const popupPromise = page.waitForEvent('popup');
  await quoteRow.getByRole('link', { name: 'Ver / imprimir' }).click();
  const printPage = await popupPromise;
  await expect(printPage.locator('article.quote-printable')).toContainText('Oferta comercial');
  await expect(printPage.locator('article.quote-printable')).toContainText('Café de origen');
  await expect(printPage.getByText('Vista para cliente')).toBeVisible();
});

test('panel Mi empresa reorganiza pasos y métricas en móvil sin desbordamiento horizontal', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page);
  await page.goto('/app/workspace');

  await expect(page.getByRole('heading', { name: 'Prepara tu espacio' })).toBeVisible();
  await expect(page.getByRole('progressbar')).toHaveAttribute('aria-valuemax', '4');
  await expect(page.getByText('PERSONAS CON ACCESO')).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

test('resumen del negocio conserva sus métricas y accesos en móvil sin desbordamiento', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page);
  await page.goto('/app');

  await expect(page.getByRole('heading', { name: 'Ventas recientes' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Accesos rápidos' })).toBeVisible();
  await expect(page.getByRole('link', { name: /Registrar una venta/ })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

test('terminal POS guarda su formato de impresión y se adapta al móvil', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page);
  const terminalPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/pos/registers');
  await terminalPageInteractive;

  const terminalRow = page.getByRole('row').filter({ hasText: 'MAIN' });
  await expect(terminalRow).toBeVisible();
  await terminalRow.getByRole('button', { name: 'Configurar' }).click();
  await page.getByLabel('Ancho de papel').selectOption('80');
  await page.getByLabel('Diseño').selectOption('minimal');
  await page.getByLabel('Interlineado compacto').selectOption('true');
  await page.getByRole('button', { name: 'Guardar configuración' }).click();
  await expect(page.getByText('Terminal actualizado.')).toBeVisible();

  await terminalRow.getByRole('button', { name: 'Configurar' }).click();
  await expect(page.getByLabel('Ancho de papel')).toHaveValue('80');
  await expect(page.getByLabel('Diseño')).toHaveValue('minimal');
  await expect(page.getByLabel('Interlineado compacto')).toHaveValue('true');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

test('usuarios permite crear roles con permisos y asignar varios roles por persona', async ({ page }) => {
  await signIn(page);
  const usersPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/users');
  await usersPageInteractive;
  const memberEmail = `operador-${randomUUID()}@example.test`;
  const roleName = `Auditor E2E ${Date.now()}`;
  await page.getByRole('button', { name: /Crear rol/ }).click();
  await page.getByLabel('Nombre del rol').fill(roleName);
  const reportsPermission = page.locator('label').filter({ has: page.getByText('Reportes', { exact: true }) });
  await reportsPermission.getByRole('checkbox').check();
  await page.getByRole('button', { name: 'Guardar rol' }).click();
  await expect(page.getByRole('status')).toContainText('Rol guardado.');
  const customRole = page.locator('li').filter({ hasText: roleName });
  await expect(customRole).toContainText('1 permiso');

  await page.getByRole('button', { name: /Agregar usuario/ }).click();
  await page.getByLabel('Nombre completo').fill('Operador con roles E2E');
  await page.getByLabel('Correo electrónico').fill(memberEmail);
  const inviteRole = page.locator('label').filter({ has: page.getByText(roleName, { exact: true }) });
  await inviteRole.getByRole('checkbox').check();
  const cashierRole = page.locator('label').filter({ has: page.getByText('Cajero', { exact: true }) });
  await cashierRole.getByRole('checkbox').check();
  await page.getByRole('button', { name: 'Enviar invitación' }).click();
  const invitationHeading = process.env.OJUNNYSYS_E2E_SMTP_HOST ? 'Invitación enviada' : 'La invitación está pendiente';
  await expect(page.getByRole('heading', { name: invitationHeading })).toBeVisible();
  await page.getByRole('button', { name: 'Entendido' }).click();

  const member = page.getByRole('row').filter({ hasText: memberEmail });
  await expect(member).toContainText(roleName);
  await expect(member).toContainText('Cajero');
  await member.getByRole('button', { name: 'Asignar roles' }).click();
  await expect(page.getByRole('heading', { name: 'Roles de Operador con roles E2E' })).toBeVisible();
  await expect(page.locator('label').filter({ has: page.getByText(roleName, { exact: true }) }).getByRole('checkbox')).toBeChecked();
  await expect(page.locator('label').filter({ has: page.getByText('Cajero', { exact: true }) }).getByRole('checkbox')).toBeChecked();
  await page.locator('label').filter({ has: page.getByText('Gerente', { exact: true }) }).getByRole('checkbox').uncheck();
  await page.getByRole('button', { name: 'Guardar roles' }).click();
  await expect(page.getByRole('status')).toContainText('Roles actualizados.');
  await expect(member).toContainText(roleName);
  await expect(member).toContainText('Cajero');
  await expect(member).not.toContainText('Gerente');
});

async function createIsolatedPosProduct(page, prefix) {
  const suffix = randomUUID().slice(0, 8);
  // WASM renders the empty selector before the authenticated terminal query completes.
  await expect(page.locator('#pos-register')).toHaveValue(/.+/, { timeout: 20_000 });
  const registerCode = await page.locator('#pos-register').inputValue();
  const terminalsResponse = await page.request.get('/api/v1/pos/client/terminals');
  expect(terminalsResponse.ok()).toBe(true);
  const register = (await terminalsResponse.json()).find(item => item.code === registerCode);
  expect(register).toBeTruthy();
  const response = await page.request.post('/api/v1/products', { data: {
    sku: `${prefix}-${suffix}`, name: `Artículo ${prefix} ${suffix}`, category: 'Pruebas E2E',
    unitPrice: 100, stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0,
    initialWarehouseId: register.warehouseId,
  } });
  expect(response.status()).toBe(201);
  return { product: await response.json(), register };
}

test('POS señala cambios del catálogo en el borrador y exige revisarlos antes de cobrar', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const { product } = await createIsolatedPosProduct(page, 'CAT');
  const updatedName = `${product.name} actualizado`;
  const updatedSku = `${product.sku}-ACT`;
  await page.goto('/app/pos');
  await waitForPosClient(page);
  await page.getByLabel('Buscar productos').fill(product.sku);
  await page.getByRole('button', { name: 'Buscar', exact: true }).click();
  await page.getByRole('button', { name: new RegExp(product.sku) }).click();
  await page.getByRole('button', { name: 'Guardar', exact: true }).click();
  await expect(page.getByText(/Borrador de venta guardado en este dispositivo/)).toBeVisible();

  const productsPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/products');
  await productsPageInteractive;
  const productRow = page.getByRole('row').filter({ has: page.getByRole('cell', { name: product.sku, exact: true }) });
  await page.getByPlaceholder('Buscar producto, SKU, barras o variante…').fill(product.sku);
  await productRow.getByRole('button', { name: 'Editar' }).click();
  const productName = page.getByLabel('Nombre', { exact: true });
  const productSku = page.getByLabel('SKU', { exact: true });
  const salePrice = page.getByLabel('Precio de venta');
  const oldName = await productName.inputValue();
  const oldSku = await productSku.inputValue();
  const oldPrice = Number(await salePrice.inputValue());
  await productName.fill(updatedName);
  await productSku.fill(updatedSku);
  await salePrice.fill((oldPrice + 1).toFixed(2));
  await page.getByRole('button', { name: 'Guardar producto' }).click();
  await expect(page.getByText('Producto actualizado correctamente')).toBeVisible();

  await page.goto('/app/pos');
  await expect(page.getByRole('button', { name: 'Buscar', exact: true })).toBeVisible({ timeout: 60_000 });
  const conflictPanel = page.getByRole('region', { name: 'Revisa los cambios del catálogo' });
  await expect(conflictPanel).toContainText(/precio/);
  await expect(conflictPanel).toContainText(`nombre ${oldName} → ${updatedName}`);
  await expect(conflictPanel).toContainText(`SKU ${oldSku} → ${updatedSku}`);
  await expect(page.getByRole('button', { name: 'Confirmo que revisé estos cambios' })).toBeVisible();
  await expect(page.locator('#pos-checkout')).toBeDisabled();
  await page.getByRole('button', { name: 'Confirmo que revisé estos cambios' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Cambios revisados' })).toBeVisible();
  await page.getByRole('button', { name: 'Vaciar' }).click();

  const restoreProductsPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/products');
  await restoreProductsPageInteractive;
  await page.getByPlaceholder('Buscar producto, SKU, barras o variante…').fill(updatedSku);
  const updatedProductRow = page.getByRole('row').filter({ has: page.getByRole('cell', { name: updatedSku, exact: true }) });
  await updatedProductRow.getByRole('button', { name: 'Editar' }).click();
  await page.getByLabel('Nombre', { exact: true }).fill(oldName);
  await page.getByLabel('SKU', { exact: true }).fill(oldSku);
  await page.getByLabel('Precio de venta').fill(oldPrice.toFixed(2));
  await page.getByRole('button', { name: 'Guardar producto' }).click();
  await expect(page.getByText('Producto actualizado correctamente')).toBeVisible();
});

test('reporte de rentabilidad muestra costos por producto y exporta CSV', async ({ page }) => {
  test.setTimeout(120_000);
  await signIn(page);
  const { product, register } = await createIsolatedPosProduct(page, 'MARGEN');
  await ensureCashClosed(page);
  await ensureCashOpen(page);

  await page.goto('/app/pos');
  await waitForPosClient(page);
  await page.locator('#pos-register').selectOption(register.code);
  await page.getByLabel('Buscar productos').fill(product.sku);
  await page.getByRole('button', { name: 'Buscar', exact: true }).click();
  await page.getByRole('button', { name: new RegExp(product.sku) }).click();
  await page.locator('#pos-checkout').click();
  await expect(page).toHaveURL(/\/app\/receipts\/[^?]+\?print=true$/);
  await expect(page.locator('article.receipt-paper')).toContainText(product.name);

  await page.goto('/app/reports/product-profitability');
  await expect(page.getByRole('heading', { name: 'Rentabilidad por producto' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Margen y costos históricos' })).toBeVisible();
  const productRow = page.getByRole('row').filter({ has: page.getByRole('cell', { name: product.sku, exact: true }) });
  await expect(productRow).toBeVisible();
  await expect(productRow).toContainText(product.name);
  const cells = productRow.locator('td');
  await expect(cells.nth(6)).toContainText('100.00');
  await expect(cells.nth(7)).toContainText('25.00');
  await expect(cells.nth(8)).toContainText('75.00');
  expect(Number(await cells.nth(10).innerText())).toBe(0);
  const downloadPromise = page.waitForEvent('download');
  await page.getByRole('link', { name: /Descargar CSV/ }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toMatch(/rentabilidad-productos-.*\.csv$/);
  const csv = await require('node:fs/promises').readFile(await download.path(), 'utf8');
  expect(csv).toContain(product.sku);
  expect(csv).toContain(product.name);
});

test('resumen del negocio filtra períodos y muestra ventas, impuestos, devoluciones y cartera', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  await Promise.all([waitForInteractiveRender(page), page.goto('/app')]);
  await expect(page.getByRole('heading', { name: 'Actividad y resultados' })).toBeVisible();
  await expect(page.getByText('VENTAS BRUTAS', { exact: true })).toBeVisible();
  await expect(page.getByText('DEVOLUCIONES', { exact: true })).toBeVisible();
  await expect(page.getByText('VENTAS NETAS', { exact: true })).toBeVisible();
  await expect(page.getByText('IMPUESTOS DE VENTA', { exact: true })).toBeVisible();
  await expect(page.getByText('PRODUCTOS VENDIDOS', { exact: true })).toBeVisible();
  await expect(page.getByText('CLIENTES CON VENTAS', { exact: true })).toBeVisible();
  await expect(page.getByText('CUENTAS POR COBRAR', { exact: true })).toBeVisible();
  await expect(page.getByText('CUENTAS POR PAGAR', { exact: true })).toBeVisible();
  await expect(page.getByText('RECIBIDO SIN FACTURA', { exact: true })).toBeVisible();

  await page.getByRole('button', { name: 'Organizar tablero' }).click();
  await page.getByRole('button', { name: 'Restaurar valores iniciales' }).click();
  await expect(page.getByRole('region', { name: 'Organiza tu tablero' }).getByRole('status')).toContainText('Se restauraron las secciones y el orden iniciales');
  await page.getByRole('button', { name: 'Subir Indicadores de hoy e inventario' }).click();
  await page.getByRole('checkbox', { name: 'Tendencia diaria de ventas' }).uncheck();
  await page.getByRole('button', { name: 'Guardar tablero' }).click();
  await expect(page.getByRole('region', { name: 'Organiza tu tablero' }).getByRole('status')).toContainText('Tu tablero se guardó');
  await Promise.all([waitForInteractiveRender(page), page.reload()]);
  await expect(page.getByRole('heading', { name: 'Actividad y resultados' })).toBeVisible();
  await expect(page.locator('[data-dashboard-widget="daily-sales"]')).toHaveCount(0);
  await page.getByRole('button', { name: 'Organizar tablero' }).click();
  const todayWidgetSettings = page.locator('ol li').filter({ has: page.getByRole('checkbox', { name: 'Indicadores de hoy e inventario' }) });
  await expect(todayWidgetSettings.getByRole('checkbox')).toBeChecked();
  await expect(todayWidgetSettings).toContainText('Posición 2');
  await page.getByRole('button', { name: 'Cerrar organización' }).click();
  await expect(page.locator('[data-dashboard-widget="today-operations"]')).toHaveCSS('order', '2');
  await page.getByRole('button', { name: 'Organizar tablero' }).click();
  await expect(page.getByRole('checkbox', { name: 'Tendencia diaria de ventas' })).not.toBeChecked();
  await page.getByRole('button', { name: 'Restaurar valores iniciales' }).click();
  await expect(page.locator('[data-dashboard-widget="daily-sales"]')).toBeVisible();

  const from = page.getByLabel('Desde');
  const to = page.getByLabel('Hasta');
  await page.getByRole('button', { name: 'Últimos 7 días' }).click();
  const sevenDaysTo = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'America/Santo_Domingo', year: 'numeric', month: '2-digit', day: '2-digit',
  }).format(new Date());
  const expectedStart = new Date(`${sevenDaysTo}T00:00:00Z`);
  expectedStart.setUTCDate(expectedStart.getUTCDate() - 6);
  const sevenDaysFrom = expectedStart.toISOString().slice(0, 10);
  await expect(to).toHaveValue(sevenDaysTo);
  await expect(from).toHaveValue(sevenDaysFrom);
  expect(new Date(sevenDaysTo).getTime() - new Date(sevenDaysFrom).getTime()).toBe(6 * 24 * 60 * 60 * 1000);
  await expect(page.getByRole('heading', { name: 'Ventas netas por día' })).toBeVisible();

  await page.getByRole('button', { name: 'Este mes' }).click();
  await expect(from).toHaveValue(/^\d{4}-\d{2}-01$/);
});

test('reporte de ventas distingue venta neta de cobro y exporta los filtros visibles', async ({ page }) => {
  test.setTimeout(90_000);
  await signIn(page);
  const { sale, register } = await createClosureCreditInvoice(page);
  await page.goto('/app/reports');
  await expect(page.getByRole('heading', { name: 'Reportes', exact: true })).toBeVisible();
  await expect(page.getByText('COBRO INICIAL NETO', { exact: true })).toBeVisible();
  await expect(page.getByText('VENTAS NETAS', { exact: true })).toBeVisible();
  await expect(page.getByText('Pagos al emitir menos reembolsos', { exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Ventas netas por día' })).toBeVisible();

  const from = page.getByLabel('Desde');
  const to = page.getByLabel('Hasta');
  const periodEnd = await to.inputValue();
  const periodStart = new Date(`${periodEnd}T00:00:00Z`);
  periodStart.setUTCDate(periodStart.getUTCDate() - 6);
  await page.getByRole('button', { name: 'Últimos 7 días' }).click();
  await expect(from).toHaveValue(periodStart.toISOString().slice(0, 10));
  await expect(to).toHaveValue(periodEnd);
  await expect(page.getByRole('button', { name: 'Generar reporte', exact: true })).toBeEnabled();
  const warehouse = page.getByRole('combobox', { name: /^Almacén/ });
  await warehouse.selectOption(register.warehouseId);
  await page.getByLabel('Número de venta o nota').fill(sale.number);
  const expectedHref = `/api/v1/reports/sales.csv?from=${await from.inputValue()}&to=${await to.inputValue()}&warehouseId=${register.warehouseId}&documentNumber=${encodeURIComponent(sale.number)}`;
  await page.getByRole('button', { name: 'Generar reporte' }).click();
  const csv = page.getByRole('link', { name: /Descargar CSV/ });
  // The selected row may already be visible in the previous, broader report.
  // The export URL changes only when the new report and filters are applied.
  await expect(csv).toHaveAttribute('href', expectedHref);
  const saleRow = page.getByRole('row').filter({ hasText: sale.number });
  await expect(saleRow.locator('td').nth(8)).toContainText('RD$100');
  await expect(saleRow.locator('td').nth(9)).toContainText('RD$0');
  await expect(page.getByRole('columnheader', { name: 'ESTADO DEL DOCUMENTO' })).toBeVisible();
  await expect(saleRow.getByText('Emitida', { exact: true })).toBeVisible();

  const exportUrl = new URL(await csv.getAttribute('href'), page.url());
  expect(exportUrl.searchParams.get('from')).toBe(await from.inputValue());
  expect(exportUrl.searchParams.get('to')).toBe(await to.inputValue());
  expect(exportUrl.searchParams.get('documentNumber')).toBe(sale.number);
  expect(exportUrl.searchParams.get('warehouseId')).toBe(register.warehouseId);
  expect(await warehouse.inputValue()).toBe(register.warehouseId);
  const downloadPromise = page.waitForEvent('download');
  await csv.click();
  expect((await downloadPromise).suggestedFilename()).toMatch(/ojunny-ventas-.*\.csv$/);
  const exported = await page.request.get(exportUrl.toString());
  expect(exported.status()).toBe(200);
  const exportedCsv = await exported.text();
  expect(exportedCsv).toContain(sale.number);
  expect(exportedCsv).toContain('Saldo actual,Estado del documento');
  expect(exportedCsv).toContain('"Emitida"');
});

test('C-01 estado de cuenta y CSV compensan una devolución reembolsada', async ({ page }) => {
  test.setTimeout(120_000);
  await page.setViewportSize({ width: 1366, height: 768 });
  await signIn(page);
  const { customer, register, sale, method } = await createClosureCreditInvoice(page);
  const payment = await page.request.post(`/api/v1/sales/${sale.id}/receipts`, { data: { idempotencyKey: randomUUID(), amount: 100, paymentMethodId: method.id, registerCode: register.code } });
  expect(payment.status()).toBe(200);
  const receipt = await (await page.request.get(`/api/v1/sales/${sale.id}/receipt`)).json();
  const returned = await page.request.post(`/api/v1/sales/${sale.id}/returns`, { data: { idempotencyKey: randomUUID(), lines: [{ saleLineId: receipt.lines[0].saleLineId, quantity: 1 }], refundPaymentMethodId: method.id, registerCode: register.code } });
  expect(returned.status()).toBe(200);
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
  const statementResponse = await page.request.get(`/api/v1/customers/${customer.id}/statement?from=${today}&to=${today}`);
  expect(statementResponse.status()).toBe(200);
  const statement = await statementResponse.json();
  expect(statement.closingBalance).toBe(0);
  expect(statement.invoiced).toBe(100); expect(statement.collected).toBe(100);
  expect(statement.credited).toBe(100); expect(statement.refunded).toBe(100);
  const csvResponse = await page.request.get(`/api/v1/customers/${customer.id}/statement.csv?from=${today}&to=${today}`);
  expect(csvResponse.status()).toBe(200);
  const csv = await csvResponse.text();
  expect(csv).toContain('Reembolso'); expect(csv).toContain('Reembolso pagado al cliente');
  expect(csv).toContain('"Saldo al corte","0.00"');
  const interactive = waitForInteractiveRender(page);
  await page.goto(`/app/reports/customer-statement?customerId=${customer.id}`); await interactive;
  await expect(page.getByRole('heading', { name: customer.name, exact: true })).toBeVisible();
  await expect(page.getByText('REEMBOLSOS PAGADOS', { exact: true }).locator('..')).toContainText('RD$100.00');
  await expect(page.getByText('SALDO AL CORTE', { exact: true }).locator('..')).toContainText('RD$0.00');
  await expect(page.getByRole('cell', { name: 'Reembolso pagado al cliente', exact: true })).toBeVisible();
  await page.screenshot({ path: 'artifacts/closure/c01/statement-desktop.png', fullPage: true });
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: 'artifacts/closure/c01/statement-mobile.png', fullPage: true });
});

test('C-02 cartera respeta el corte y muestra el saldo de la factura concreta', async ({ page }) => {
  test.setTimeout(120_000);
  await page.setViewportSize({ width: 1366, height: 768 });
  await signIn(page);
  const { customer, register, sale, method } = await createClosureCreditInvoice(page);
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Santo_Domingo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
  const yesterday = new Date(new Date(`${today}T12:00:00Z`).getTime() - 86400000).toISOString().slice(0, 10);
  const before = await page.request.get(`/api/v1/reports/receivables-aging?asOf=${yesterday}&pageSize=100`);
  expect(before.status()).toBe(200);
  expect((await before.json()).items.some(item => item.saleId === sale.id)).toBe(false);
  const current = await page.request.get(`/api/v1/reports/receivables-aging?asOf=${today}&pageSize=100`);
  expect(current.status()).toBe(200);
  expect((await current.json()).items.find(item => item.saleId === sale.id).balanceDue).toBe(100);
  const payment = await page.request.post(`/api/v1/sales/${sale.id}/receipts`, { data: {
    idempotencyKey: randomUUID(), amount: 60, paymentMethodId: method.id, registerCode: register.code,
  } });
  expect(payment.status()).toBe(200);
  const after = await page.request.get(`/api/v1/reports/receivables-aging?asOf=${today}&pageSize=100`);
  expect(after.status()).toBe(200);
  const balance = (await after.json()).items.find(item => item.saleId === sale.id);
  expect(balance.amountPaid).toBe(60); expect(balance.balanceDue).toBe(40);
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/receivables'); await interactive;
  const row = page.getByRole('row').filter({ hasText: sale.number });
  await expect(row).toHaveCount(1);
  await expect(row).toContainText(customer.name);
  await expect(row).toContainText('RD$60.00'); await expect(row).toContainText('RD$40.00');
  await page.screenshot({ path: 'artifacts/closure/c02/receivables-desktop.png', fullPage: true });
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: 'artifacts/closure/c02/receivables-mobile.png', fullPage: true });
});

async function createClosureCreditInvoice(page) {
  const suffix = randomUUID().slice(0, 8);
  const customerResponse = await page.request.post('/api/v1/customers', { data: {
    firstName: `Reembolso ${suffix}`, lastName: 'Cierre', email: `refund-${suffix}@example.test`, phone: '8095550109',
  } });
  expect(customerResponse.status()).toBe(201);
  const customer = await customerResponse.json();
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const registerResponse = await page.request.post('/api/v1/pos/registers', { data: {
    code: `RF${suffix}`, name: `Reembolsos ${suffix}`, warehouseId: registers[0].warehouseId,
  } });
  expect(registerResponse.status()).toBe(201);
  const register = await registerResponse.json();
  const productResponse = await page.request.post('/api/v1/products', { data: {
    sku: `RF-${suffix}`, name: `Artículo devolución ${suffix}`, category: 'Pruebas', unitPrice: 100,
    stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0, initialWarehouseId: register.warehouseId,
  } });
  expect(productResponse.status()).toBe(201);
  const product = await productResponse.json();
  const invoice = { customerId: customer.id, registerCode: register.code, dueDate: '2099-12-31', lines: [{ productId: product.id, quantity: 1 }] };
  const review = await page.request.post('/api/v1/sales/invoices/preview', { data: invoice });
  expect(review.status()).toBe(200);
  const preview = await review.json();
  expect(preview.total).toBe(100);
  const issuance = await page.request.post('/api/v1/sales/invoices/', { data: { idempotencyKey: randomUUID(), invoice, expectedPricingVersion: preview.pricingVersion } });
  expect(issuance.status()).toBe(200);
  const sale = await issuance.json();
  const method = (await (await page.request.get('/api/v1/pos/client/payment-options')).json()).find(item => item.code === 'transfer');
  expect(method).toBeTruthy();
  return { customer, register, product, sale, method };
}

async function ensureCashClosed(page) {
  const cashPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/cash');
  await cashPageInteractive;
  if (await page.getByLabel('Fondo inicial').count()) return;
  await expect(page.getByLabel('Efectivo contado')).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar caja y guardar arqueo' }).click();
  await expect(page.getByLabel('Fondo inicial')).toBeVisible();
}

async function ensureCashOpen(page) {
  const cashPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/cash');
  await cashPageInteractive;
  if (await page.getByLabel('Fondo inicial').count()) {
    await page.getByLabel('Fondo inicial').fill('1000');
    await page.getByRole('button', { name: 'Abrir caja' }).click();
    await expect(page.getByText('Turno abierto. Ya puedes registrar ventas en este terminal.')).toBeVisible();
  }
}


test('C-03 traslado conserva operación original y formulario confirma saldos', async ({ page }) => {
  await signIn(page);
  const { register, product } = await createClosureCreditInvoice(page);
  const suffix = randomUUID().slice(0, 8);
  const targetResponse = await page.request.post('/api/v1/inventory/warehouses', { data: { code: `TR${suffix}`, name: `Destino ${suffix}` } });
  expect(targetResponse.status()).toBe(201);
  const target = await targetResponse.json();
  const payload = { productId: product.id, sourceWarehouseId: register.warehouseId, destinationWarehouseId: target.id, quantity: 3, reference: `C03 ${suffix}`, idempotencyKey: randomUUID() };
  const responses = await Promise.all([page.request.post('/api/v1/inventory/transfers', { data: payload }), page.request.post('/api/v1/inventory/transfers', { data: payload })]);
  for (const response of responses) expect(response.status()).toBe(200);
  const original = await responses[0].json();
  expect(await responses[1].json()).toEqual(original);
  expect(original.sourceBalance).toBe(6); expect(original.destinationBalance).toBe(3);
  const conflict = await page.request.post('/api/v1/inventory/transfers', { data: { ...payload, quantity: 4 } });
  expect(conflict.status()).toBe(400);
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/inventory/warehouses'); await interactive;
  const transferPanel = page.locator('section.panel').filter({ has: page.getByRole('heading', { name: 'Trasladar existencias' }) });
  const transferForm = transferPanel.locator('form');
  await transferForm.locator('select').nth(0).selectOption(register.warehouseId);
  await transferForm.locator('select').nth(1).selectOption(target.id);
  await transferForm.getByRole('searchbox', { name: 'Buscar producto en el almacén de origen' }).fill(product.sku);
  await transferForm.getByRole('button', { name: 'Buscar', exact: true }).click();
  await expect(transferForm.getByRole('combobox').filter({ has: page.locator(`option[value="${product.id}"]`) })).toBeVisible();
  await transferForm.getByRole('combobox').filter({ has: page.locator(`option[value="${product.id}"]`) }).selectOption(product.id);
  await page.getByLabel('Cantidad', { exact: true }).fill('1');
  await page.getByRole('button', { name: 'Confirmar traslado' }).click();
  await expect(page.getByText(/origen 5, destino 4 unidades/)).toBeVisible();
  const replay = await page.request.post('/api/v1/inventory/transfers', { data: payload });
  expect(replay.status()).toBe(200); expect(await replay.json()).toEqual(original);
  await page.setViewportSize({ width: 1366, height: 768 });
  await page.screenshot({ path: 'artifacts/closure/c03/transfer-desktop.png', fullPage: true });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.screenshot({ path: 'artifacts/closure/c03/transfer-mobile.png', fullPage: true });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
});

test('C-10 el buscador de traslados filtra existencias por SKU en el almacén de origen', async ({ page }) => {
  await signIn(page);
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const warehouseId = registers[0].warehouseId;
  const run = randomUUID().replaceAll('-', '').slice(0, 10);
  const sku = `C10-${run}`;
  const created = await page.request.post('/api/v1/products', { data: {
    sku, name: `Producto búsqueda C10 ${run}`, category: 'Pruebas C10', unitPrice: 10,
    stockOnHand: 5, initialUnitCost: 2, taxRateOverride: 0, initialWarehouseId: warehouseId,
  } });
  expect(created.status()).toBe(201);
  const target = await created.json();

  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/inventory/warehouses');
  await interactive;
  const panel = page.locator('section.panel').filter({ has: page.getByRole('heading', { name: 'Trasladar existencias' }) });
  const form = panel.locator('form');
  const search = form.getByRole('searchbox', { name: 'Buscar producto en el almacén de origen' });
  await search.fill(target.sku);
  await form.getByRole('button', { name: 'Buscar', exact: true }).click();
  const products = form.getByRole('combobox').filter({ has: page.locator(`option[value="${target.id}"]`) });
  await expect(products).toBeVisible();
  await expect(products.locator('option', { hasText: target.sku })).toHaveCount(1);
  await expect(form.getByRole('status')).toContainText('Solo se incluyen productos con existencias');
  await expect(search).toBeVisible();
});

test('flujo de efectivo mantiene el CSV sincronizado con el período realmente aplicado', async ({ page }) => {
  await signIn(page);
  const interactive = waitForInteractiveRender(page);
  await page.goto('/app/reports/cash-flow');
  await interactive;

  await expect(page.getByRole('heading', { name: 'Movimiento neto del período' })).toBeVisible();
  const exportLink = page.getByRole('link', { name: /Descargar CSV/ });
  await expect(exportLink).toBeVisible({ timeout: 60_000 });
  const appliedHref = await exportLink.getAttribute('href');
  const from = page.getByLabel('Desde');
  const to = page.getByLabel('Hasta');
  const toValue = await to.inputValue();
  const previousDay = new Date(`${toValue}T00:00:00Z`);
  previousDay.setUTCDate(previousDay.getUTCDate() - 1);
  const newFromValue = previousDay.toISOString().slice(0, 10);

  await from.fill(newFromValue);
  const unappliedNotice = page.locator('[role="status"]').filter({ hasText: 'Filtros sin aplicar' });
  await expect(unappliedNotice).toBeVisible();
  await expect(exportLink).toHaveAttribute('href', appliedHref);

  await page.getByRole('button', { name: /Actualizar flujo/ }).click();
  await expect(exportLink).toHaveAttribute('href', new RegExp(`from=${newFromValue}.*to=${toValue}`), { timeout: 60_000 });
  await expect(unappliedNotice).toHaveCount(0);
});


test('reportes gerenciales muestran análisis específico y mantienen el ancho móvil', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page);
  for (const [path, heading] of [
    ['/app/reports/cash-flow', 'Movimiento neto del período'],
    ['/app/reports/cost-centers', 'Resultado por centro'],
    ['/app/reports/product-profitability', 'Margen y costos históricos']
  ]) {
    await page.goto(path);
    await expect(page.getByRole('heading', { name: heading })).toBeVisible({ timeout: 60_000 });
    const sizes = await page.evaluate(() => ({ width: window.innerWidth, content: document.documentElement.scrollWidth }));
    expect(sizes.content, path).toBeLessThanOrEqual(sizes.width);
  }
});
