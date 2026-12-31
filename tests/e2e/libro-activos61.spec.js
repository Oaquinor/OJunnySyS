const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ viewport: { width: 1366, height: 850 }, hasTouch: true });
test.describe.configure({ timeout: 125_000 });
const key = () => randomUUID().slice(0, 8).toUpperCase();
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const region = (page, name) => page.getByRole('region', { name, exact: true });
const fill = async (scope, name, value) => {
  const input = scope.getByLabel(name, { exact: true });
  await input.fill(value);
  await input.blur();
};
async function mobile(page) {
  await page.setViewportSize({ width: 390, height: 844 });
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth &&
    [...document.querySelectorAll('.oj-assets .button, .oj-assets-pane')]
      .every(el => el.scrollWidth <= el.clientWidth + 1))).toBe(true);
}
test.beforeEach(async ({ baseURL, context }) => {
  const base = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(base.hostname);
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === base.origin
    ? route.continue() : route.abort());
});

test('Activos busca y edita una ficha propia y revisa una propuesta equilibrada sin autorizar la base', async ({ page, baseURL }, info) => {
  await openLocalWorkspace(page, baseURL, '/app/accounting');
  const id = key();
  const cost = '6G-' + id;
  const contra = '1D-' + id;
  const catalog = page.locator('#catalogo');
  for (const [code, name, type] of [[cost, 'Uso local', 'Expense'], [contra, 'Acumulada local', 'Asset']]) {
    await fill(catalog, 'Código', code);
    await fill(catalog, 'Nombre', name);
    await catalog.getByLabel('Tipo').selectOption(type);
    await button(catalog, 'Agregar cuenta').click();
    await expect(catalog.locator('tbody tr').filter({ hasText: code })).toContainText(name);
  }
  await Promise.all([waitForInteractiveRender(page), page.goto('/app/accounting/fixed-assets')]);
  const code = 'AF-' + id;
  const form = region(page, 'Ficha de activo');
  for (const [label, value] of [['Código', code], ['Categoría', 'Herramientas'], ['Nombre', 'Taladro ' + id],
    ['Fecha de adquisición', '2026-01-15'], ['Vida útil estimada (meses)', '12'], ['Costo registrado', '1260'],
    ['Valor residual estimado', '60'], ['Ubicación', 'Almacén ' + id]]) await fill(form, label, value);
  await button(form, 'Guardar activo').click();
  await expect(page.getByRole('status').filter({ hasText: 'Activo registrado.' })).toBeVisible();
  const list = region(page, 'Listado de activos');
  const row = list.locator('tr[data-asset="' + code + '"]');
  const search = async term => {
    await list.getByLabel('Buscar activos').fill(term);
    await button(list, 'Buscar').click();
  };
  await search(code + '-AUSENTE');
  await expect(list.getByText(/Ningún activo coincide/)).toBeVisible();
  await expect(row).toHaveCount(0);
  await search(code);
  await expect(row).toContainText('Taladro ' + id);
  await expect(region(page, 'Resumen de activos').locator('dd').first()).toHaveText('1');
  await button(row, 'Editar').click();
  await expect(form.getByLabel('Código')).toHaveValue(code);
  await expect(form.getByLabel('Ubicación')).toHaveValue('Almacén ' + id);
  await fill(form, 'Ubicación', 'Borrador cancelado');
  await button(form, 'Cancelar edición').click();
  await expect(form.getByLabel('Código')).toHaveValue('');
  await button(row, 'Editar').click();
  await expect(form.getByLabel('Ubicación')).toHaveValue('Almacén ' + id);
  await fill(form, 'Ubicación', 'Taller ' + id);
  await button(form, 'Guardar cambios').click();
  await expect(row).toContainText('Taller ' + id);
  await button(row, 'Ver cálculo').click();
  const preview = region(page, 'Vista previa de depreciación');
  const approve = region(page, 'Aprobación de base contable');
  await expect(preview.locator('tbody tr')).toHaveCount(12);
  await expect(preview.locator('tbody tr').last().locator('td').last()).toHaveText(/60[.,]00/);
  const review = button(preview, 'Revisar propuesta');
  await expect(review).toBeDisabled();
  const month = preview.getByRole('combobox', { name: 'Período', exact: true });
  await month.selectOption({ label: '2026-02' });
  await preview.getByRole('combobox', { name: 'Cuenta de gasto', exact: true }).selectOption({ label: cost + ' · Uso local' });
  await preview.getByRole('combobox', { name: 'Cuenta de depreciación acumulada', exact: true }).selectOption({ label: contra + ' · Acumulada local' });
  await review.click();
  const proposal = region(page, 'Propuesta no contabilizada');
  await expect(proposal).toContainText('Período 2026-02');
  await expect(proposal).toContainText('Débito · ' + cost);
  await expect(proposal).toContainText('Crédito · ' + contra);
  await expect(proposal.locator(':scope > div > strong')).toHaveText([/^100[.,]00$/, /^100[.,]00$/]);
  await expect(button(approve, 'Autorizar base sin contabilizar')).toBeDisabled();
  await preview.screenshot({ path: info.outputPath('activos-propuesta.png'), animations: 'disabled' });
  await mobile(page);
  await proposal.screenshot({ path: info.outputPath('activos-propuesta-390.png'), animations: 'disabled' });
  await month.selectOption({ label: '2026-03' });
  await expect(proposal).toHaveCount(0);
});

test('Perfiles guarda y recupera clasificación y tasa y conserva el perfil al desactivar y reactivar', async ({ page, baseURL }, info) => {
  await openLocalWorkspace(page, baseURL, '/app/settings/taxes');
  const code = 'TX-' + key();
  const name = 'Ensayo ' + code;
  const form = region(page, 'Ficha del perfil');
  const list = region(page, 'Perfiles de impuesto');
  const row = list.locator('article[data-profile="' + code + '"]');
  const rate = form.getByLabel('Tasa (%)');
  const indicator = form.getByLabel('Clasificación DGII');
  await fill(form, 'Código interno', code);
  await fill(form, 'Nombre visible', name);
  await indicator.selectOption({ label: 'ITBIS 18 %' });
  await expect(rate).toHaveValue('18');
  await button(form, 'Crear perfil').click();
  await expect(row.locator('.oj-tax-rate')).toHaveText('18 %');
  await list.getByLabel('Buscar perfil').fill(code);
  await button(row, 'Editar ' + name).click();
  await expect(form.getByLabel('Código interno')).toBeDisabled();
  await expect(indicator.locator('option:checked')).toHaveText('ITBIS 18 %');
  await indicator.selectOption({ label: 'Exento' });
  await expect(rate).toHaveValue('0');
  await button(form, 'Cancelar edición').click();
  await expect(form.getByLabel('Código interno')).toHaveValue('');
  await expect(row).toContainText('ITBIS 18 %');
  await button(row, 'Editar ' + name).click();
  await indicator.selectOption({ label: 'ITBIS 16 %' });
  await expect(rate).toHaveValue('16');
  await button(form, 'Guardar cambios').click();
  await expect(row.locator('.oj-tax-rate')).toHaveText('16 %');
  await button(row, 'Desactivar').click();
  await expect(row.getByText('Inactivo', { exact: true })).toBeVisible();
  await Promise.all([waitForInteractiveRender(page), page.reload()]);
  await list.getByLabel('Buscar perfil').fill(code);
  const state = list.getByLabel('Estado');
  await state.selectOption('active');
  await expect(list.getByText(/Ningún perfil coincide/)).toBeVisible();
  await state.selectOption('inactive');
  await expect(row).toContainText('ITBIS 16 %');
  await button(row, 'Activar').click();
  await expect(row).toHaveCount(0);
  await state.selectOption('active');
  await expect(row.getByText('Activo', { exact: true })).toBeVisible();
  await mobile(page);
  await row.screenshot({ path: info.outputPath('impuesto-390.png'), animations: 'disabled' });
});
