const { test, expect } = require('@playwright/test');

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
  await navigation.getByRole('link', { name: 'Resumen' }).click();
  await expect(page).toHaveURL(/\/app$/);
});

test('navegación de escritorio permanece disponible sin desplegar el menú', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await signIn(page);

  await expect(page.locator('label[for="primary-navigation-toggle"]')).toBeHidden();
  const navigation = page.getByRole('navigation', { name: 'Navegación principal' });
  await expect(navigation).toBeVisible();
  await expect(navigation.getByRole('link', { name: /Productos/ })).toBeVisible();
  await expect(navigation.getByRole('link', { name: /Punto de venta/ })).toBeVisible();
});

test('venta en efectivo recorre POS, recibo y cierre de caja con saldo cuadrado', async ({ page }) => {
  await signIn(page);

  await page.getByRole('button', { name: 'Abrir turno', exact: true }).click();
  const openingDialog = page.getByRole('dialog', { name: 'Abre el turno para cobrar' });
  await expect(openingDialog).toBeVisible();
  await openingDialog.getByRole('button', { name: 'Volver a la venta' }).click();
  await page.getByRole('button', { name: /Café de origen · 250 g/ }).click();
  await expect(page.getByRole('heading', { name: /Tu orden 1/ })).toBeVisible();
  await expect(page.locator('#pos-checkout')).toBeEnabled();
  await page.locator('#pos-checkout').click();

  await expect(openingDialog).toBeVisible();
  await openingDialog.getByLabel('Efectivo inicial').fill('1000');
  await openingDialog.getByRole('button', { name: 'Abrir turno y cobrar' }).click();

  await expect(page.getByRole('status')).toContainText(/Venta .* completada/);
  const receiptLink = page.getByRole('link', { name: 'Ver recibo' });
  await expect(receiptLink).toBeVisible();
  await receiptLink.click();
  await expect(page.getByRole('heading', { name: 'Comprobante de venta' })).toBeVisible();
  await expect(page.locator('article.receipt-paper')).toContainText('Café de origen · 250 g');
  await expect(page.locator('article.receipt-paper')).toContainText('RD$566.40');

  await page.goto('/app/cash');
  const countedCash = page.getByLabel('Efectivo contado');
  await expect(countedCash).toHaveValue('1566.40');
  await page.getByRole('button', { name: 'Cerrar caja y guardar arqueo' }).click();
  await expect(page.getByText(/Caja cerrada\. Diferencia: RD\$0\.00/)).toBeVisible();
  await expect(page.locator('table tbody tr').first()).toContainText('Cerrada');
});

test('el historial de ventas conserva, busca y filtra la venta completada', async ({ page }) => {
  await signIn(page);
  await page.goto('/app/sales');

  const row = page.locator('table tbody tr').filter({ hasText: 'Consumidor final' });
  await expect(row).toBeVisible();
  await expect(row).toContainText('Completada');
  await page.locator('#sales-search').fill('Consumidor final');
  await expect(row).toBeVisible();
  await page.getByLabel('Filtrar por estado').selectOption('Completed');
  await expect(row).toBeVisible();
  await page.getByLabel('Filtrar por estado').selectOption('Voided');
  await expect(page.getByText('No hay ventas para estos filtros')).toBeVisible();
  await page.getByRole('button', { name: 'Limpiar filtros' }).click();
  await expect(row).toBeVisible();
});

async function signIn(page) {
  await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  const blazorConnected = page.waitForEvent('console', message =>
    message.text().includes('WebSocket connected to ws://127.0.0.1:5162/_blazor'));
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app\/pos$/);
  await blazorConnected;
}


test('anticipos de clientes abre su formulario y cartera', async ({ page }) => {
  await signIn(page);
  await page.goto('/app/customer-advances');
  await expect(page.getByRole('heading', { name: 'Anticipos de clientes' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Registrar anticipo' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Aplicar a una cuenta de crédito' })).toBeVisible();
  await expect(page.getByText('No hay anticipos pendientes')).toBeVisible();
});
