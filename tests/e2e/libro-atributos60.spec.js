const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
test.describe.configure({ timeout: 180_000 });
const button = (root, name) => root.getByRole('button', { name, exact: true });
const key = () => randomUUID().slice(0, 9).toUpperCase();
const defs = '/app/settings/custom-fields';
const open = (page, path) => Promise.all([waitForInteractiveRender(page), page.goto(path)]);
const fields = page => page.getByRole('region', { name: 'Información adicional', exact: true });
const ownField = (page, name) => page.locator('#custom-fields-form').getByLabel(name);
const definition = (catalog, name) => catalog.locator('article').filter({
  has: catalog.getByRole('heading', { name, exact: true }),
});

test.beforeEach(async ({ page, baseURL }) => {
  const target = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(target.hostname);
  await page.context().route(/^https?:/, route => new URL(route.request().url()).origin === target.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, '/app/products');
});

async function configure(page, type, name) {
  const [catalog] = await Promise.all([
    page.context().waitForEvent('page'),
    fields(page).getByRole('link', { name: 'Configurar atributos', exact: true }).click(),
  ]);
  await expect(catalog).toHaveURL(defs + '?section=' + type);
  await expect(catalog.getByRole('heading', { name: 'Atributos personalizados', exact: true })).toBeVisible();
  // Esperar el circuito interactivo del formulario de la nueva pestaña.
  await open(catalog, defs + '?section=' + type);
  const form = catalog.locator('form').filter({ has: button(catalog, 'Crear atributo') });
  await expect(form.getByLabel('Sección')).toHaveValue(type);
  await expect(catalog.getByLabel('Filtrar por sección')).toHaveValue(type);
  await expect(definition(catalog, name)).toHaveCount(0);
  await form.getByLabel('Nombre del campo').fill(name);
  await form.getByLabel('Tipo de dato').selectOption(type === 'Customer' ? 'Choice' : 'Number');
  if (type === 'Customer') {
    const choices = form.getByLabel('Opciones, una por línea');
    await choices.fill('Norte\nnorte');
    await expect(form.getByText(/Hay opciones repetidas/)).toBeVisible();
    await button(form, 'Crear atributo').click();
    await expect(catalog.getByRole('alert').filter({ hasText: /opciones únicas/ })).toBeVisible();
    await expect(definition(catalog, name)).toHaveCount(0);
    await choices.fill('Norte\nSur');
    await expect(form.getByText(/2 de 30 opciones/)).toBeVisible();
  }
  // Opcional para que las demás altas de ensayo no dependan de esta prueba.
  await expect(form.getByLabel('Campo obligatorio')).not.toBeChecked();
  await button(form, 'Crear atributo').click();
  await expect(button(definition(catalog, name), 'Desactivar')).toBeVisible();
  await expect(form.getByLabel('Sección')).toHaveValue(type);
  await button(fields(page), 'Actualizar atributos').click();
  await expect(ownField(page, name)).toBeVisible();
  return catalog;
}

async function toggle(catalog, name, active) {
  const own = definition(catalog, name);
  await button(own, active ? 'Reactivar' : 'Desactivar').click();
  await expect(button(own, active ? 'Desactivar' : 'Reactivar')).toBeEnabled();
}

async function widths(page,entity) {
  for (const width of [320, 390, 768, 1366]) {
    await page.setViewportSize({ width, height: 844 });
    await expect.poll(() => fields(page).evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
    if(width===390||width===320) {
      const pairs=fields(page).locator('.custom-data-tools');
      await expect(pairs).toHaveCount(2);
      for (const pair of await pairs.all()) {
        const sizes=await pair.locator('.button').evaluateAll(bs=>bs.map(b=>b.getBoundingClientRect()).map(r=>[r.y,r.width,r.height]));
        expect(sizes).toHaveLength(2);
        expect(Math.abs(sizes[0][0]-sizes[1][0])).toBeLessThan(1);
        expect(Math.abs(sizes[0][1]-sizes[1][1])).toBeLessThan(1);
        expect(Math.min(sizes[0][2],sizes[1][2])).toBeGreaterThanOrEqual(44);
      }
    }
    if(width===390||width===1366) await fields(page).screenshot({path:test.info().outputPath(entity+'-'+width+'.png'),animations:'disabled'});
  }
}

test('Atributos de cliente valida opciones y recupera el valor al reactivar su campo', async ({ page }) => {
  const code = key();
  const name = 'Zona QA ' + code;
  const created = await page.request.post('/api/v1/customers', { maxRedirects: 0, data: {
    firstName: 'Prueba ' + code, lastName: 'Atributo', email: 'campo-' + code + '@example.test', phone: '8095550144',
  } });
  expect(created.status()).toBe(201);
  const customer = await created.json();
  const path = '/app/customers/' + customer.id;
  await open(page, path);
  const catalog = await configure(page, 'Customer', name);
  const field = ownField(page, name);
  const editor = fields(page);
  try {
    await field.selectOption('Sur');
    await expect(editor).toContainText('1 cambio sin guardar');
    await expect(button(editor, 'Actualizar atributos')).toBeDisabled();
    await button(editor, 'Deshacer atributos').click();
    await expect(field).toHaveValue('');
    await field.selectOption('Norte');
    await button(editor, 'Guardar atributos').click();
    await expect(editor).toContainText('Los atributos personalizados se guardaron.');
    await open(page, path);
    await expect(field).toHaveValue('Norte');
    await expect(button(editor, 'Guardar atributos')).toBeDisabled();
    await expect(editor).toContainText('1 de 1 con valor');
    await widths(page,'cliente-campos');
    await toggle(catalog, name, false);
    await open(page, path);
    await expect(button(editor, 'Actualizar atributos')).toBeEnabled();
    await expect(field).toHaveCount(0);
    await toggle(catalog, name, true);
    await button(editor, 'Actualizar atributos').click();
    await expect(field).toHaveValue('Norte');
  } finally {
    if (await button(definition(catalog, name), 'Desactivar').isVisible()) await toggle(catalog, name, false);
    await catalog.close();
  }
});

test('Atributos de producto conserva un decimal y separa el borrador general del artículo', async ({ page }) => {
  const code = key();
  const sku = 'CA-' + code;
  const name = 'Longitud QA ' + code;
  const product = 'Pieza ' + code;
  const created = await page.request.post('/api/v1/products', { maxRedirects: 0, data: {
    sku, name: product, category: 'Ensayo', unitPrice: 100, stockOnHand: 0, initialUnitCost: 20, taxRateOverride: 0,
  } });
  expect(created.status()).toBe(201);
  async function edit() {
    await open(page, '/app/products');
    await page.getByPlaceholder('Buscar producto, SKU, barras o variante…').fill(sku);
    const own = page.getByRole('row').filter({ has: page.getByRole('cell', { name: sku, exact: true }) });
    await button(own, 'Editar').click();
    await expect(page.getByPlaceholder('Nombre del producto')).toHaveValue(product);
  }
  await edit();
  const catalog = await configure(page, 'Product', name);
  try {
    const field = ownField(page, name);
    const main = page.getByPlaceholder('Nombre del producto');
    await field.pressSequentially('3.625', {delay: 75});
    await expect(button(fields(page), 'Guardar atributos')).toBeEnabled();
    await field.blur();
    await main.fill(product + ' borrador');
    await main.blur();
    await expect(field).toHaveValue('3.625');
    await button(fields(page), 'Guardar atributos').click();
    await expect(fields(page)).toContainText('Los atributos personalizados se guardaron.');
    await expect(main).toHaveValue(product + ' borrador');
    await widths(page,'producto-campos');
    await edit();
    await expect(field).toHaveValue('3.625');
    await expect(main).toHaveValue(product);
  } finally {
    await toggle(catalog, name, false);
    await catalog.close();
  }
});
