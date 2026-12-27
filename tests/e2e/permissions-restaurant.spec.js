const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

// This shared E2E tenant is deliberately put at its current user/product cap by
// platform-plans.spec.js. Run this fixture before that cap scenario (workers: 1).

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
    if (!response.ok()) throw new Error(`Invitación ${kind}: HTTP ${response.status()} (${await response.text()})`);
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
