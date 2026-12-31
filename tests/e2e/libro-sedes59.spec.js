const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
test.describe.configure({ timeout: 170_000 });
const button = (root, name) => root.getByRole('button', { name, exact: true });
const label = (root, name) => root.getByLabel(name, { exact: true });
const row = (page, value) => page.getByRole('row').filter({ has: page.getByText(value, { exact: true }) });
const key = () => randomUUID().slice(0, 8).toUpperCase();
const reload = page => Promise.all([waitForInteractiveRender(page), page.reload()]);
const warehousePage = '/app/inventory/warehouses';
const registerPage = '/app/pos/registers';
const paymentPage = '/app/settings/payments';

test.beforeEach(async ({ page, baseURL }) => {
  const origin = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(origin.hostname);
  await page.context().route(/^https?:/, route => new URL(route.request().url()).origin === origin.origin
    ? route.continue() : route.abort());
});

async function size(page, width) {
  await page.setViewportSize({ width, height: 844 });
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(1);
}

async function warehouse(page, code, name) {
  const form = page.locator('form').filter({ has: button(page, 'Crear almacén') });
  await label(form, 'Código').fill(code);
  await label(form, 'Nombre visible').fill(name);
  await button(form, 'Crear almacén').click();
  await expect(row(page, code)).toContainText(name);
  await expect(button(row(page, code), 'Desactivar')).toBeEnabled();
}

test('Almacenes conserva el alta al cancelar una edición y persiste nombre y estado propios', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, warehousePage);
  await size(page, 390);
  const code = 'AL' + key();
  const name = 'Depósito ' + code;
  const renamed = 'Depósito norte ' + code;
  await warehouse(page, code, name);
  await page.getByLabel('Buscar almacén por nombre o código').fill(code);
  const target = row(page, code);
  const create = page.locator('form').filter({ has: button(page, 'Crear almacén') });
  const edit = page.locator('form').filter({ has: button(page, 'Guardar nombre') });
  await label(create, 'Código').fill('PEND-' + code);
  await button(target, 'Editar nombre').click();
  await expect(label(edit, 'Nombre visible')).toHaveValue(name);
  await page.screenshot({path:test.info().outputPath('almacen-390.png'),fullPage:true,animations:'disabled'});
  await label(edit, 'Nombre visible').fill('No guardar ' + code);
  await button(edit, 'Cancelar').click();
  await expect(target).toContainText(name);
  await expect(label(create, 'Código')).toHaveValue('PEND-' + code);
  await button(target, 'Editar nombre').click();
  await expect(label(edit, 'Nombre visible')).toHaveValue(name);
  await label(edit, 'Nombre visible').fill(renamed);
  await button(edit, 'Guardar nombre').click();
  await expect(target).toContainText(renamed);
  await size(page, 1366);
  await button(target, 'Desactivar').click();
  await expect(target).toContainText('Inactivo');
  await button(target, 'Activar').click();
  await expect(button(target, 'Desactivar')).toBeEnabled();
  await reload(page);
  await expect(target).toContainText(renamed);
  await expect(target).toContainText('Activo');
  await button(target, 'Desactivar').click();
  await expect(target).toContainText('Inactivo');
});

test('Terminal propia enlaza impresión y bancos sin perder el borrador y permite cancelar y reactivar', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, warehousePage);
  const id = key();
  const location = 'Punto ' + id;
  const code = 'TP' + id;
  const name = 'Mostrador ' + id;
  await warehouse(page, 'DP' + id, location);
  await Promise.all([waitForInteractiveRender(page), page.goto(registerPage)]);
  const create = page.locator('form').filter({ has: button(page, 'Crear terminal') });
  await label(create, 'Código').fill(code);
  await label(create, 'Nombre visible').fill(name);
  await create.getByLabel('Almacén').selectOption({ label: location });
  await expect(create.getByLabel('Almacén').locator('option:checked')).toHaveText(location);
  await button(create, 'Crear terminal').click();
  const target = row(page, code);
  await expect(target).toContainText(location);
  await expect(target).toContainText(name);
  await size(page, 390);
  await page.getByLabel('Buscar terminal por nombre o código').fill(code);
  await button(target, 'Configurar ' + name).click();
  const edit = page.locator('form').filter({ has: button(page, 'Guardar configuración') });
  await expect(label(edit, 'Nombre visible')).toHaveValue(name);
  for(const width of [390,1366]) {
    await size(page,width);
    await expect(edit.locator('details.terminal-options[open]')).toHaveCount(0);
    await edit.screenshot({path:test.info().outputPath('terminal-config-'+width+'.png'),animations:'disabled'});
  }
  await label(edit, 'Nombre visible').fill('Temporal ' + id);
  await size(page, 320);
  const options = edit.locator('details.terminal-options');
  await expect(options).toHaveCount(4);
  for (const item of await options.all()) {
    const title=item.locator('summary');
    expect((await title.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await title.press('Enter');
    await expect(item.locator('fieldset')).toBeVisible();
    if (await item.locator('.terminal-folios').count()) {
      await expect(item.locator('.terminal-folios dd')).toHaveCount(4);
      expect(await item.locator('.terminal-folios').evaluate(el => el.scrollWidth-el.clientWidth)).toBeLessThanOrEqual(1);
    }
    await expect(label(edit,'Nombre visible')).toHaveValue('Temporal '+id);
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    await title.press('Enter');
    await expect(item.locator('fieldset')).toBeHidden();
  }
  await edit.getByText('Datos del recibo',{exact:true}).click();
  await edit.getByText('Cuentas por medio de pago',{exact:true}).click();
  for (const [link, path, heading] of [
    ['Diseño, márgenes y tipografía generales', '/app/settings#receipt-design', 'Diseñador de impresión'],
    ['Configura una cuenta', '/app/banking#cuentas-bancarias', 'Cuentas bancarias'],
  ]) {
    const [other] = await Promise.all([page.context().waitForEvent('page'), edit.getByRole('link', { name: link, exact: true }).click()]);
    try {
      await expect(other).toHaveURL(path);
      await expect(other.getByRole('heading', { name: heading, exact: true })).toBeVisible();
    } finally { await other.close(); }
    await expect(label(edit, 'Nombre visible')).toHaveValue('Temporal ' + id);
  }
  await button(edit, 'Cancelar').click();
  await expect(edit).toHaveCount(0);
  await button(target, 'Configurar ' + name).click();
  await expect(label(edit, 'Nombre visible')).toHaveValue(name);
  await button(edit, 'Cancelar').click();
  await size(page, 1366);
  await button(target, 'Desactivar').click();
  await expect(target).toContainText('Inactivo');
  await button(target, 'Activar').click();
  await expect(button(target, 'Desactivar')).toBeEnabled();
  await reload(page);
  await expect(target).toContainText('Activo');
  await expect(target).toContainText(location);
  await button(target, 'Desactivar').click();
  await expect(target).toContainText('Inactivo');
});

test('Medios de pago guarda una referencia sin descartar los otros cambios pendientes', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, paymentPage);
  const id = key();
  const names = ['Local A ' + id, 'Local B ' + id];
  const create = page.locator('form').filter({ has: button(page, 'Agregar medio') });
  const method = name => page.locator('form').filter({ has: button(page, 'Guardar cambios de ' + name) });
  for (const name of names) {
    await label(create, 'Nombre').fill(name);
    await create.getByLabel('Clasificación').selectOption('Transfer');
    await button(create, 'Agregar medio').click();
    await expect(method(name)).toBeVisible();
  }
  await size(page, 390);
  await page.getByLabel('Buscar medio por nombre o código').fill(id);
  const [first, second] = names.map(method);
  await label(first, 'Instrucciones').fill('Borrador ' + id);
  await label(first, 'Instrucciones').blur();
  await expect(first.getByText('Sin guardar', { exact: true })).toBeVisible();
  await expect(label(first, 'Activo para ' + names[0])).toBeDisabled();
  await label(second, 'Cuenta / referencia').fill('QA-' + id);
  await label(second, 'Cuenta / referencia').blur();
  await button(second, 'Guardar cambios de ' + names[1]).click();
  await expect(page.getByText('Medio de pago actualizado.', { exact: true })).toBeVisible();
  await expect(label(first, 'Instrucciones')).toHaveValue('Borrador ' + id);
  await expect(second.getByText('Sin guardar', { exact: true })).toHaveCount(0);
  for(const width of [390,1366]) {
    await size(page,width);
    await first.screenshot({path:test.info().outputPath('medio-borrador-'+width+'.png'),animations:'disabled'});
  }
  await button(first, 'Guardar cambios de ' + names[0]).click();
  await expect(label(first, 'Activo para ' + names[0])).toBeEnabled();
  await reload(page);
  await size(page, 1366);
  await expect(label(first, 'Instrucciones')).toHaveValue('Borrador ' + id);
  await expect(label(second, 'Cuenta / referencia')).toHaveValue('QA-' + id);
  for (const name of names) {
    const active = label(method(name), 'Activo para ' + name);
    await active.uncheck();
    await expect(active).toBeEnabled();
    await expect(active).not.toBeChecked();
  }
});
