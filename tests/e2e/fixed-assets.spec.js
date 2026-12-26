const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

test('activos fijos se registra desde la interfaz y muestra una estimación sin asiento', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  const loginInteractive = waitForInteractiveRender(page);
  const blazorConnected = page.waitForEvent('console', message => message.text().includes('/_blazor'));
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app\/pos$/);
  await blazorConnected;
  await loginInteractive;

  const fixedAssetsInteractive = waitForInteractiveRender(page);
  await page.goto('/app/accounting/fixed-assets');
  await fixedAssetsInteractive;
  await expect(page.getByRole('heading', { name: 'Activos fijos' })).toBeVisible();

  const code = `E2E-${randomUUID().replaceAll('-', '').slice(0, 10)}`;
  const form = page.locator('section[aria-label="Ficha de activo"]');
  await form.getByLabel('Código').fill(code);
  await form.getByLabel('Categoría').fill('Equipo de prueba');
  await form.getByLabel('Nombre').fill(`Activo visual ${code}`);
  await form.getByLabel('Fecha de adquisición').fill('2026-01-15');
  await form.getByLabel('Vida útil estimada (meses)').fill('12');
  await form.getByLabel('Costo registrado').fill('1200');
  await form.getByLabel('Valor residual estimado').fill('0');
  await form.getByLabel('Ubicación').fill('Entorno E2E');
  await form.getByLabel('Referencia documental (texto, sin vínculo validado)').fill(`TEST-${code}`);
  await form.getByRole('button', { name: 'Guardar activo' }).click();

  await expect(page.getByRole('status')).toContainText('Activo registrado.');
  const row = page.getByRole('row').filter({ hasText: code });
  await expect(row).toHaveCount(1);
  await expect(row).toContainText(`Activo visual ${code}`);
  await row.getByRole('button', { name: 'Ver cálculo' }).click();

  const preview = page.locator('section[aria-label="Vista previa de depreciación"]');
  await expect(preview).toBeVisible();
  await expect(preview.getByText(/No es una política fiscal aprobada ni registra asientos contables/)).toBeVisible();
  const periods = preview.locator('tbody tr');
  await expect(periods).toHaveCount(12);
  await expect(periods.first().locator('td').nth(0)).toHaveText('2026-01');
  await expect(periods.first().locator('td').nth(2)).toHaveText(/100[.,]00/);
  await expect(periods.last().locator('td').nth(3)).toHaveText(/0[.,]00/);

  const reloaded = waitForInteractiveRender(page);
  await page.reload();
  await reloaded;
  await expect(page.getByRole('row').filter({ hasText: code })).toHaveCount(1);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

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
