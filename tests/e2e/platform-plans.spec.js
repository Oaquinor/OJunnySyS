const { test, expect } = require('@playwright/test');

test('plataforma crea un plan de catálogo y lo asigna al activar una empresa', async ({ page, baseURL }, testInfo) => {
  expect(['localhost','127.0.0.1','[::1]']).toContain(new URL(baseURL).hostname);
  test.setTimeout(120_000);
  await page.goto('/account/login?returnUrl=%2Fapp');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app$/);
  const catalog = await (await page.request.get('/api/v1/products/catalog?page=1&pageSize=1')).json();
  const productLimit = catalog.totalCount;
  await page.goto('/platform/tenants');

  await expect(page.getByRole('heading', { name: 'Empresas y accesos' })).toBeVisible();
  const tenantRow = page.locator('tbody tr').filter({ hasText: '/ojunny-demo' });
  await expect(tenantRow).toHaveCount(1);
  const userLimit = Math.max(1, Number((await tenantRow.locator('td').nth(3).innerText()).trim()));
  const planCode = `e2e-retail-${Date.now().toString(36)}`;
  const productSku = `PLAN-LIMIT-${Date.now().toString(36)}`;
  const createPlanForm = page.locator('form[action="/platform/plans"]').last();
  await createPlanForm.locator('[name="Code"]').fill(planCode);
  await createPlanForm.locator('[name="Name"]').fill('Comercial E2E');
  await createPlanForm.locator('[name="MonthlyPrice"]').fill('1499.95');
  await createPlanForm.locator('[name="CurrencyCode"]').fill('DOP');
  await createPlanForm.locator('[name="MaxUsers"]').fill(String(userLimit));
  await createPlanForm.locator('[name="MaxProducts"]').fill(String(productLimit));
  await createPlanForm.getByRole('button', { name: 'Crear plan' }).click();

  await expect(page.getByRole('status')).toHaveText('El plan Comercial E2E quedó guardado en el catálogo.');

  await expect(tenantRow.locator(`select[name="planCode"] option[value="${planCode}"]`)).toHaveText(/Comercial E2E.*1,499\.95/);
  const previous = await tenantRow.locator('select[name="planCode"]').inputValue();
  try {
    await tenantRow.locator('select[name="planCode"]').selectOption(planCode);
    await tenantRow.locator('form[action*="/status"] button[type="submit"]').first().click();
    await expect(tenantRow.locator('td').nth(2)).toContainText('Comercial E2E');
    await expect(tenantRow).toContainText('Activa');
    await page.reload();
    await expect(page.getByRole('heading', { name: 'Empresas y accesos' })).toBeVisible();
    const persistedTenantRow = page.locator('tbody tr').filter({ hasText: '/ojunny-demo' });
    await expect(persistedTenantRow.locator('td').nth(2)).toContainText('Comercial E2E');
    await expect(persistedTenantRow).toContainText('Activa');

    const productCreation = await page.request.post('/api/v1/products', {
      data: { sku: productSku, name: 'No debe agregarse', category: 'Accesorios', unitPrice: 10, stockOnHand: 0, barcode: null },
    });
    expect(productCreation.status()).toBe(400);
    expect(await productCreation.text()).toContain(`El plan permite ${productLimit} productos`);

    const usersPageInteractive = waitForInteractiveRender(page);
    await page.goto('/app/users');
    await usersPageInteractive;
    await page.getByRole('button', { name: /Agregar usuario/ }).click();
    await page.getByLabel('Nombre completo').fill('Usuario sobre límite');
    await page.getByLabel('Correo electrónico').fill(`sobre-limite-${Date.now().toString(36)}@ojunny.test`);
    await page.getByRole('button', { name: 'Enviar invitación' }).click();
    const message = page.getByRole('dialog').getByRole('alert').filter({hasText:'El plan permite'});
    await expect(message).toBeVisible();
    await expect(page.getByRole('alert').filter({hasText:'El plan permite'})).toHaveCount(1);
    await expect(message).toContainText(`El plan permite ${userLimit} cuentas activas`);
  } finally {
    // La suite comparte la empresa de ensayo. No dejar activos los topes de este caso.
    await page.goto('/platform/tenants');
    const plan = tenantRow.locator('select[name="planCode"]');
    if ((await plan.inputValue()) === planCode) {
      if (previous) {
        await plan.selectOption(previous);
        await tenantRow.locator('form[action*="/status"] button[type="submit"]').first().click();
        await expect(plan).toHaveValue(previous);
      } else {
        // Un período de prueba sin plan de catálogo no se puede seleccionar desde la pantalla.
        // Solo se edita el plan creado aquí, identificado por su código único de ensayo.
        const created = page.locator('form[action="/platform/plans"]').filter({
          has: page.locator('input[name="Code"][value="' + planCode + '"]')
        });
        await expect(created).toHaveCount(1);
        await created.locator('[name="MaxUsers"]').fill('');
        await created.locator('[name="MaxProducts"]').fill('');
        await created.getByRole('button', {name:'Guardar',exact:true}).click();
        await expect(page.getByRole('status')).toHaveText('El plan Comercial E2E quedó guardado en el catálogo.');
        await page.reload();
        await expect(created.locator('[name="MaxUsers"]')).toHaveValue('');
        await expect(created.locator('[name="MaxProducts"]')).toHaveValue('');
      }
    }
  }
  const region = page.getByRole('region', { name:'Catálogo de planes' });
  const edit = region.locator('form').filter({ has: page.locator(`input[name="Code"][value="${planCode}"]`) });
  await edit.locator('[name="MonthlyPrice"]').fill('1500.25');
  await edit.getByRole('button',{name:'Guardar',exact:true}).click();
  await expect(page.getByRole('status')).toHaveText('El plan Comercial E2E quedó guardado en el catálogo.');
  await page.reload();
  await expect(edit.locator('[name="MonthlyPrice"]')).toHaveValue('1500.25');
  const actions = [edit.getByRole('button',{ name:'Guardar',exact:true }), region.getByRole('button',{ name:'Crear plan',exact:true })];
  for (const width of [1366,768,390,320]) {
    await page.setViewportSize({width,height:850});
    for (const action of actions) {
      await expect(action.locator('svg[aria-hidden="true"]')).toBeVisible();
      await action.click({trial:true,timeout:5000});
      const size = await action.boundingBox();
      expect(size.x).toBeGreaterThanOrEqual(0);
      expect(size.x + size.width).toBeLessThanOrEqual(width + 1);
      expect(size.height).toBeGreaterThanOrEqual(width < 1024 ? 44 : 40);
    }
    expect(await region.evaluate(el=>el.scrollWidth-el.clientWidth)).toBeLessThanOrEqual(1);
    if (width===1366 || width===390) {
      await region.screenshot({path:testInfo.outputPath('planes-'+width+'.png'),animations:'disabled'});
    }
  }
});

function waitForInteractiveRender(page) {
  return new Promise((resolve, reject) => {
    const timeout = setTimeout(() => finish(new Error('Blazor no completó el render interactivo.')), 15_000);
    const onWebSocket = socket => {
      if (!socket.url().includes('/_blazor')) return;
      socket.on('framereceived', frame => {
        if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
      });
    };
    const finish = error => {
      clearTimeout(timeout);
      page.off('websocket', onWebSocket);
      if (error) reject(error);
      else resolve();
    };
    page.on('websocket', onWebSocket);
  });
}
