const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

test('activos fijos se registra desde la interfaz y muestra una estimación sin asiento', async ({ page }) => {
  test.setTimeout(120_000);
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

  const code = `E2E-${randomUUID().replaceAll('-', '').slice(0, 10).toUpperCase()}`;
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
  // Create explicit synthetic acquisition evidence, then approve through the actual accounting UI.
  const accountingReady = waitForInteractiveRender(page);
  await page.goto('/app/accounting');
  await accountingReady;
  const catalog = page.locator('#catalogo');
  const assetAccount = `${code}-A`, accumulated = `${code}-D`, expense = `${code}-G`, credit = `${code}-P`;
  for (const [account, label, type] of [[assetAccount, 'Equipo QA', 'Asset'], [accumulated, 'Acumulada QA', 'Asset'], [expense, 'Gasto QA', 'Expense'], [credit, 'Pasivo QA', 'Liability']]) {
    await catalog.getByLabel('Código').fill(account);
    await catalog.getByLabel('Nombre').fill(label);
    await catalog.getByLabel('Tipo').selectOption(type);
    await catalog.getByRole('button', { name: 'Agregar cuenta' }).click();
    await expect(catalog.getByRole('row').filter({ hasText: account })).toHaveCount(1);
  }
  const journalForm = page.locator('#asiento');
  await journalForm.getByLabel('Fecha').fill('2026-01-15');
  await journalForm.getByLabel('Descripción').fill(`Adquisición comprobada ${code}`);
  const lines = journalForm.locator('tbody tr');
  await lines.nth(0).locator('select').selectOption({ label: `${assetAccount} · Equipo QA` });
  await lines.nth(1).locator('select').selectOption({ label: `${credit} · Pasivo QA` });
  await lines.nth(0).locator('td').nth(2).locator('input').fill('1200');
  await lines.nth(1).locator('td').nth(3).locator('input').fill('1200');
  await journalForm.getByRole('button', { name: 'Publicar asiento' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'quedó publicado y balanceado' })).toBeVisible();

  const approvalReady = waitForInteractiveRender(page);
  await page.goto('/app/accounting/fixed-assets');
  await approvalReady;
  await page.getByRole('row').filter({ hasText: code }).getByRole('button', { name: 'Ver cálculo' }).click();
  const panel = page.getByRole('region', { name: 'Aprobación de base contable' });
  await expect(panel.getByText(/No contabiliza depreciación/)).toBeVisible();
  const evidence = panel.getByLabel('Asiento de adquisición');
  const source = evidence.locator('option').filter({ hasText: `Adquisición comprobada ${code}` });
  await expect(source).toHaveCount(1);
  await evidence.selectOption(await source.getAttribute('value'));
  await panel.getByLabel('Cuenta del activo').selectOption({ label: `${assetAccount} · Equipo QA` });
  await panel.getByLabel('Cuenta contra-activo').selectOption({ label: `${accumulated} · Acumulada QA` });
  await panel.getByLabel('Cuenta de gasto').selectOption({ label: `${expense} · Gasto QA` });
  const approve = panel.getByRole('button', { name: 'Autorizar base sin contabilizar' });
  await expect(approve).toBeDisabled();
  await panel.getByLabel('Confirmo el método lineal por mes completo.').check();
  await panel.getByLabel('Confirmo la naturaleza contra-activo de la cuenta acumulada.').check();
  await approve.click();
  await expect(panel.getByRole('status')).toContainText('Base aprobada');
  const approvalReloaded = waitForInteractiveRender(page);
  await page.reload();
  await approvalReloaded;
  await page.getByRole('row').filter({ hasText: code }).getByRole('button', { name: 'Ver cálculo' }).click();
  await expect(panel.getByRole('status')).toContainText('Base aprobada');
  await page.getByRole('row').filter({ hasText: code }).getByRole('button', { name: 'Desactivar' }).click();
  await expect(page.getByRole('alert').filter({ hasText: 'La base contable está aprobada' })).toBeVisible();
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
