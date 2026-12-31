const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

// Exclusivo de la base local de Playwright. Los datos sintéticos se eliminan con esa base.
const interactive = page => page.waitForEvent('websocket', socket => socket.url().includes('/_blazor'))
  .then(socket => socket.waitForEvent('framereceived', frame => String(frame.payload).includes('JS.EndUpdateRootComponents')));

async function openDemo(page, baseURL) {
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(new URL(baseURL).hostname);
  await page.goto('/account/login?returnUrl=%2Fapp%2Fcrm');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña', { exact: true }).fill('E2e-local-2026!');
  const connected = interactive(page);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await connected;
  await expect(page).toHaveURL('/app/crm');
}

async function visit(page, path) {
  const ready = interactive(page);
  await page.goto(path);
  await ready;
}

test('CRM prepara una sola tarea editable con contexto y vuelve desde la agenda', async ({page, baseURL}) => {
  test.setTimeout(95000);
  await page.setViewportSize({ width: 390, height: 844 });
  await openDemo(page, baseURL);
  const customers = await (await page.request.get('/api/v1/customers')).json();
  const customerId = customers[0].id;
  const suffix = randomUUID().slice(0, 8);
  const title = 'Seguimiento de prueba ' + suffix;
  const description = 'Condiciones comerciales ' + suffix;
  const response = await page.request.post('/api/v1/crm/opportunities', { data: {
    customerId, title, expectedValue: 50, description, expectedCloseDate: null
  } });
  expect(response.status()).toBe(201);
  const opportunity = await response.json();
  async function tasks() {
    const result = await page.request.get('/api/v1/crm/activities?openTasksOnly=true&customerId=' + customerId);
    expect(result.ok()).toBe(true);
    return (await result.json()).filter(x => x.opportunityId === opportunity.id);
  }
  await visit(page, '/app/crm');
  const follow = page.getByRole('button', { name: 'Seguimiento de ' + title, exact: true });
  await follow.click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByRole('heading', {name: 'Programar seguimiento'})).toBeVisible();
  await expect(dialog).toContainText(opportunity.customerName);
  await expect(dialog.getByRole('searchbox')).toHaveCount(0);
  const subject = dialog.getByLabel('Asunto', {exact: true});
  await expect(subject).toHaveValue('Confirmar necesidades · ' + title);
  await expect(dialog.getByLabel('Detalles')).toHaveValue(new RegExp(suffix));
  await expect(dialog.getByLabel('Fecha de vencimiento')).toHaveValue(/^\d{4}-\d\d-\d\d$/);
  expect(await tasks()).toHaveLength(0);
  const edited = 'Llamar al cliente ' + suffix;
  await subject.fill(edited);
  await dialog.getByRole('button', {name: 'Cancelar'}).click();
  await dialog.getByRole('button', {name: 'Seguir editando'}).click();
  await expect(subject).toHaveValue(edited);
  expect(await tasks()).toHaveLength(0);
  await dialog.getByRole('button', {name: 'Guardar tarea'}).click();
  await expect(dialog).toHaveCount(0);
  const saved = await tasks();
  expect(saved).toHaveLength(1);
  expect(saved[0].subject).toBe(edited);
  await follow.click();
  await expect(dialog.getByRole('heading', { name: 'Editar tarea' })).toBeVisible();
  await expect(subject).toHaveValue(edited);
  await expect(dialog.getByRole('button', { name: 'Guardar tarea' })).toHaveCount(0);
  await dialog.getByRole('button', {name: 'Cancelar'}).click();
  expect(await tasks()).toHaveLength(1);
  const agenda = '/app/crm/agenda?vista=semana&pagina=1';
  await visit(page, agenda);
  const entry = page.getByRole('listitem').filter({ hasText: edited });
  await entry.getByRole('link', { name: /Editar tarea/ }).click();
  await expect(dialog.getByRole('heading', { name: 'Editar tarea' })).toBeVisible();
  await expect(subject).toHaveValue(edited);
  await dialog.getByRole('button', {name:'Cancelar'}).click();
  await expect(page.getByRole('link', {name:'Agenda comercial', exact:true}).last()).toHaveAttribute('href', agenda);
  expect(await tasks()).toHaveLength(1);
});

test('CRM conserva el borrador si otra sesión ya abrió una tarea de esa oportunidad', async ({page, baseURL}) => {
  test.setTimeout(70000);
  await openDemo(page, baseURL);
  const customerId = (await (await page.request.get('/api/v1/customers')).json())[0].id;
  const title = 'Revisión simultánea ' + randomUUID().slice(0, 8);
  const opportunity = await page.request.post('/api/v1/crm/opportunities', {data: { customerId, title, expectedValue: 0 }});
  expect(opportunity.status()).toBe(201);
  const opportunityId = (await opportunity.json()).id;
  await visit(page, '/app/crm');
  await page.getByRole('button', {name:'Seguimiento de ' + title, exact:true}).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('Asunto', {exact:true}).fill('Mi propuesta');
  const other = await page.request.post('/api/v1/crm/activities', {data: {
    customerId, opportunityId, kind: 4, subject: title, details: null, dueAtUtc: null
  }});
  expect(other.status()).toBe(201);
  await dialog.getByRole('button', {name:'Guardar tarea'}).click();
  await expect(dialog.getByRole('alert')).toContainText('Ya hay un seguimiento abierto');
  await expect(dialog.getByLabel('Asunto', {exact:true})).toHaveValue('Mi propuesta');
  await dialog.getByRole('button', {name:'Cancelar'}).click();
  await dialog.getByRole('button', {name:'Descartar cambios'}).click();
  const result = await page.request.get('/api/v1/crm/activities?openTasksOnly=true&customerId=' + customerId);
  expect((await result.json()).filter(x => x.opportunityId === opportunityId)).toHaveLength(1);
});
