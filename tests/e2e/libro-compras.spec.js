const { test, expect } = require('@playwright/test');

// La misma empresa de pruebas local de playwright.config.js. Ningún caso confirma una operación.
async function open(page, route) {
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(route));
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  const rendered = page.waitForEvent('websocket', socket => socket.url().includes('/_blazor'))
    .then(socket => socket.waitForEvent('framereceived', frame =>
      String(frame.payload).includes('JS.EndUpdateRootComponents')));
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await rendered;
  await expect(page).toHaveURL(route);
}

test('compras conserva la ficha nueva del proveedor al pulsar Escape', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await open(page, '/app/suppliers');
  await page.getByRole('button', { name: 'Nuevo proveedor' }).click();
  const editor = page.getByRole('dialog', { name: 'Nuevo proveedor' });
  const name = editor.getByLabel('Nombre comercial');
  await name.fill('Proveedor de demostración');
  await name.press('Escape');
  await editor.getByRole('button', { name: 'Seguir editando' }).click();
  await expect(name).toHaveValue('Proveedor de demostración');
  await editor.getByRole('button', { name: 'Cancelar', exact: true }).click();
  await editor.getByRole('button', { name: 'Descartar cambios' }).click();
  await expect(editor).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Consultar ficha de Proveedor de demostración' })).toHaveCount(0);
});

test('compras modifica una línea de solicitud sin retirarla ni crear un borrador', async ({ page }) => {
  await open(page, '/app/purchase-requests');
  const product = page.getByRole('combobox', { name: 'Producto', exact: true });
  await expect(product).toBeEnabled();
  await product.selectOption({ label: 'Café de origen · 250 g · CAF-001' });
  await page.getByLabel('Cantidad', { exact: true }).fill('2');
  await page.getByLabel('Costo estimado', { exact: true }).fill('50');
  await page.getByRole('button', { name: 'Agregar', exact: true }).click();
  await expect(page.getByText(/Estimado total/)).toContainText(/100[.,]00/);
  await page.getByLabel('Unidades', { exact: true }).fill('3');
  await expect(page.getByText(/Estimado total/)).toContainText(/150[.,]00/);
  await page.getByRole('button', { name: /Quitar Café de origen/ }).click();
  await expect(page.getByRole('button', { name: 'Guardar borrador' })).toBeDisabled();
});

test('inventario distingue el Kardex aplicado de las fechas pendientes', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await open(page, '/app/inventory/kardex?sku=CAF-001');
  const filters = page.getByRole('region', { name: 'Filtros del Kardex' });
  await expect(filters.getByLabel('Producto').locator('option:checked')).toContainText('CAF-001');
  await filters.getByRole('button', { name: 'Consultar', exact: true }).click();
  const download = page.getByRole('link', { name: /Exportar página/ });
  await expect(download).toBeVisible();
  const href = await download.getAttribute('href');
  await filters.getByLabel('Desde').fill('2001-01-01');
  await expect(page.getByText(/Filtros sin aplicar/)).toBeVisible();
  await expect(download).toHaveAttribute('href', href);
  await filters.getByLabel('Hasta').fill('2000-12-31');
  await expect(filters.getByRole('button', { name: 'Consultar', exact: true })).toBeDisabled();
  await expect(filters.getByRole('alert')).toContainText('fecha inicial');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy();
});

test('inventario bloquea el CSV con duplicados y permite revisar su reemplazo', async ({ page }) => {
  await open(page, '/app/products/import');
  const input = page.getByLabel('Archivo CSV de productos');
  const selectCsv = content => input.setInputFiles({
    name: 'ejemplo.csv', mimeType: 'text/csv', buffer: Buffer.from('SKU,Nombre,Grupo,Precio\n' + content)
  });
  await selectCsv('QA-LIBRO,Primero,Pruebas,10.00\nQA-LIBRO,Duplicado,Pruebas,11.00');
  await expect(page.getByRole('list', { name: 'Problemas del archivo' })).toContainText('QA-LIBRO');
  await expect(page.getByRole('button', { name: /Importar \d+ productos/ })).toBeDisabled();
  await selectCsv('QA-LIBRO,Primero,Pruebas,10.00');
  await expect(page.getByRole('list', { name: 'Problemas del archivo' })).toHaveCount(0);
  await expect(page.getByRole('button', { name: /Importar 1 productos/ })).toBeEnabled();
});

test('alta móvil de proveedor previsualiza la entrega sin recortar las notas', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 800 });
  await open(page, '/app/suppliers');
  await page.getByRole('button', { name: 'Nuevo proveedor' }).click();
  const form = page.getByRole('dialog', { name: 'Nuevo proveedor' });
  await form.getByLabel('Nombre comercial').fill('Prueba local de entregas');
  const save = form.getByRole('button', { name: 'Guardar proveedor' });
  await expect(save).toBeEnabled();
  await form.getByText('Coordinación de entregas · opcional').click();
  await form.getByLabel('Persona de contacto').fill('Equipo de pruebas');
  await form.getByLabel('Horario de despacho').fill('Mañanas');
  await form.getByLabel('Dirección de recogida').fill('Almacén de prueba');
  const notes = form.getByLabel('Notas Opcional');
  await notes.fill('X'.repeat(1000));
  await expect(save).toBeDisabled();
  await expect(form.getByRole('alert')).toContainText('Reduce las notas');
  await expect(notes).toHaveValue('X'.repeat(1000));
  await notes.fill('Llamar antes');
  const preview = form.getByRole('region', { name: 'Vista previa de las notas' });
  await expect(preview).toContainText('Llamar antes Contacto: Equipo de pruebas Despacho: Mañanas Recogida: Almacén de prueba');
  await expect(save).toBeEnabled();
  expect(await form.evaluate(element => element.scrollWidth <= element.clientWidth + 1)).toBeTruthy();
});

test('alta móvil de producto aplica el costo del lote solo al pedirlo', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 800 });
  await open(page, '/app/products');
  await page.getByRole('button', { name: 'Nuevo producto' }).click();
  const form = page.getByRole('dialog', { name: 'Editor de producto' });
  const stock = form.getByLabel('Existencias iniciales');
  const cost = form.getByLabel('Costo unitario inicial');
  const value = form.getByRole('status', { name: 'Valor de apertura' });
  await stock.fill('3');
  await expect(value).toContainText('3 unidades quedarán sin costo registrado');
  await form.getByText('Calcular costo por unidad desde un lote').click();
  const amount = form.getByLabel('Importe del lote');
  const apply = form.getByRole('button', { name: 'Usar costo calculado' });
  await amount.fill('1,000.00');
  await expect(apply).toBeDisabled();
  await amount.fill('10,00');
  await expect(apply).toBeEnabled();
  await expect(cost).toHaveValue('');
  await apply.click();
  await expect(cost).toHaveValue('3.3333');
  await expect(value).toContainText(/10[.,]00/);
  await stock.fill('0');
  await expect(apply).toBeDisabled();
  await expect(cost).toHaveValue('3.3333');
  await expect(value).toContainText('no se genera un movimiento');
  expect(await form.evaluate(element => element.scrollWidth <= element.clientWidth + 1)).toBeTruthy();
  await stock.press('Escape');
  await form.getByRole('button', { name: 'Seguir editando' }).click();
  await expect(cost).toHaveValue('3.3333');
});
