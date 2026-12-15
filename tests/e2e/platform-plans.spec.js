const { test, expect } = require('@playwright/test');

test('plataforma crea un plan de catálogo y lo asigna al activar una empresa', async ({ page }) => {
  test.setTimeout(120_000);
  await page.goto('/account/login?returnUrl=%2Fapp');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app$/);
  const catalog = await (await page.request.get('/api/v1/products/catalog?page=1&pageSize=1')).json();
  const productLimit = catalog.totalCount;
  await page.goto('/platform/tenants');

  await expect(page.getByRole('heading', { name: 'Empresas y accesos' })).toBeVisible();
  const tenantRow = page.locator('tbody tr').filter({ hasText: '/ojunny-demo' });
  await expect(tenantRow).toHaveCount(1);
  const userLimit = Math.max(1, Number((await tenantRow.locator('td').nth(3).innerText()).trim()));
  const planCode = `e2e-retail-${Date.now().toString(36)}`;
  const productSku = `PLAN-LIMIT-${Date.now().toString(36)}`;
  const createPlanForm = page.locator('form[action="/platform/plans"]').last();
  await createPlanForm.locator('[name="Code"]').fill(planCode);
  await createPlanForm.locator('[name="Name"]').fill('Comercial E2E');
  await createPlanForm.locator('[name="MonthlyPrice"]').fill('1499.95');
  await createPlanForm.locator('[name="CurrencyCode"]').fill('DOP');
  await createPlanForm.locator('[name="MaxUsers"]').fill(String(userLimit));
  await createPlanForm.locator('[name="MaxProducts"]').fill(String(productLimit));
  await createPlanForm.getByRole('button', { name: 'Crear plan' }).click();

  await expect(page.getByRole('status')).toHaveText('El plan Comercial E2E quedó guardado en el catálogo.');

  await expect(tenantRow.locator(`select[name="planCode"] option[value="${planCode}"]`)).toHaveText(/Comercial E2E.*1,499\.95/);
  await tenantRow.locator('select[name="planCode"]').selectOption(planCode);
  await tenantRow.locator('form[action*="/status"] button[type="submit"]').first().click();
  await expect(tenantRow.locator('td').nth(2)).toContainText('Comercial E2E');
  await expect(tenantRow).toContainText('Activa');
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Empresas y accesos' })).toBeVisible();
  const persistedTenantRow = page.locator('tbody tr').filter({ hasText: '/ojunny-demo' });
  await expect(persistedTenantRow.locator('td').nth(2)).toContainText('Comercial E2E');
  await expect(persistedTenantRow).toContainText('Activa');

  const productCreation = await page.request.post('/api/v1/products', {
    data: { sku: productSku, name: 'No debe agregarse', category: 'Accesorios', unitPrice: 10, stockOnHand: 0, barcode: null },
  });
  expect(productCreation.status()).toBe(400);
  expect(await productCreation.text()).toContain(`El plan permite ${productLimit} productos`);

  const usersPageInteractive = waitForInteractiveRender(page);
  await page.goto('/app/users');
  await usersPageInteractive;
  await page.getByRole('button', { name: /Agregar usuario/ }).click();
  await page.getByLabel('Nombre completo').fill('Usuario sobre límite');
  await page.getByLabel('Correo electrónico').fill(`sobre-limite-${Date.now().toString(36)}@ojunny.test`);
  await page.getByRole('button', { name: 'Enviar invitación' }).click();
  await expect(page.getByRole('alert')).toContainText(`El plan permite ${userLimit} cuentas activas`);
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
