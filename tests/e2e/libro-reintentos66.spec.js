const { test, expect } = require('@playwright/test');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');
const { trial } = require('./libro-trial66');

test.use({ trace: 'off', video: 'off', screenshot: 'off', serviceWorkers: 'block' });
test.skip(process.env.OJ66_FIXTURE !== '1' || !process.env.OJ66_RUN?.startsWith('retry66-'),
  'Solo en el corredor de reintentos con su propia base efímera y un único worker.');
const button = (scope, name = 'Reintentar') => scope.getByRole('button', { name, exact: true });

test.beforeEach(async ({ context, baseURL }, info) => {
  expect(info.config.workers).toBe(1);
  await context.route('**/*', route => new URL(route.request().url()).origin === baseURL
    ? route.continue() : route.abort());
});

async function failThenRetry(db, table, trigger, scope, label, message) {
  const retry = button(scope, label);
  const alert = scope.getByRole('alert').filter({ hasText: message });
  await db.withReadFailure(table, async () => {
    await trigger();
    await expect(alert).toBeVisible({ timeout: 11000 });
    await expect(retry.locator('svg[data-oj-icon="refresh"]')).toBeVisible({ timeout: 2500 });
    await expect(retry).toBeEnabled({ timeout: 2500 });
  });
  await retry.press('Enter');
  await expect(alert).toHaveCount(0);
  await expect(retry).toHaveCount(0);
}

test('A0527 · reintentar la lectura del tablero de reclutamiento', async ({ page, baseURL }) => {
  const db = trial(baseURL);
  await openLocalWorkspace(page, baseURL, '/app');
  await failThenRetry(db, 'Vacancies', () => Promise.all([
    waitForInteractiveRender(page), page.goto('/app/hr/recruitment'),
  ]), page, 'Reintentar', 'Actualiza las candidaturas antes de repetir la operación.');
  await expect(page.locator('#recruitment-positions')).toBeVisible();
  await expect(button(page.locator('#recruitment-positions'), 'Actualizar')).toBeEnabled();
});

test('A0823 · reintentar atributos en el mismo producto sin guardar', async ({ page, baseURL }) => {
  const db = trial(baseURL);
  await openLocalWorkspace(page, baseURL, '/app/products');
  const edit = button(page.locator('tbody tr'), 'Editar').first();
  await expect(edit).toBeVisible();
  const dialog = page.getByRole('dialog', { name: 'Editor de producto' });
  const sku = dialog.getByLabel('SKU', { exact: true });
  let before;
  await failThenRetry(db, 'CustomFieldDefinitions', async () => {
    await edit.click();
    before = await sku.inputValue();
    expect(before.length).toBeGreaterThan(0);
  }, dialog, 'Reintentar carga de atributos', 'No se pudieron cargar los atributos personalizados.');
  await expect(dialog.locator('#custom-fields-heading')).toHaveText('Información adicional');
  await expect(sku).toHaveValue(before);
  await expect(button(dialog, 'Actualizar atributos')).toBeEnabled();
  await button(dialog, 'Cancelar').click();
  await expect(dialog).toHaveCount(0);
});

test('A0828 · reintentar la búsqueda de clientes sin perder la consulta', async ({ page, baseURL }) => {
  const db = trial(baseURL);
  await openLocalWorkspace(page, baseURL, '/app/sales/invoices/new');
  const group = page.getByRole('group', { name: 'Buscar clientes', exact: true });
  const search = group.locator('#invoice-customer-search');
  const select = group.locator('select');
  await expect(select).toBeEnabled();
  await failThenRetry(db, 'Customers', () => search.fill('Carlos'), group, 'Reintentar',
    'No se pudo cargar clientes. Inténtalo de nuevo.');
  await expect(search).toHaveValue('Carlos');
  await expect(select).toBeEnabled();
  await expect(select.locator('option').filter({ hasText: 'Carlos' })).toHaveCount(1);
  await expect(group.getByRole('status')).toContainText('página 1 de 1');
});
