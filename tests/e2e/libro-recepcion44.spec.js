const { randomUUID } = require('node:crypto');
const { test, expect } = require('@playwright/test');
const { openLocalWorkspace } = require('./local-workspace');

test('compras corrige el borrador en móvil y recibe solo una parte de la orden corregida', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(90_000);
  await page.setViewportSize({ width: 320, height: 740 });
  await openLocalWorkspace(page, baseURL, '/app/purchases');

  // Catálogo propio de este recorrido en el servidor local de pruebas.
  const form = page.locator('form').filter({ has: page.getByRole('button', { name: 'Crear orden', exact: true }) });
  const warehouse = form.getByRole('combobox', { name: 'Almacén de recepción' });
  await expect(warehouse).toHaveValue(/.+/);
  const suffix = randomUUID().slice(0, 8);
  const supplier = 'Proveedor R44 ' + suffix;
  const sku = 'R44-' + suffix.toUpperCase();
  const name = 'Artículo de prueba ' + suffix;
  const supplierResponse = await page.request.post('/api/v1/suppliers', { data: {
    name: supplier, email: 'recepcion-' + suffix + '@example.test', phone: '8095550140',
  } });
  expect(supplierResponse.status()).toBe(201);
  const productResponse = await page.request.post('/api/v1/products', { data: {
    sku, name, category: 'Pruebas E2E', unitPrice: 100, stockOnHand: 1,
    initialUnitCost: 25, taxRateOverride: 0, initialWarehouseId: await warehouse.inputValue(),
  } });
  expect(productResponse.status()).toBe(201);
  await form.locator('#purchase-supplier-search').fill(suffix);
  await form.getByRole('combobox', { name: 'Proveedor', exact: true }).selectOption({ label: supplier });
  await form.locator('#purchase-product-search').fill(sku);
  const product = form.getByRole('combobox', { name: 'Producto', exact: true });
  const add = form.getByRole('button', { name: 'Agregar línea' });
  const create = form.getByRole('button', { name: 'Crear orden', exact: true });
  const lines = form.getByRole('list', { name: 'Líneas del borrador' });
  const edit = lines.getByRole('button', { name: 'Editar ' + name + ' del borrador' });
  async function addProduct() {
    await product.selectOption({ label: name + ' · ' + sku },{timeout:15000});
    await form.getByLabel('Cantidad', { exact: true }).fill('2');
    await form.getByLabel('Costo unitario', { exact: true }).fill('20');
    await form.getByLabel('Impuesto del comprobante (%)').fill('18');
    await add.click();
    await expect(lines.getByRole('listitem')).toHaveCount(1);
    await expect(lines).toContainText(/47[.,]20/);
    await expect(create).toBeEnabled();
  }
  await addProduct();
  await lines.getByRole('button', { name: 'Quitar ' + name + ' del borrador' }).click();
  await expect(lines).toHaveCount(0);
  await expect(create).toBeDisabled();
  await addProduct();

  await edit.click();
  const editor = lines.getByRole('group', { name: 'Editar línea de ' + name });
  const quantity = editor.getByLabel('Cantidad corregida');
  const cost = editor.getByLabel(/Costo por unidad/);
  const apply = editor.getByRole('button', { name: 'Aplicar cambios' });
  await expect(quantity).toHaveValue('2');
  await expect(cost).toHaveValue('20.00');
  await expect(create).toBeDisabled();
  await expect(add).toBeDisabled();
  await quantity.fill('0');
  await expect(editor.getByRole('status')).toContainText('entera mayor que cero');
  await expect(apply).toBeDisabled();
  await quantity.fill('4');
  await cost.fill('25,555');
  await expect(editor.getByRole('status')).toContainText('dos decimales');
  await expect(apply).toBeDisabled();
  await cost.fill('25,50');
  await expect(editor.getByRole('status')).toContainText(/120[.,]36/);
  expect(await lines.evaluate(el => el.scrollWidth <= el.clientWidth + 1 && el.getBoundingClientRect().right <= innerWidth + 1)).toBe(true);
  await page.screenshot({path:testInfo.outputPath('compras-320.png'), animations:'disabled'});
  await apply.click();
  await expect(editor).toHaveCount(0);
  await expect(lines).toContainText(/4 × .*25[.,]50/);
  await expect(lines).toContainText(/120[.,]36/);
  await expect(create).toBeEnabled();

  await page.setViewportSize({ width: 1280, height: 800 });
  await edit.press('Enter');
  await quantity.fill('7');
  await editor.getByRole('button', { name: 'Cancelar edición' }).click();
  await expect(lines).toContainText(/4 × .*25[.,]50/);
  await expect(lines.getByRole('listitem')).toHaveCount(1);
  await page.screenshot({path:testInfo.outputPath('compras-1280.png'), animations:'disabled'});
  await create.click();
  const order = page.getByRole('row').filter({ hasText: supplier });
  await expect(order).toContainText('Recibido 0/4');
  await expect(order).toContainText(/120[.,]36/);
  const receive = order.getByRole('button', { name: 'Recibir ' + name });
  const pending = order.getByRole('spinbutton', { name: 'Cantidad a recibir de ' + name });
  await pending.fill('5');
  await expect(pending).toHaveAttribute('aria-invalid', 'true');
  await expect(receive).toBeDisabled();
  await pending.fill('1');
  await expect(order).toContainText('Quedarán 3 por recibir');
  await receive.click();
  await expect(order).toContainText('Parcial');
  await expect(order).toContainText('Recibido 1/4');
  await expect(pending).toHaveValue('3');
});
