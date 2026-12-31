const { test, expect } = require('@playwright/test');

// Solo el servidor local de pruebas. No se envían invitaciones ni se guardan roles.
async function usersPage(page, baseURL) {
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(new URL(baseURL).hostname);
  await page.goto('/account/login?returnUrl=%2Fapp%2Fusers');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña', { exact: true }).fill('E2e-local-2026!');
  const started = page.waitForEvent('websocket', socket => socket.url().includes('/_blazor'))
    .then(socket => socket.waitForEvent('framereceived', frame =>
      String(frame.payload).includes('JS.EndUpdateRootComponents')));
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await started;
  await expect(page).toHaveURL(url => url.pathname === '/app/users');
  await expect(page.getByRole('heading', { name: 'Equipo de trabajo' })).toBeVisible();
}

test('usuarios mantiene el borrador al pulsar el fondo y permite salir con Escape', async ({ page, baseURL }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await usersPage(page, baseURL);
  const dialog = page.getByRole('dialog', { name: 'Crear rol' });
  await page.getByRole('button', { name: 'Crear rol' }).click();
  await expect(dialog).toBeVisible();
  await expect(dialog).toHaveAttribute('aria-modal', 'true');
  const input = dialog.getByLabel('Nombre del rol');
  await expect(input).toBeFocused();
  await input.fill('Borrador local');
  await page.mouse.click(4, 4);
  await expect(dialog).toBeVisible();
  await expect(input).toHaveValue('Borrador local');
  await input.press('Escape');
  await expect(dialog).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Crear rol' })).toBeFocused();
  await page.getByRole('button', { name: 'Agregar usuario' }).click();
  const invitation = page.getByRole('dialog', { name: 'Invitar usuario' });
  await invitation.getByLabel('Nombre completo').fill('Prueba local');
  await page.mouse.click(4, 4);
  await expect(invitation.getByLabel('Nombre completo')).toHaveValue('Prueba local');
  await invitation.getByRole('button', { name: 'Cancelar' }).click();
  await expect(invitation).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Agregar usuario' })).toBeFocused();
});

test('usuarios distingue una búsqueda sin resultados y recupera la lista original', async ({ page, baseURL }) => {
  await usersPage(page, baseURL);
  const people = page.getByRole('region', { name: 'Cuentas de la empresa' }).getByRole('row');
  await expect(people.first()).toBeVisible();
  const before = await people.count();
  const search = page.getByRole('searchbox', { name: 'Buscar por nombre, correo o rol' });
  await search.fill('cuenta-inexistente-prueba-468320');
  await expect(page.getByText(/No se encontraron cuentas/)).toBeVisible();
  await page.getByRole('button', { name: 'Limpiar búsqueda' }).click();
  await expect(people).toHaveCount(before);
  await expect(search).toHaveValue('');
});
