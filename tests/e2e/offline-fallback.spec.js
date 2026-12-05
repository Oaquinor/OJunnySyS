const { test, expect } = require('@playwright/test');

test('el fallback offline informa sobre borradores y ofrece reintentar sin aparentar cobros', async ({ page }) => {
  await page.route('**/health/live', route => route.abort());
  await page.goto('/offline.html');

  await expect(page.getByRole('heading', { name: 'Tu equipo está sin conexión' })).toBeVisible();
  await expect(page.getByText(/una venta solo se confirma cuando el servidor responde/i)).toBeVisible();
  await expect(page.getByText(/su borrador se conserva cifrado en este dispositivo/i)).toBeVisible();

  await page.getByRole('button', { name: 'Comprobar conexión' }).click();
  await expect(page.getByRole('status')).toHaveText(/Aún no podemos conectar/i);
});
