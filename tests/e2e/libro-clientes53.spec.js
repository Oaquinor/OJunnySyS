const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const link = (scope, name) => scope.getByRole('link', { name, exact: true });
const directory = '/app/customers';
const search = page => page.getByPlaceholder(/Buscar por nombre, correo, teléfono, empresa/);
const suffix = () => randomUUID().slice(0, 10);

async function visit(page, path) {
  const ready = page.waitForEvent('websocket', ws => ws.url().includes('/_blazor')).then(ws =>
    ws.waitForEvent('framereceived', f => String(f.payload).includes('JS.EndUpdateRootComponents')));
  await page.goto(path);
  await ready;
  await expect(page).toHaveURL(path);
}

async function seed(page, code) {
  const response = await page.request.post('/api/v1/customers', { data: {
    firstName: 'Ficha ' + code, lastName: 'Local', email: 'ficha-' + code + '@example.test', phone: '8095550144',
  } });
  expect(response.status()).toBe(201);
  return response.json();
}

async function checkFollowUp(page, id) {
  await expect(page.getByRole('combobox', { name: 'Filtrar por cliente', exact: true })).toHaveValue(id);
  await expect(page.getByText('Indicadores, oportunidades y seguimiento de este cliente.', { exact: true })).toBeVisible();
}

async function blockedProtocol(page, label, url) {
  const anchor = link(page, label);
  await expect(anchor).toHaveAttribute('href', url);
  // Bloquear antes de activar. Ninguna aplicación de teléfono o correo debe abrirse.
  await anchor.evaluate(el => el.addEventListener('click', event => {
    event.preventDefault();
    el.dataset.checkedDestination = el.getAttribute('href');
  }, { capture: true, once: true }));
  await anchor.click();
  await expect(anchor).toHaveAttribute('data-checked-destination', url);
}

test('directorio móvil crea edita filtra y desactiva solo el cliente de la prueba', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(90_000);
  await page.setViewportSize({ width: 390, height: 844 });
  await openLocalWorkspace(page, baseURL, directory);
  const code = suffix();
  const name = 'Directorio ' + code;
  const email = 'movil-' + code + '@example.test';
  const dialog = page.getByRole('dialog');
  const row = page.locator('tbody tr').filter({ hasText: email });
  await button(page, 'Nuevo cliente').click();
  await expect(dialog).toHaveAccessibleName('Agregar cliente');
  await button(dialog, 'Cerrar').click();
  await expect(dialog).toHaveCount(0);
  await search(page).fill(email);
  await button(page, 'Agregar cliente').click();
  await expect(dialog).toHaveAccessibleName('Agregar cliente');
  await dialog.getByLabel('Nombre', { exact: true }).fill(name);
  await dialog.getByLabel('Correo electrónico').fill(email);
  await dialog.getByLabel('Teléfono').fill('8095550102');
  await button(dialog, 'Guardar cliente').click();
  await expect(row).toContainText(name);
  await button(row, 'Editar').click();
  await expect(dialog).toHaveAccessibleName('Editar cliente');
  const company = dialog.getByLabel(/Empresa \/ razón social/);
  await company.fill('Cambio descartado');
  await page.locator('.modal-backdrop').click({ position: { x: 3, y: 3 } });
  await expect(company).toHaveValue('Cambio descartado');
  await button(dialog, 'Cancelar').click();
  await expect(dialog).toHaveCount(0);
  await button(row, 'Editar').click();
  await expect(company).toHaveValue('');
  await company.fill('Empresa ' + code);
  await button(dialog, 'Actualizar cliente').click();
  await expect(row).toContainText('Empresa ' + code);
  const profile = await link(row, 'Ver ficha').getAttribute('href');
  const id = profile.split('/').pop();
  await link(row, 'Ver ficha').click();
  await expect(page).toHaveURL(profile);
  await expect(page.getByRole('heading', { level: 2, name, exact: true })).toBeVisible();
  await expect(page.getByText('Empresa ' + code, { exact: true })).toBeVisible();
  await page.screenshot({ path: testInfo.outputPath('cliente-390.png') });
  await link(page, 'Todos los clientes').click();
  await expect(page).toHaveURL(directory);
  await visit(page, directory);
  await search(page).fill(email);
  await link(row, 'Seguimiento').click();
  await expect(page).toHaveURL('/app/crm?customerId=' + id + '#seguimiento');
  await checkFollowUp(page, id);
  await visit(page, directory);
  await search(page).fill(email);
  for (const action of ['Cerrar', 'Cancelar', 'fondo', 'Desactivar cliente']) {
    await button(row, 'Desactivar').click();
    await expect(dialog).toHaveAccessibleName('Desactivar cliente');
    await expect(dialog).toContainText(name);
    if (action === 'fondo') await page.locator('.modal-backdrop').click({ position: { x: 3, y: 3 } });
    else await button(dialog, action).click();
    await expect(dialog).toHaveCount(0);
    if (action !== 'Desactivar cliente') await expect(row).toContainText('Activo');
  }
  await expect(page.getByText(/Cliente desactivado/)).toBeVisible();
  await expect(row).toHaveCount(0);
  await expect(button(page, 'Agregar cliente')).toBeVisible();
});

test('ficha conserva el cliente al consultar contactos etiquetas estado y seguimiento', async ({ page, baseURL }) => {
  test.setTimeout(90_000);
  await openLocalWorkspace(page, baseURL, directory + '/' + randomUUID());
  await link(page, 'Volver a clientes').click();
  await expect(page).toHaveURL(directory);
  await expect(search(page)).toBeVisible();
  const code = suffix();
  const customer = await seed(page, code);
  const path = directory + '/' + customer.id;
  const subject = 'Revisar ficha ' + code;
  const task = await page.request.post('/api/v1/crm/activities', { data: {
    customerId: customer.id, kind: 4, subject, details: 'Comprobación local', dueAtUtc: null,
  } });
  expect(task.status()).toBe(201);
  await visit(page, path);
  await blockedProtocol(page, customer.email, 'mailto:' + customer.email);
  await blockedProtocol(page, customer.phone, 'tel:' + customer.phone);
  await page.getByPlaceholder('Nombre de etiqueta').fill(code);
  await button(page, 'Asignar').click();
  const remove = button(page, 'Quitar etiqueta ' + code);
  await expect(remove).toBeVisible();
  await remove.click();
  await expect(page.getByText('Este cliente aún no tiene etiquetas.')).toBeVisible();

  const contacts = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Contactos de la empresa' }) }).last();
  const form = contacts.locator('form');
  const first = contacts.locator('article').filter({ hasText: 'Ventas ' + code });
  const second = contacts.locator('article').filter({ hasText: 'Cobros ' + code });
  const area = form.getByLabel('Cargo o área');
  for (const [label, phone] of [['Ventas', '8095550123'], ['Cobros', '8095550124']]) {
    await button(contacts, 'Agregar contacto').click();
    await form.getByLabel('Nombre', { exact: true }).fill(label + ' ' + code);
    await area.fill('Oficina');
    await form.getByLabel('Correo', { exact: true }).fill(label.toLowerCase() + code + '@example.test');
    await form.getByLabel('Teléfono').fill(phone);
    await button(form, 'Guardar contacto').click();
    await expect(form).toHaveCount(0);
    await expect(contacts.getByRole('heading', { name: label + ' ' + code })).toBeVisible();
  }
  const email = 'cobros' + code + '@example.test';
  await blockedProtocol(page, email, 'mailto:' + email);
  await blockedProtocol(page, '8095550124', 'tel:8095550124');
  await button(second, 'Editar').click();
  await expect(area).toHaveValue('Oficina');
  await area.fill('Temporal');
  await button(form, 'Cancelar').click();
  await expect(form).toHaveCount(0);
  await button(second, 'Editar').click();
  await expect(area).toHaveValue('Oficina');
  await area.fill('Facturación');
  await button(form, 'Guardar contacto').click();
  await expect(second).toContainText('Facturación');
  await expect(first).toContainText('Principal');
  await button(second, 'Marcar principal').click();
  await expect(second).toContainText('Principal');
  await expect(button(first, 'Marcar principal')).toBeVisible();
  await button(first, 'Archivar').click();
  await expect(first).toHaveCount(0);
  await visit(page, path);
  await expect(second).toContainText('Facturación');
  await expect(first).toHaveCount(0);
  await link(page, 'Estado de cuenta').click();
  await expect(page).toHaveURL('/app/reports/customer-statement?customerId=' + customer.id);
  await expect(page.getByRole('heading', { level: 2, name: 'Ficha ' + code + ' Local' })).toBeVisible();
  await visit(page, path);
  await link(page, 'Abrir seguimiento').click();
  await checkFollowUp(page, customer.id);
  await visit(page, path);
  await page.locator('article').filter({ hasText: subject }).getByRole('link', { name: /Ver detalle/ }).click();
  await checkFollowUp(page, customer.id);
  await expect(page.locator('article').filter({ hasText: subject })).toBeVisible();
});

test('segmentos recalculan miembros y permiten cancelar o confirmar la eliminación', async ({ page, baseURL }) => {
  test.setTimeout(90_000);
  const path = '/app/crm/segments';
  await openLocalWorkspace(page, baseURL, directory);
  const code = suffix();
  const customer = await seed(page, code);
  const profile = directory + '/' + customer.id;
  await visit(page, profile);
  await page.getByPlaceholder('Nombre de etiqueta').fill(code);
  await button(page, 'Asignar').click();
  await expect(button(page, 'Quitar etiqueta ' + code)).toBeVisible();
  await visit(page, path);
  const dialog = page.getByRole('dialog');
  const field = dialog.getByLabel('Nombre del segmento');
  const name = 'Grupo ' + code;
  const finalName = 'Grupo final ' + code;
  for (const exit of ['Cerrar', 'Cancelar', 'Guardar segmento']) {
    await button(page, 'Nuevo segmento').click();
    await expect(dialog).toHaveAccessibleName('Crear segmento');
    await expect(field).toHaveValue('');
    await field.fill(name);
    if (exit === 'Guardar segmento') {
      const tag = dialog.getByLabel('Etiqueta requerida');
      await tag.selectOption({ label: code + ' · 1 clientes' });
    } else {
      await page.locator('.modal-backdrop').click({ position: { x: 3, y: 3 } });
      await expect(field).toHaveValue(name);
    }
    await button(dialog, exit).click();
    await expect(dialog).toHaveCount(0);
    if (exit !== 'Guardar segmento') await expect(button(page, 'Editar ' + name)).toHaveCount(0);
  }
  const member = page.locator('tbody tr').filter({ hasText: customer.email });
  await expect(member).toBeVisible();
  await button(page, 'Editar ' + name).click();
  await expect(field).toHaveValue(name);
  await field.fill(finalName);
  await button(dialog, 'Guardar segmento').click();
  await expect(page.getByRole('heading', { name: finalName })).toBeVisible();
  await button(page, 'Nuevo segmento').click();
  const other = 'Con compras ' + code;
  await field.fill(other);
  await dialog.getByLabel('Mínimo de compras').fill('1');
  await button(dialog, 'Guardar segmento').click();
  await expect(page.getByRole('heading', { name: other })).toBeVisible();
  await expect(member).toHaveCount(0);
  await page.getByRole('button', { name: new RegExp('^' + finalName) }).click();
  await expect(page.getByRole('heading', { name: finalName })).toBeVisible();
  await expect(member).toBeVisible();
  await link(member, 'Ver ficha').click();
  await expect(page).toHaveURL(profile);
  await expect(link(page, customer.email)).toBeVisible();
  await visit(page, path);
  for (const target of [other, finalName]) {
    const remove = button(page, 'Eliminar ' + target);
    const actions = target === other ? ['Cancelar eliminación', 'Cancelar', 'fondo', 'Eliminar segmento'] : ['Eliminar segmento'];
    for (const action of actions) {
      await remove.click();
      await expect(dialog).toContainText(target);
      if (action === 'fondo') await page.locator('.modal-backdrop').click({ position: { x: 3, y: 3 } });
      else await button(dialog, action).click();
      await expect(dialog).toHaveCount(0);
      if (action !== 'Eliminar segmento') await expect(remove).toBeVisible();
    }
    await expect(remove).toHaveCount(0);
  }
  await visit(page, profile);
  await expect(button(page, 'Quitar etiqueta ' + code)).toBeVisible();
});

test('el directorio pagina y restablece la página al precisar el filtro', async ({ page, baseURL }) => {
  test.setTimeout(120_000);
  await openLocalWorkspace(page, baseURL, directory);
  const code = suffix();
  const created = [];
  try {
    for (let i = 0; i < 26; i++) created.push(await seed(page, code + String(i).padStart(2, '0')));
    const nav = page.getByRole('navigation', { name: 'Paginación de clientes', exact: true });
    const rows = page.locator('tbody tr').filter({ hasText: code });
    await search(page).fill(code);
    await expect(rows).toHaveCount(25);
    const initial = await rows.first().innerText();
    await button(nav, 'Siguiente').click();
    await expect(nav).toContainText('página 2 de 2');
    await expect(rows).toHaveCount(1);
    const last = await rows.first().innerText();
    expect(last).not.toBe(initial);
    await button(nav, 'Anterior').click();
    await expect(nav).toContainText('página 1 de 2');
    await expect(rows).toHaveCount(25);
    expect(await rows.first().innerText()).toBe(initial);
    await button(nav, 'Siguiente').click();
    await expect(nav).toContainText('página 2 de 2');
    await search(page).fill(created[0].email);
    await expect(nav).toContainText('página 1 de 1');
    await expect(rows).toHaveCount(1);
    await expect(rows).toContainText(created[0].email);
  } finally {
    for (const customer of created)
      await page.request.delete('/api/v1/customers/' + customer.id + '?expectedRevision=' + customer.revision);
  }
});
