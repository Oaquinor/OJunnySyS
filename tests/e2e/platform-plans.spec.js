const { test, expect } = require('@playwright/test');

test('plataforma crea un plan de catálogo y lo asigna al activar una empresa', async ({ page }) => {
  await page.goto('/account/login?returnUrl=%2Fapp');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app$/);
  await page.goto('/platform/tenants');

  await expect(page.getByRole('heading', { name: 'Empresas y accesos' })).toBeVisible();
  const createPlanForm = page.locator('form[action="/platform/plans"]').last();
  await createPlanForm.locator('[name="Code"]').fill('e2e-retail');
  await createPlanForm.locator('[name="Name"]').fill('Comercial E2E');
  await createPlanForm.locator('[name="MonthlyPrice"]').fill('1499.95');
  await createPlanForm.locator('[name="CurrencyCode"]').fill('DOP');
  await createPlanForm.getByRole('button', { name: 'Crear plan' }).click();

  await expect(page.getByRole('status')).toHaveText('El plan Comercial E2E quedó guardado en el catálogo.');
  await expect(page.locator('option[value="e2e-retail"]')).toHaveText(/Comercial E2E.*1,499\.95/);

  const tenantRow = page.locator('tbody tr').first();
  await tenantRow.locator('select[name="planCode"]').selectOption('e2e-retail');
  await tenantRow.locator('form[action*="/status"] button[type="submit"]').first().click();
  await expect(page.getByRole('status')).toHaveText('Empresa activada con el plan e2e-retail.');
  await expect(tenantRow).toContainText('Comercial E2E');
  await expect(tenantRow).toContainText('Activa');
});
