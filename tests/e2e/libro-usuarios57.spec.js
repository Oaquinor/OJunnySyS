const { randomUUID } = require('node:crypto');
const { test, expect } = require('@playwright/test');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
const users = '/app/users';
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const modal = (page, name) => page.getByRole('dialog', { name, exact: true });
const checkbox = (scope, name) => scope.getByRole('checkbox', { name: new RegExp('^' + name) });
const roleRow = (page, name) => page.locator('li').filter({ has: page.getByText(name, { exact: true }) });
const search = page => page.getByLabel('Buscar por nombre, correo o rol');
const key = () => randomUUID().slice(0, 12);

test.beforeEach(async ({ page, baseURL }, info) => {
  const target = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(target.hostname);
  const env = info.config.webServer?.env;
  test.skip(process.env.OJUNNYSYS_E2E_LOCAL_INVITATIONS !== '1' ||
    !!process.env.OJUNNYSYS_E2E_SMTP_HOST || !!process.env.Email__Smtp__Host ||
    !!env?.Email__Smtp__Host || (env && env.ASPNETCORE_ENVIRONMENT !== 'Development'),
    'Solo empresa auxiliar desechable en Development sin SMTP.');
  await page.context().route('**/*', route => new URL(route.request().url()).origin === target.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, users);
});

// Tampoco dejar la vista de cuentas o el enlace en el contexto de un fallo.
test.afterEach(async ({ page }) => { await page.close(); });

async function createRole(page, name, permission) {
  await button(page, 'Crear rol').click();
  const editor = modal(page, 'Crear rol');
  await editor.getByLabel('Nombre del rol').fill(name);
  await checkbox(editor, permission).check();
  await expect(editor.locator('input:checked')).toHaveCount(1);
  await button(editor, 'Guardar rol').click();
  await expect(editor).toBeHidden();
  await expect(roleRow(page, name)).toContainText('0 usuarios · 1 permiso');
}

test('usuarios conserva los borradores y permite editar desactivar y eliminar un rol sin miembros', async ({ page }) => {
  test.setTimeout(140_000);
  const id = key();
  const name = 'Lectura ' + id;
  await search(page).fill(id);
  await button(page, 'Agregar usuario').click();
  const invite = modal(page, 'Invitar usuario');
  await invite.getByLabel('Nombre completo').fill(name);
  await page.mouse.click(3, 3);
  await expect(invite.getByLabel('Nombre completo')).toHaveValue(name);
  await button(invite, 'Cancelar').click();
  await expect(invite).toBeHidden();
  await expect(page.getByText(/No se encontraron cuentas/)).toBeVisible();

  await button(page, 'Crear rol').click();
  const draft = modal(page, 'Crear rol');
  await draft.getByLabel('Nombre del rol').fill(name);
  await checkbox(draft, 'Historial de ventas').check();
  await page.mouse.click(3, 3);
  await expect(draft.getByLabel('Nombre del rol')).toHaveValue(name);
  await expect(checkbox(draft, 'Historial de ventas')).toBeChecked();
  await button(draft, 'Cancelar').click();
  await expect(draft).toBeHidden();
  await expect(roleRow(page, name)).toHaveCount(0);

  await createRole(page, name, 'Historial de ventas');
  await button(roleRow(page, name), 'Editar').click();
  const editor = modal(page, 'Editar rol');
  await expect(checkbox(editor, 'Historial de ventas')).toBeChecked();
  const revised = 'Revisado ' + id;
  await editor.getByLabel('Nombre del rol').fill(revised);
  await checkbox(editor, 'Consultar cartera').check();
  await button(editor, 'Guardar rol').click();
  const row = roleRow(page, revised);
  await expect(row).toContainText('0 usuarios · 2 permisos');
  await expect(roleRow(page, name)).toHaveCount(0);
  await button(row, 'Desactivar').click();
  await expect(row.getByText('Desactivado', { exact: true })).toBeVisible();
  await button(row, 'Activar').click();
  await expect(row.getByText('Activo', { exact: true })).toBeVisible();
  await button(row, 'Eliminar').click();
  await expect(page.getByText('Rol eliminado.', { exact: true })).toBeVisible();
  await Promise.all([waitForInteractiveRender(page), page.reload()]);
  await expect(button(page, 'Crear rol')).toBeVisible();
  await expect(row).toHaveCount(0);
});

test('usuarios reenvía la invitación local y administra roles permisos sesiones y actividad de su cuenta de prueba', async ({ page }) => {
  test.setTimeout(160_000);
  const id = key();
  const name = 'Operador ' + id;
  const email = 'usr-' + id + '@ojunny.test';
  const sales = 'Ventas ' + id;
  const portfolio = 'Cartera ' + id;
  await search(page).fill(email);
  await expect(page.getByText(/No se encontraron cuentas/)).toBeVisible();
  await createRole(page, sales, 'Historial de ventas');
  await createRole(page, portfolio, 'Consultar cartera');
  const account = page.locator('tbody tr').filter({ has: page.getByText(email, { exact: true }) });
  const status = state => account.getByText(state, { exact: true });
  await button(page, 'Agregar usuario').click();
  const invite = modal(page, 'Invitar usuario');
  await invite.getByLabel('Nombre completo').fill(name);
  await invite.getByLabel('Correo electrónico').fill(email);
  for (const initial of await invite.locator('input[type=checkbox]:checked').all()) await initial.uncheck();
  await checkbox(invite, sales).check();
  await expect(invite.locator('input:checked')).toHaveCount(1);
  const pending = modal(page, 'La invitación está pendiente');
  await button(invite, 'Enviar invitación').click();
  await button(pending, 'Entendido').click();
  await expect(status('Invitación pendiente')).toBeVisible();
  await expect(status(sales)).toBeVisible();
  await button(account, 'Reenviar').click();
  await button(pending, 'Entendido').waitFor();
  // El enlace no sale del DOM ni se serializa en los pasos del informe.
  const internal = await pending.evaluate(dialog => {
    const a = dialog.querySelector('a');
    if (!a || a.origin !== location.origin || a.pathname !== '/account/accept-invitation') return false;
    a.click();
    return true;
  });
  expect(internal).toBe(true);
  const password = 'Usr-QA!' + randomUUID() + '7';
  await page.getByLabel('Nueva contraseña', { exact: true }).fill(password);
  await page.getByLabel('Confirma la contraseña', { exact: true }).fill(password);
  await button(page, 'Guardar contraseña').click();
  await expect(page.getByRole('heading', { name: 'Contraseña actualizada' })).toBeVisible();
  await Promise.all([waitForInteractiveRender(page), page.goto(users)]);
  await search(page).fill(email);
  await expect(status('Activo')).toBeVisible();
  await expect(button(account, 'Reenviar')).toHaveCount(0);

  const directory = page.getByRole('region',{name:'Cuentas de la empresa'});
  for (const width of [320,390,768,1366]){
    await page.setViewportSize({width,height:844});
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    await expect.poll(()=>directory.evaluate(d=>d.scrollWidth-d.clientWidth)).toBeLessThanOrEqual(1);
    if(width<=768){
      const actions = account.locator('.team-actions > :is(button,a)');
      expect(await actions.count()).toBeGreaterThan(2);
      for(const el of await actions.all()) expect((await el.boundingBox()).height).toBeGreaterThanOrEqual(44);
    }
  }

  const assign = modal(page, 'Roles de ' + name);
  await button(account, 'Asignar roles').click();
  await checkbox(assign, portfolio).check();
  await button(assign, 'Cancelar').click();
  await expect(assign).toBeHidden();
  await expect(status(portfolio)).toHaveCount(0);
  await button(account, 'Asignar roles').click();
  await expect(checkbox(assign, portfolio)).not.toBeChecked();
  await expect(checkbox(assign, sales)).toBeChecked();
  await checkbox(assign, portfolio).check();
  await button(assign, 'Guardar roles').click();
  await expect(status(portfolio)).toBeVisible();
  await expect(status(sales)).toBeVisible();

  const individual = page.getByRole('region', { name: 'Permisos individuales' });
  const audit = individual.getByLabel('Consultar auditoría');
  await button(account, 'Permisos individuales').click();
  await expect(audit).toHaveValue('Inherit');
  await audit.selectOption('Deny');
  await button(individual, 'Cancelar').click();
  await expect(individual).toBeHidden();
  await button(account, 'Permisos individuales').click();
  await expect(audit).toHaveValue('Inherit');
  await audit.selectOption('Deny');
  await button(individual, 'Guardar permiso').click();
  await expect(page.getByText('Permiso de lectura actualizado para ' + name + '.')).toBeVisible();
  await button(account, 'Permisos individuales').click();
  await expect(audit).toHaveValue('Deny');
  await button(individual, 'Cancelar').click();

  const revoke = account.getByRole('region', { name: 'Confirmar cierre de sesiones' });
  await button(account, 'Cerrar sesiones').click();
  await expect(revoke).toContainText(name);
  await button(revoke, 'Cancelar').click();
  await expect(revoke).toBeHidden();
  await button(account, 'Cerrar sesiones').click();
  await button(revoke, 'Confirmar cierre').click();
  await expect(page.getByText('Sesiones revocadas para ' + name + '. La cuenta permanece activa.')).toBeVisible();
  await expect(status('Activo')).toBeVisible();
  await button(account, 'Desactivar').click();
  await expect(status('Desactivado')).toBeVisible();
  await Promise.all([waitForInteractiveRender(page), page.reload()]);
  await search(page).fill(email);
  await expect(status('Desactivado')).toBeVisible();
  await expect(button(account, 'Cerrar sesiones')).toHaveCount(0);
  await button(account, 'Reactivar').click();
  await expect(status('Activo')).toBeVisible();
  await Promise.all([waitForInteractiveRender(page), page.reload()]);
  await search(page).fill(email);
  await expect(status('Activo')).toBeVisible();
  const activity = account.getByRole('link', { name: 'Actividad de ' + name, exact: true });
  const path = await activity.getAttribute('href');
  await activity.click();
  await expect(page.getByRole('heading', { name: 'Historial de auditoría' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Quitar filtro de usuario' })).toBeVisible();
  expect(await page.evaluate(expected => location.pathname === '/app/audit'
    && new URLSearchParams(location.search).has('actor') && location.pathname + location.search === expected, path)).toBe(true);
});
