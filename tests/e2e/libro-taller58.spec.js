const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ viewport: { width: 1280, height: 850 }, hasTouch: true });
test.describe.configure({ timeout: 100_000 });
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const token = () => randomUUID().slice(0, 8).toUpperCase();
const order = (page, equipment) => page.locator('button[aria-pressed]').filter({ hasText: equipment });
const detail = (page, equipment) => page.locator('fieldset').filter({ hasText: equipment });
const partPanel = page => page.getByRole('region', { name: 'Uso de repuestos' });

test.beforeEach(async ({ page, baseURL, context }) => {
  const base = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(base.hostname);
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === base.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, '/app/sales');
});

async function open(page, path) {
  await Promise.all([waitForInteractiveRender(page), page.goto(path)]);
  await expect(page).toHaveURL(path);
}

async function create(page, path, data) {
  const response = await page.request.post('/api/v1/' + path, { data, maxRedirects: 0 });
  expect(response.status()).toBe(201);
  return response.json();
}

async function contact(page, id) {
  const firstName = 'AA Ensayo ' + id;
  const { id: customerId } = await create(page, 'customers', {
    firstName, lastName: 'Local', email: 'taller-' + id + '@example.test', phone: '8095550186',
  });
  return { customerId, firstName };
}

async function fill(input, value) {
  await input.fill(value);
  await input.blur();
}

async function receive(page, customerId, equipment, issue) {
  const intake = page.locator('fieldset').filter({ hasText: 'Registrar recepción' });
  await intake.getByRole('combobox').selectOption(customerId);
  await fill(intake.getByLabel('Equipo o vehículo'), equipment);
  await fill(intake.getByLabel('Falla reportada'), issue);
  await button(intake, 'Registrar recepción').click();
  await expect(intake).toHaveCount(0);
  await expect(order(page, equipment)).toHaveAttribute('aria-pressed', 'true');
  await expect(detail(page, equipment).getByRole('heading', { level: 2 })).toHaveText(/^OT-[A-F0-9]{10} · Recibida$/);
  await expect(detail(page, equipment)).toContainText('Recepción · ' + issue);
}

test('Taller actualiza clientes al recibir dos equipos y distingue sus órdenes', async ({ page }) => {
  await open(page, '/app/workshop');
  const start = button(page, 'Nueva recepción');
  await start.click();
  const clients = page.getByRole('combobox', { name: /^Cliente/ });
  await expect(clients).toBeVisible();
  await button(page, 'Ocultar recepción').click();
  await expect(clients).toHaveCount(0);
  await start.click();
  await expect(clients).toBeVisible();
  const id = token();
  const { customerId, firstName } = await contact(page, id);
  const option = clients.locator('option[value="' + customerId + '"]');
  await expect(option).toHaveCount(0);
  await button(page, 'Actualizar').click();
  await expect(option).toContainText(firstName);
  const first = 'Bomba ' + id;
  const second = 'Motor ' + id;
  await receive(page, customerId, first, 'Fuga en junta');
  await start.click();
  await receive(page, customerId, second, 'Vibración en el eje');
  await order(page, first).click();
  await expect(order(page, first)).toHaveAttribute('aria-pressed', 'true');
  await expect(order(page, second)).toHaveAttribute('aria-pressed', 'false');
  await expect(detail(page, first)).toContainText('Recepción · Fuga en junta');
  await expect(detail(page, first)).toContainText(firstName);
  await expect(detail(page, second)).toHaveCount(0);
  const stages = page.getByRole('combobox', { name: 'Etapa', exact: true });
  await stages.selectOption({ label: 'Entregada' });
  await expect(order(page, first)).toHaveCount(0);
  await expect(detail(page, first)).toContainText('La orden abierta queda fuera de los filtros actuales.');
  await stages.selectOption({ label: 'Recibida' });
  await expect(order(page, first)).toHaveAttribute('aria-pressed', 'true');
  await expect(detail(page, first)).not.toContainText('La orden abierta queda fuera de los filtros actuales.');
});

test('Taller presupuesta y autoriza una reparación y registra repuestos y entrega sin descontar stock', async ({ page }, info) => {
  const id = token();
  const { customerId } = await contact(page, id);
  const equipment = 'Prensa ' + id;
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const part = await create(page, 'products', {
    sku: 'T58-' + id, name: 'Junta ' + id, category: 'Pruebas', unitPrice: 25,
    initialUnitCost: 10, stockOnHand: 8, taxRateOverride: 0, initialWarehouseId: registers[0].warehouseId,
  });
  const stock = async () => {
    const list = await (await page.request.get('/api/v1/products?search=' + part.sku)).json();
    return list.find(p => p.id === part.id).stockOnHand;
  };
  expect(await stock()).toBe(8);
  await open(page, '/app/workshop');
  await button(page, 'Nueva recepción').click();
  await receive(page, customerId, equipment, 'Pérdida de presión');
  const form = detail(page, equipment);
  const number = (await form.locator('h2').innerText()).split(' · ')[0];
  const stage = async name => expect(form.locator('h2')).toHaveText(number + ' · ' + name);
  await fill(form.getByLabel('Diagnóstico técnico'), 'Desgaste del sello');
  await button(form, 'Guardar diagnóstico').click();
  await stage('Diagnosticada');
  await expect(form).toContainText('Diagnóstico · Desgaste del sello');
  await fill(form.getByLabel('Trabajo propuesto'), 'Cambiar sellos');
  await fill(form.getByLabel('Mano de obra'), '90');
  const budget = form.locator('section').filter({ hasText: 'Presupuesto no fiscal' });
  const total = async amount => expect(budget).toContainText('Total estimado · RD$' + amount + '.00');
  const save = button(form, 'Guardar presupuesto');
  const add = async () => {
    await form.getByRole('combobox', { name: /^Repuesto/ }).selectOption(part.id);
    await expect(save).toBeDisabled();
    await fill(form.getByLabel('Cantidad', { exact: true }), '2');
    await button(form, 'Añadir repuesto').click();
    await expect(budget).toContainText(part.sku);
    await total(140);
  };
  await total(90);
  await add();
  await button(budget, 'Quitar').click();
  await expect(budget).not.toContainText(part.sku);
  await total(90);
  await add();
  await save.click();
  await stage('Presupuestada');
  await expect(budget).toContainText('Cambiar sellos');
  await total(140);
  await expect(button(budget, 'Quitar')).toHaveCount(0);
  await fill(form.getByLabel('Motivo de autorización interna'), 'Importe verificado');
  await button(form, 'Autorizar presupuesto').click();
  await stage('Autorizada');
  await expect(form).toContainText('Autorización interna · Importe verificado');
  const review = partPanel(page);
  await fill(review.getByLabel('Cantidad utilizada'), '1');
  await fill(review.getByLabel('Motivo de la revisión'), 'Segunda junta intacta');
  await button(review, 'Confirmar uso de repuestos').click();
  await expect(review).toContainText('Estimado 2');
  await expect(review).toContainText('Utilizado 1 · Diferencia -1');
  await expect(review.getByRole('spinbutton')).toHaveCount(0);
  await fill(form.getByLabel('Constancia de entrega'), 'Equipo probado y recibido');
  await button(form, 'Registrar entrega').click();
  await stage('Entregada');
  await open(page, '/app/workshop');
  await page.getByLabel('Buscar orden').fill(number);
  await order(page, equipment).click();
  await stage('Entregada');
  await expect(form).toContainText('Entrega · Equipo probado y recibido');
  await expect(review).toContainText('Motivo · Segunda junta intacta');
  await expect(button(form, 'Registrar entrega')).toHaveCount(0);
  await total(140);
  expect(await stock()).toBe(8);
  for(const width of [320,390,768,1366]) {
    await page.setViewportSize({width,height:870});
    const reviewToggle=review.getByText(/^Revisión registrada ·/);
    const actor=review.locator('bdi');
    await expect(actor).toBeHidden();
    await reviewToggle.press('Enter');
    await expect(actor).toBeVisible();
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    await reviewToggle.press('Enter');
    await expect(actor).toBeHidden();
    if(width===390||width===1366) await form.screenshot({ path:info.outputPath('taller-cierre-'+width+'.png'), animations:'disabled' });
  }
});

async function property(page, id) {
  await open(page, '/app/properties');
  const section = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Registrar inmueble' }) }).last();
  const code = 'LOC-' + id;
  const title = 'Local de ensayo ' + id;
  await fill(section.getByLabel('Código', { exact: true }), code);
  await fill(section.getByLabel('Nombre del inmueble'), title);
  await fill(section.getByLabel('Ubicación'), 'Zona de prueba ' + id);
  await section.getByLabel('Operación').selectOption({ label: 'Alquiler' });
  await fill(section.getByLabel('Importe de referencia'), '850.50');
  await button(section, 'Guardar inmueble').click();
  const inventory = page.getByRole('region', { name: 'Inventario de inmuebles' });
  const card = inventory.locator('article').filter({ hasText: code });
  await expect(card.getByRole('heading', { level: 3 })).toHaveText(title);
  await expect(card).toContainText(code + ' · Zona de prueba ' + id);
  await expect(card).toContainText(/Alquiler · DOP 850[.,]50/);
  await expect(card.getByText('Disponible', { exact: true })).toBeVisible();
  return { code, card, inventory, schedule: button(card, 'Agendar visita para ' + code) };
}

test('Inmuebles filtra por código y persiste el retiro y la reactivación del alquiler', async ({ page }) => {
  const { code, card, inventory, schedule } = await property(page, token());
  const search = async text => {
    await fill(inventory.getByLabel('Buscar inmueble'), text);
    await button(inventory, 'Buscar y actualizar').click();
  };
  await search(code + '-AUSENTE');
  await expect(inventory.getByText('No hay inmuebles para mostrar.')).toBeVisible();
  await expect(card).toHaveCount(0);
  await search(code);
  await expect(inventory.locator('article')).toHaveCount(1);
  await button(card, 'Retirar ' + code).click();
  await expect(card.getByText('No disponible', { exact: true })).toBeVisible();
  await expect(schedule).toHaveCount(0);
  await open(page, '/app/properties');
  await expect(card.getByText('No disponible', { exact: true })).toBeVisible();
  await button(card, 'Reactivar ' + code).click();
  await expect(schedule).toBeEnabled();
  await open(page, '/app/properties');
  await expect(card.getByText('Disponible', { exact: true })).toBeVisible();
  await expect(schedule).toBeEnabled();
});

test('Inmuebles cancela un borrador y valida la hora antes de agendar y cerrar una visita interna', async ({ page }, info) => {
  const id = token();
  const { customerId, firstName } = await contact(page, id);
  const { code, card, schedule } = await property(page, id);
  const client = card.getByRole('combobox', { name: 'Cliente de la visita' });
  const selectVisitor = async () => {
    await card.locator('#property-visit-search').fill(id);
    await expect(client.locator('option[value]:not([value=""])')).toHaveCount(1);
    await expect(client.locator('option[value="' + customerId + '"]')).toContainText(firstName);
    await expect(client).toBeEnabled();
    await client.selectOption(customerId);
    await expect(save).toBeEnabled();
  };
  const date = card.getByLabel('Fecha de visita');
  const time = card.getByLabel('Hora de visita');
  const save = button(card, 'Guardar visita');
  const close = button(card, 'Cerrar visita de ' + code);
  await schedule.click();
  await expect(client).toBeVisible();
  await expect(save).toBeDisabled();
  await selectVisitor();
  await fill(time, '13:15');
  await button(card, 'Cancelar').click();
  await expect(client).toHaveCount(0);
  await open(page, '/app/properties');
  await expect(schedule).toBeEnabled();
  await expect(close).toHaveCount(0);
  await schedule.click();
  await expect(save).toBeDisabled();
  await expect(time).toHaveValue('10:00');
  // Fecha predeterminada de mañana según la empresa y no según el huso del navegador.
  const day = (await date.inputValue()).split('-').reverse().join('/');
  await selectVisitor();
  await fill(time, '25:90');
  await save.click();
  const error = page.getByRole('alert').filter({ hasText: 'Escribe una hora válida en formato HH:mm.' });
  await expect(error).toBeVisible();
  await expect(client).toHaveValue(customerId);
  await expect(close).toHaveCount(0);
  await fill(time, '14:35');
  await save.click();
  await expect(close).toBeVisible();
  await expect(error).toHaveCount(0);
  await open(page, '/app/properties');
  const visit = card.locator('p').filter({ hasText: 'Visita pendiente' });
  await expect(visit).toContainText(firstName);
  await expect(visit).toContainText(day + ' 14:35');
  await expect(schedule).toHaveCount(0);
  await expect(button(card, 'Retirar ' + code)).toHaveCount(0);
  await page.setViewportSize({ width: 390, height: 844 });
  await close.scrollIntoViewIfNeeded();
  const rect = await close.boundingBox();
  expect(rect.x).toBeGreaterThanOrEqual(0);
  expect(rect.x + rect.width).toBeLessThanOrEqual(390);
  expect(Math.min(rect.width, rect.height)).toBeGreaterThanOrEqual(24);
  await card.screenshot({ path: info.outputPath('inmueble-visita-390.png'), animations: 'disabled' });
  await close.tap();
  await expect(schedule).toBeEnabled();
  await expect(visit).toHaveCount(0);
  await open(page, '/app/properties');
  await expect(schedule).toBeEnabled();
  await expect(close).toHaveCount(0);
  await expect(visit).toHaveCount(0);
});
