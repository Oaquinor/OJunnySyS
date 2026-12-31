const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ viewport: { width: 1366, height: 820 }, hasTouch: true });
test.describe.configure({ timeout: 110_000 });
const centers = '/app/accounting/cost-centers';
const budgets = '/app/accounting/budgets';
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const link = (scope, name) => scope.getByRole('link', { name, exact: true });
const token = () => randomUUID().slice(0, 8).toUpperCase();

test.beforeEach(async ({ baseURL, context }) => {
  const origin = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(origin.hostname);
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === origin.origin
    ? route.continue() : route.abort());
});

async function open(page, path) {
  await Promise.all([waitForInteractiveRender(page), page.goto(path)]);
  await expect(page).toHaveURL(path);
}
async function fill(input, value) {
  await input.fill(value);
  await input.blur();
}
async function createCenter(page, id) {
  const code = 'CT-' + id;
  const name = 'Área de prueba ' + id;
  const form = page.locator('.oj-plan-editor');
  await fill(form.getByLabel('Código'), code);
  await fill(form.getByLabel('Nombre'), name);
  await fill(form.getByLabel('Descripción opcional'), 'Operación local');
  await button(form, 'Crear centro').click();
  const row = page.locator('article[data-center="' + code + '"]');
  await expect(row.getByRole('heading')).toHaveText(name);
  await expect(row).toContainText('Operación local');
  await expect(row.getByText('Activo', { exact: true })).toBeVisible();
  return { form, row, code, name };
}
async function fit(page) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth &&
    [...document.querySelectorAll('.oj-plan article, .oj-plan dd, .oj-plan button')].every(el =>
      el.scrollWidth <= el.clientWidth + 1))).toBe(true);
}

test('Centros conserva el código al editar y refleja la disponibilidad en planificación y terminales', async ({ page, baseURL }, info) => {
  await openLocalWorkspace(page, baseURL, centers);
  const id = token();
  const { form, row, code, name } = await createCenter(page, id);
  const field = form.getByLabel('Nombre');
  const renamed = 'Sucursal de prueba ' + id;
  await button(row, 'Editar ' + name).click();
  await expect(form.getByLabel('Código')).toHaveValue(code);
  await expect(form.getByLabel('Código')).toBeDisabled();
  await expect(field).toHaveValue(name);
  await fill(field, 'Borrador que se cancela');
  await button(form, 'Cancelar').click();
  await expect(field).toHaveValue('');
  await expect(row.getByRole('heading')).toHaveText(name);
  await button(row, 'Editar ' + name).click();
  await fill(field, renamed);
  await button(form, 'Guardar cambios').click();
  await expect(row.getByRole('heading')).toHaveText(renamed);
  await button(row, 'Desactivar ' + renamed).click();
  await expect(row.getByText('Inactivo', { exact: true })).toBeVisible();
  await expect(row.getByRole('link')).toHaveCount(0);
  await open(page, budgets);
  const options = page.locator('.oj-plan-editor option').filter({ hasText: code });
  await expect(button(page, 'Guardar presupuesto')).toBeEnabled();
  await expect(options).toHaveCount(0);
  await open(page, centers);
  const filter = page.getByRole('combobox', { name: 'Estado', exact: true });
  await page.getByLabel('Buscar centro').fill(code);
  await filter.selectOption('active');
  await expect(row).toHaveCount(0);
  await expect(page.getByText('Ningún centro coincide con la búsqueda y el estado.')).toBeVisible();
  await filter.selectOption('inactive');
  await button(row, 'Activar ' + renamed).click();
  await expect(row).toHaveCount(0);
  await filter.selectOption('active');
  await expect(row.getByText('Activo', { exact: true })).toBeVisible();
  await page.setViewportSize({ width: 390, height: 844 });
  await fit(page);
  await row.screenshot({ path: info.outputPath('centro-390.png'), animations: 'disabled' });
  await link(page, 'Configurar terminales').click();
  await expect(page).toHaveURL('/app/pos/registers');
  await expect(page.getByRole('heading', { name: 'Sucursales y terminales', exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Terminales configurados', exact: true })).toBeVisible();
  await open(page, budgets);
  await expect(options).toContainText(renamed);
});

test('Presupuestos enlaza un centro activo con una cuenta de gasto y permite ajustar y quitar solo su asignación', async ({ page, baseURL }, info) => {
  await openLocalWorkspace(page, baseURL, '/app/accounting');
  const id = token();
  const accountCode = '6G-' + id;
  const catalog = page.locator('#catalogo');
  await fill(catalog.getByLabel('Código'), accountCode);
  await fill(catalog.getByLabel('Nombre'), 'Gasto local ' + id);
  await catalog.getByLabel('Tipo').selectOption('Expense');
  await button(catalog, 'Agregar cuenta').click();
  await expect(catalog.locator('tbody tr').filter({ hasText: accountCode })).toContainText('Gasto local ' + id);
  await open(page, centers);
  const { row, code, name } = await createCenter(page, id);
  await link(row, 'Presupuestar ' + name).click();
  await expect(page).toHaveURL(/\/app\/accounting\/budgets\?center=[\da-f-]{36}$/);
  const href = new URL(page.url());
  const centerId = href.searchParams.get('center');
  const editor = page.locator('.oj-plan-editor');
  const center = editor.getByLabel('Centro de costo');
  const account = editor.getByLabel('Cuenta de gasto');
  const amount = editor.getByLabel('Monto planificado');
  const month = editor.getByLabel('Mes', { exact: true });
  const from = page.getByLabel('Desde el mes');
  const to = page.getByLabel('Hasta el mes');
  const query = button(page, 'Consultar período');
  const applied = page.locator('#oj-plan-applied');
  await expect(center).toHaveValue(centerId);
  await expect(center.locator('option:checked')).toContainText(code);
  const current = await from.inputValue();
  const next = new Date(current + '-01T00:00:00Z');
  next.setUTCMonth(next.getUTCMonth() + 1);
  const following = next.toISOString().slice(0, 7);
  await account.selectOption({ label: accountCode + ' · Gasto local ' + id });
  await fill(amount, '725.50');
  await button(editor, 'Guardar presupuesto').click();
  const allocation = page.locator('article[data-allocation]').filter({ hasText: accountCode }).filter({ hasText: code });
  const numbers = allocation.locator('dd');
  await expect(numbers).toHaveText(['RD$725.50', 'RD$0.00', 'RD$0.00', 'RD$725.50']);
  const title = await applied.innerText();
  await fill(from, following);
  await expect(page.getByText('Período pendiente de consulta')).toBeVisible();
  await expect(applied).toHaveText(title);
  await query.click();
  await expect(page.getByRole('alert').filter({ hasText: 'hasta 12 meses' })).toBeVisible();
  await expect(numbers.last()).toHaveText('RD$725.50');
  await fill(to, following);
  await query.click();
  await expect(applied).not.toHaveText(title);
  await expect(allocation).toHaveCount(0);
  await fill(from, current);
  await fill(to, current);
  await query.click();
  await expect(applied).toHaveText(title);
  await button(allocation, 'Ajustar').click();
  await expect(amount).toHaveValue(/^725\.50?$/);
  for (const fixed of [center, account, month]) await expect(fixed).toBeDisabled();
  await fill(amount, '99');
  await button(editor, 'Cancelar').click();
  await expect(month).toBeEnabled();
  await expect(numbers.first()).toHaveText('RD$725.50');
  await button(allocation, 'Ajustar').click();
  await expect(amount).toHaveValue(/^725\.50?$/);
  await fill(amount, '810.25');
  await button(editor, 'Guardar ajuste').click();
  await expect(numbers).toHaveText(['RD$810.25', 'RD$0.00', 'RD$0.00', 'RD$810.25']);
  await fit(page);
  await page.screenshot({ path: info.outputPath('presupuesto-1366.png'), animations: 'disabled' });
  await page.setViewportSize({ width: 390, height: 844 });
  await fit(page);
  await allocation.screenshot({ path: info.outputPath('presupuesto-390.png'), animations: 'disabled' });
  for (const confirm of [false, true]) {
    const dialog = page.waitForEvent('dialog').then(async d => {
      const valid = d.type() === 'confirm' && d.message().includes(accountCode) && d.message().includes(name);
      if (confirm && valid) await d.accept();
      else await d.dismiss();
      expect(valid).toBe(true);
    });
    await Promise.all([dialog, button(allocation, 'Quitar').click()]);
    if (!confirm) await expect(numbers.first()).toHaveText('RD$810.25');
  }
  await expect(page.getByText('Asignación de presupuesto quitada.')).toBeVisible();
  await expect(allocation).toHaveCount(0);
  await open(page, budgets);
  await expect(applied).toHaveText(title);
  await expect(allocation).toHaveCount(0);
});
