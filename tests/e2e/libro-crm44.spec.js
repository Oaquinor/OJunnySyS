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


// Exclusivo de la base desechable de Playwright. No genera ventas ni documentos.
test('CRM filtra, prepara una tarea al crear y cierra una única oportunidad', async ({page, baseURL}, testInfo) => {
  test.setTimeout(95000);
  await page.setViewportSize({ width: 390, height: 844 });
  await openDemo(page, baseURL);
  const picker = page.getByLabel('Filtrar por cliente', {exact:true});
  await expect(picker.locator('option').nth(1)).toBeAttached();
  const customer = await picker.locator('option').nth(1).getAttribute('value');
  expect(customer).toBeTruthy();
  await picker.selectOption(customer);
  await expect(page.getByText('Indicadores, oportunidades y seguimiento de este cliente.')).toBeVisible();
  const title = 'Contrato de ensayo ' + randomUUID().slice(0, 8);
  const opportunities = async () => {
    const response = await page.request.get('/api/v1/crm/opportunities/page?customerId=' + customer + '&pageSize=100');
    expect(response.ok()).toBeTruthy();
    return response.json();
  };
  const baseline = await opportunities();
  const metrics = page.locator('.crm-metrics article strong');
  await expect(metrics.first()).toHaveText(String(baseline.openCount));
  const dialog = page.getByRole('dialog');
  await test.step('A0165 · Alta con cliente precargado y validación', async () => {
    await page.getByRole('button', {name:'Nueva oportunidad'}).click();
    await expect(dialog.getByLabel('Cliente', {exact:true})).toHaveValue(customer);
    await dialog.getByRole('button', {name:'Crear y preparar seguimiento'}).click();
    await expect(dialog).toContainText('El nombre es obligatorio.');
    expect((await opportunities()).totalCount).toBe(baseline.totalCount);
  });
  // Dos eventos en el mismo turno evitan que el segundo se dirija al diálogo siguiente.
  const twice = button => button.evaluate(element => { element.click(); element.click(); });
  const match = async () => (await opportunities()).items.filter(item => item.title === title);
  await test.step('Alta rápida · Una oportunidad y ninguna tarea automática', async () => {
    await dialog.getByLabel('Nombre del negocio').fill(title);
    await dialog.getByLabel('Valor estimado').fill('1250');
    await dialog.getByLabel('Descripción').fill('Revisar las condiciones acordadas');
    await dialog.getByLabel('Descripción').blur();
    await twice(dialog.getByRole('button', {name:'Crear y preparar seguimiento'}));
    await expect(dialog.getByRole('heading', {name:'Programar seguimiento'})).toBeVisible();
    await expect(dialog.getByLabel('Asunto')).toHaveValue('Confirmar necesidades · ' + title);
    await expect(dialog.getByLabel('Detalles')).toHaveValue(/condiciones acordadas/);
    expect(await match()).toHaveLength(1);
    expect((await opportunities()).totalCount).toBe(baseline.totalCount + 1);
  });
  const opportunity = (await match())[0];
  const tasks = async () => {
    const response = await page.request.get('/api/v1/crm/activities?openTasksOnly=true&customerId=' + customer);
    expect(response.ok()).toBeTruthy();
    return (await response.json()).filter(x => x.opportunityId === opportunity.id);
  };
  const row = page.locator('.crm-board article').filter({hasText:title}).first();
  await test.step('A0184 · Guardado explícito y recuperación de tarea única', async () => {
    expect(await tasks()).toHaveLength(0);
    await page.screenshot({path:testInfo.outputPath('crm-tarea-390.png'), animations:'disabled'});
    await twice(dialog.getByRole('button', {name:'Guardar tarea'}));
    await expect(dialog).toHaveCount(0);
    await expect(metrics.first()).toHaveText(String(baseline.openCount + 1));
    expect(await tasks()).toHaveLength(1);
    await page.screenshot({path:testInfo.outputPath('crm-390.png'), animations:'disabled'});
    await page.setViewportSize({width:1366,height:850});
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBeTruthy();
    await page.screenshot({path:testInfo.outputPath('crm-1366.png'), animations:'disabled'});
    await page.setViewportSize({width:390,height:844});
    await row.getByRole('button', {name:'Seguimiento de ' + title}).click();
    await expect(dialog.getByRole('heading', {name:'Editar tarea'})).toBeVisible();
    await dialog.getByRole('button', {name:'Cancelar'}).click();
    expect(await tasks()).toHaveLength(1);
  });
  await test.step('Etapa ganada · Cierre por ID sin otra alta', async () => {
    const stage = row.getByLabel('Etapa de oportunidad');
    await stage.selectOption('Won');
    await expect(metrics.first()).toHaveText(String(baseline.openCount));
    await expect(page.getByText(/Etapa actualizada · Ganada/)).toBeVisible();
    const saved = await match();
    expect(saved).toHaveLength(1);
    expect(saved[0].id).toBe(opportunity.id);
    expect([3, 'Won', 'won']).toContain(saved[0].stage);
    expect(await tasks()).toHaveLength(1);
    await page.getByRole('button', {name:'Ver todos los clientes'}).click();
    await expect(picker).toHaveValue('');
    await expect(page.getByText('Indicadores, oportunidades y seguimiento de todos los clientes.')).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)).toBeTruthy();
  });
});
