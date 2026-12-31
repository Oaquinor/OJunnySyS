const { test, expect } = require('@playwright/test');

// Solo sobre la instancia de demostración de Playwright. No se guardan documentos ni recetas.
async function openDemo(page, route) {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(route));
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  const ready = page.waitForEvent('websocket', socket => socket.url().includes('/_blazor'))
    .then(socket => socket.waitForEvent('framereceived', frame =>
      String(frame.payload).includes('JS.EndUpdateRootComponents')));
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await ready;
  await expect(page).toHaveURL(route);
}

test('la solicitud distingue sugerencias editadas de cantidades sin revisar', async ({ page }) => {
  await openDemo(page, '/app/purchase-requests');
  await page.getByRole('button', { name: 'Calcular reposición' }).click();
  const add = page.getByRole('button', { name: /^Agregar sugerencia para / }).first();
  await add.click();
  const manual = page.getByText(/Línea manual. Se conserva/);
  await expect(manual).toHaveCount(0);
  const quantity = page.getByLabel('Unidades', { exact: true });
  await quantity.fill('17');
  await expect(manual).toBeVisible();
  const warehouse = page.getByLabel('Almacén destino');
  const current = await warehouse.inputValue();
  const other = await warehouse.locator('option').evaluateAll((options, id) =>
    options.find(option => option.value && option.value !== id)?.value, current);
  if (other) {
    await warehouse.selectOption(other);
    await expect(add).toHaveCount(0);
    await expect(quantity).toHaveValue('17');
    await warehouse.selectOption(current);
    await page.getByRole('button', { name: 'Calcular reposición' }).click();
  }
  await page.getByRole('button', { name: /^Quitar / }).click();
  await add.click();
  await expect(manual).toHaveCount(0);
  await page.getByLabel('Estimado por unidad').fill('25.50');
  await expect(manual).toBeVisible();
  await expect(page.getByLabel('Estimado por unidad')).toHaveValue(/^25\.50?$/);
});

test('la receta conserva insumos al cancelar un cambio de plato y permite descartarlos', async ({ page }) => {
  await openDemo(page, '/app/restaurant/recipes');
  const dish = page.getByLabel('Plato o producto vendido');
  await dish.selectOption({ label: 'CAF-001 · Café de origen · 250 g' });
  const original = await dish.inputValue();
  const ingredient = page.getByRole('combobox', { name: 'Insumo', exact: true });
  await ingredient.selectOption({ label: 'CAF-002 · Cold brew clásico' });
  await page.getByRole('button', { name: 'Añadir insumo' }).click();
  const remove = page.getByRole('button', { name: 'Quitar Cold brew clásico' });
  await expect(remove).toBeVisible();
  const next = { label: 'ACC-002 · Filtro reutilizable' };
  await dish.selectOption(next);
  const keep = page.getByRole('button', { name: 'Seguir editando' });
  await expect(keep).toBeFocused();
  await keep.click();
  await expect(dish).toHaveValue(original);
  await expect(remove).toBeEnabled();
  await dish.selectOption(next);
  await page.getByRole('button', { name: 'Descartar y cambiar' }).click();
  await expect(dish.locator('option:checked')).toHaveText(next.label);
  await expect(remove).toHaveCount(0);
});
