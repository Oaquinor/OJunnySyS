const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

function interactive(page) {
  return new Promise((resolve, reject) => {
    const wait = setTimeout(() => finish(new Error('Blazor no completó el render interactivo.')), 20_000);
    const onSocket = socket => {
      if (socket.url().includes('/_blazor'))
        socket.on('framereceived', frame => {
          if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
        });
    };
    function finish(error) {
      clearTimeout(wait);
      page.off('websocket', onSocket);
      if (error) reject(error); else resolve();
    }
    page.on('websocket', onSocket);
  });
}

test('restaurante prepara por estación y por artículo antes de cobrar sin efectivo', async ({ page }) => {
  test.setTimeout(120_000);
  await page.goto('/account/login?returnUrl=%2Fapp%2Fcash');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  let rendered = interactive(page);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app\/cash$/);
  await rendered;
  await page.locator('select').filter({has: page.locator('option[value="MAIN"]')}).selectOption('MAIN', {timeout: 15_000});
  const open = page.getByRole('button', { name: 'Abrir caja', exact: true });
  if (await open.isVisible()) {
    await page.getByLabel('Fondo inicial').fill('100');
    await open.click();
    await expect(page.getByLabel('Efectivo contado')).toBeVisible();
  }

  // The platform-plan test intentionally caps product creation. Use the seeded
  // synthetic demonstration catalogue rather than bypassing that restriction.
  const suffix = randomUUID().slice(0,8);
  const names = ['Café de origen · 250 g', 'Cold brew clásico', 'Filtro reutilizable'];
  const skus = ['CAF-001', 'CAF-002', 'ACC-002'];

  rendered = interactive(page);
  await page.goto('/app/restaurant');
  await rendered;
  const nav = page.getByRole('navigation', {name: 'Vistas de restaurante'});
  await expect(nav).toBeVisible();
  const number = 800 + Math.floor(Math.random() * 200);
  const table = page.locator('article').filter({has: page.getByRole('heading', {name: 'Mesa ' + number, exact: true})});
  await page.getByLabel('Mesa', {exact: true}).fill(String(number));
  for (const [index, station] of [[0,'Kitchen'], [1,'Kitchen'], [2,'Bar']]) {
    await page.getByLabel('Nombre o código').fill(skus[index]);
    await page.getByRole('button', {name:'Buscar', exact:true}).click();
    const label = page.locator('select').filter({hasText:'Selecciona un producto'});
    const option = label.locator('option').filter({hasText:skus[index]});
    await expect(option).toBeAttached();
    await label.selectOption(await option.getAttribute('value'));
    await page.locator('select').filter({has:page.locator('option[value="Kitchen"]')}).selectOption(station);
    await page.getByRole('button', {name:'Agregar producto'}).click();
  }
  await page.getByRole('button', {name:'Enviar comanda'}).click();
  await expect(table).toBeVisible();
  await nav.getByRole('button', {name:'Caja', exact:true}).click();
  await expect(table.getByRole('button', {name:'Cobrar mesa'})).toHaveCount(0);
  await nav.getByRole('button', {name:'Cocina', exact:true}).click();
  await expect(table.getByText('0 de 2 listos')).toBeVisible();
  await expect(table).not.toContainText(names[2]);
  await table.getByRole('button', {name:'Marcar listo · ' + names[0]}).click();
  await expect(table.getByText('1 de 2 listos')).toBeVisible();
  await table.getByRole('button', {name:'Marcar listo · ' + names[1]}).click();
  await expect(table).not.toBeVisible();
  await nav.getByRole('button', {name:'Barra', exact:true}).click();
  await expect(table.getByText('0 de 1 listos')).toBeVisible();
  await table.getByRole('button', {name:'Marcar listo · ' + names[2]}).click();
  await expect(table).not.toBeVisible();

  await nav.getByRole('button', {name:'Caja', exact:true}).click();
  await expect(table.getByRole('button', {name:'Cobrar mesa'})).toBeVisible();
  const total = (await table.locator('header span').textContent()).replace(/[^\d.]/g,'');
  const payment = table.locator('select').filter({hasText:'Solo efectivo'});
  const card = await payment.locator('option').filter({hasText:/Tarjeta/i}).first().getAttribute('value');
  await payment.selectOption(card);
  await table.getByLabel(/Importe con/).fill(total);
  await table.getByLabel('Referencia del pago').fill('E2E-RESTAURANT-' + suffix);
  await expect(table.getByLabel('Efectivo recibido')).toHaveCount(0);
  await expect(table.getByRole('button', {name:'Cobrar mesa'})).toBeEnabled();
  await table.getByRole('button', {name:'Cobrar mesa'}).click();
  await expect(page.getByRole('link', {name:/Venta registrada · Abrir recibo/})).toBeVisible();
  await expect(table).not.toBeVisible();
});


test('los espacios de cocina y barra solo se muestran a roles autorizados', async ({ page, browser }) => {
  test.setTimeout(120_000);
  const mailpitApi = process.env.OJUNNYSYS_E2E_MAILPIT_API;
  test.skip(!mailpitApi, 'Configura Mailpit para crear miembros de prueba y verificar sus permisos reales.');

  await page.goto('/account/login?returnUrl=%2Fapp%2Fusers');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app\/users$/);

  const suffix = randomUUID().slice(0, 8);
  const roles = [];
  for (const [name, permissions] of [
    ['E2E Cocina ' + suffix, ['pos.use', 'restaurant.kitchen.prepare']],
    ['E2E Barra ' + suffix, ['pos.use', 'restaurant.bar.prepare']],
    ['E2E Caja ' + suffix, ['pos.use']]
  ]) {
    const response = await page.request.post('/api/v1/users/roles', { data: { name, permissions } });
    expect(response.ok(), 'La API debe aceptar el rol de prueba con permisos de estación').toBeTruthy();
    roles.push((await response.json()).id);
  }

  const users = [];
  for (const [kind, roleId] of [['kitchen', roles[0]], ['bar', roles[1]], ['cashier', roles[2]]]) {
    const email = `restaurant-${kind}-${suffix}@ojunny.test`;
    const response = await page.request.post('/api/v1/users', {
      data: { displayName: `Prueba ${kind}`, email, roleIds: [roleId] }
    });
    expect(response.ok(), `La API debe invitar al rol ${kind}`).toBeTruthy();
    const message = await waitForRestaurantInvite(page, mailpitApi, email);
    const invitationUrl = message.Text.match(/https?:\/\/[^\s]+account\/accept-invitation[^\s]*/)?.[0];
    expect(invitationUrl, 'El correo debe contener el enlace de invitación').toBeTruthy();
    users.push({ email, invitationUrl });
  }

  async function acceptAndLogin(user, password) {
    const context = await browser.newContext();
    const invited = await context.newPage();
    await invited.goto(user.invitationUrl);
    await expect(invited.getByRole('heading', { name: 'Crea una contraseña nueva' })).toBeVisible();
    await invited.getByLabel('Nueva contraseña').fill(password);
    await invited.getByLabel('Confirma la contraseña').fill(password);
    await invited.getByRole('button', { name: 'Guardar contraseña' }).click();
    await expect(invited.getByRole('heading', { name: 'Contraseña actualizada' })).toBeVisible();

    await invited.goto('/account/login?returnUrl=%2Fapp%2Frestaurant');
    await invited.getByLabel('Correo electrónico').fill(user.email);
    await invited.getByLabel('Contraseña').fill(password);
    await invited.getByRole('button', { name: 'Iniciar sesión' }).click();
    await expect(invited).toHaveURL(/\/app\/restaurant$/);
    const nav = invited.getByRole('navigation', { name: 'Vistas de restaurante' });
    await expect(nav).toBeVisible();
    return { context, nav };
  }

  const kitchen = await acceptAndLogin(users[0], 'E2e-Kitchen-2026!');
  await expect(kitchen.nav.getByRole('button', { name: 'Cocina', exact: true })).toBeVisible();
  await expect(kitchen.nav.getByRole('button', { name: 'Barra', exact: true })).toHaveCount(0);

  const bar = await acceptAndLogin(users[1], 'E2e-Bar-2026!');
  await expect(bar.nav.getByRole('button', { name: 'Barra', exact: true })).toBeVisible();
  await expect(bar.nav.getByRole('button', { name: 'Cocina', exact: true })).toHaveCount(0);

  const cashier = await acceptAndLogin(users[2], 'E2e-Cashier-2026!');
  await expect(cashier.nav.getByRole('button', { name: 'Cocina', exact: true })).toHaveCount(0);
  await expect(cashier.nav.getByRole('button', { name: 'Barra', exact: true })).toHaveCount(0);
  await expect(cashier.nav.getByRole('button', { name: 'Caja', exact: true })).toBeVisible();

  await kitchen.context.close();
  await bar.context.close();
  await cashier.context.close();
});

async function waitForRestaurantInvite(page, mailpitApi, email) {
  let found;
  await expect.poll(async () => {
    try {
      const response = await page.request.get(`${mailpitApi}/api/v1/search?query=${encodeURIComponent(email)}`);
      if (!response.ok()) return false;
      const result = await response.json();
      found = result.messages?.find(message => message.Subject === 'Invitación a un espacio de OJunnySyS'
        && message.To?.some(recipient => recipient.Address?.toLowerCase() === email.toLowerCase()));
      return Boolean(found);
    } catch { return false; }
  }, { timeout: 30_000, intervals: [250, 500, 1000] }).toBe(true);

  const response = await page.request.get(`${mailpitApi}/api/v1/message/${encodeURIComponent(found.ID)}`);
  expect(response.ok()).toBeTruthy();
  return response.json();
}
