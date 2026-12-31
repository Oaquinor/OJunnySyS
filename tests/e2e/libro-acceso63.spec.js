const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block', storageState: { cookies: [], origins: [] } });
const button = (s, name) => s.getByRole('button', { name, exact: true });
const link = (s, name) => s.getByRole('link', { name, exact: true });
const heading = (s, name) => s.getByRole('heading', { name, exact: true });
const modal = (s, name) => s.getByRole('dialog', { name, exact: true });
const tasks = page => page.getByRole('region', { name: 'Accesos por tarea' });
const key = () => randomUUID().slice(0, 10);
const freshPassword = () => 'Ensayo!9-' + randomUUID();
const web = (page, path) => Promise.all([waitForInteractiveRender(page), page.goto(path)]);

test.beforeEach(async ({ page, baseURL }, info) => {
  test.setTimeout(150_000);
  const local = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(local.hostname);
  const servers = [info.config.webServer].flat().filter(Boolean);
  const environments = [process.env, ...servers.map(server => server.env || {})];
  test.skip(process.env.OJUNNYSYS_E2E_LOCAL_INVITATIONS !== '1' ||
    environments.some(env => !!env.OJUNNYSYS_E2E_SMTP_HOST || !!env.Email__Smtp__Host ||
      !!env.ASPNETCORE_ENVIRONMENT && env.ASPNETCORE_ENVIRONMENT !== 'Development' ||
      !!env.DOTNET_ENVIRONMENT && env.DOTNET_ENVIRONMENT !== 'Development'),
    'Solo sobre el servidor de ensayo local en Development sin SMTP.');
  await page.context().route('**/*', route => new URL(route.request().url()).origin === local.origin
    ? route.continue() : route.abort());
  await page.setViewportSize({ width: 1366, height: 900 });
});

test.afterEach(async ({ page }) => { await page.close(); });

async function access(page, email, password, path) {
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(path));
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill(password);
  await Promise.all([waitForInteractiveRender(page), button(page, 'Iniciar sesión').click()]);
  await expect(page).toHaveURL(path);
}

// El valor de los enlaces locales se mantiene en el navegador.
async function localLink(anchor, path) {
  await expect(anchor).toBeVisible();
  expect(await anchor.evaluate((a, route) => a.origin === location.origin && a.pathname === route, path)).toBe(true);
  await anchor.click();
}

async function newWorkspace(page, path) {
  const id = key();
  const email = 'espacio-' + id + '@ojunny.test';
  const password = freshPassword();
  await page.goto('/account/register');
  await page.getByLabel('Nombre de la empresa').fill('Empresa de ensayo ' + id);
  await page.getByLabel('Nombre del responsable').fill('Responsable de ensayo');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill(password);
  await page.getByLabel('Confirma la contraseña').fill(password);
  await button(page, 'Crear espacio de prueba').click();
  await localLink(link(page, 'Confirmar correo en este entorno local'), '/account/confirm-email');
  await expect(heading(page, 'Correo confirmado')).toBeVisible();
  await access(page, email, password, path);
  return id;
}

test('Acceso · solicitar otro enlace tras una confirmación incompleta sin enviar correo', async ({ page }) => {
  await page.goto('/account/confirm-email');
  await expect(heading(page, 'No se pudo confirmar')).toBeVisible();
  await link(page, 'Solicitar otro enlace').click();
  await expect(page).toHaveURL('/account/resend-confirmation');
  await expect(heading(page, 'Solicita otro enlace')).toBeVisible();
  await expect(page.getByLabel('Correo electrónico')).toHaveValue('');
});

test.describe(() => {
  test.use({ javaScriptEnabled: false });
  test('Acceso · volver al sistema desde la ruta de página no encontrada del POS', async ({ page }) => {
    await page.goto('/pos-client-not-found');
    await expect(heading(page, 'Página no encontrada')).toBeVisible();
    const back = link(page, 'Ir al sistema');
    await expect(back).toHaveAttribute('href', '/app');
    const [response] = await Promise.all([
      page.waitForResponse(r => r.request().isNavigationRequest() && new URL(r.url()).pathname === '/app'),
      back.click(),
    ]);
    expect(response.status()).toBe(302);
    await expect(page).toHaveURL(/\/account\/login\?/);
    await expect(page.locator('input[name="ReturnUrl"]')).toHaveValue('/app');
    await expect(heading(page, 'Bienvenido')).toBeVisible();
  });
});

test('Acceso · consultar detalles sin sesión ni empresa desde la navegación interna', async ({ page }) => {
  await web(page, '/not-found');
  await link(page, 'Volver al sistema').click();
  await expect(heading(page, 'Tu cuenta no tiene una empresa activa')).toBeVisible();
  await expect(link(page, 'Abrir administración de empresas')).toHaveCount(0);
  await link(page, 'Ver detalles de acceso').click();
  await expect(page).toHaveURL('/account/tenant-unavailable');
  await expect(heading(page, 'No hay una empresa activa')).toBeVisible();
  await expect(button(page, 'Cerrar sesión')).toBeVisible();
});

test('Acceso · cerrar tareas en POS y completar el primer cliente desde Mi empresa', async ({ page }) => {
  const id = await newWorkspace(page, '/app');
  await button(page, 'Módulos').click();
  await expect(link(tasks(page), 'Cambiar empresa')).toHaveCount(0);
  await link(tasks(page), 'Vender').click();
  await expect(page).toHaveURL('/app/pos');
  const toggle = page.locator('#pos-modules-open');
  await expect(toggle).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('#pos-search')).toBeEnabled({ timeout: 60_000 });
  await toggle.click();
  await expect(link(tasks(page), 'Mi empresa')).toBeVisible();
  await button(tasks(page), 'Cerrar').press('Enter');
  await expect(page.locator('#module-switcher')).toHaveCount(0);
  await expect(toggle).toBeFocused();
  await expect(page).toHaveURL('/app/pos');
  await toggle.click();
  await Promise.all([waitForInteractiveRender(page), link(tasks(page), 'Mi empresa').click()]);
  await expect(page).toHaveURL('/app/workspace');
  await expect(heading(page, 'Mi empresa')).toBeVisible();
  await expect(page.locator('#workspace-body')).toContainText('espacio-' + id + '@ojunny.test');
  const step = page.getByRole('article').filter({ hasText: 'Registra tu primer cliente' });
  await step.getByRole('link', { name: /Agregar cliente/ }).click();
  await expect(page).toHaveURL('/app/customers');
  await expect(heading(page, 'Clientes')).toBeVisible();
  await button(page, 'Nuevo cliente').click();
  const form = modal(page, 'Agregar cliente');
  const email = 'cliente-' + id + '@ojunny.test';
  await form.getByLabel('Nombre', { exact: true }).fill('Cliente local ' + id);
  await form.getByLabel('Correo electrónico').fill(email);
  await form.getByLabel('Teléfono').fill('8095550102');
  await button(form, 'Guardar cliente').click();
  await expect(page.locator('tbody tr').filter({ hasText: email })).toHaveCount(1);
  await web(page, '/app/workspace');
  await expect(step.getByText('Listo', { exact: true })).toBeVisible();
  await expect(step.getByRole('link')).toHaveCount(0);
});

test('Acceso · crear el primer diseño y encontrarlo tras volver al centro de reportes', async ({ page }) => {
  const path = '/app/reports/designer';
  const id = await newWorkspace(page, path);
  const field = page.getByLabel('Nombre del diseño');
  await field.fill('Borrador local sin guardar');
  await field.press('Tab');
  await button(page, 'Centro de reportes').click();
  await expect(page.getByText('Aún no hay diseños guardados')).toBeVisible();
  await button(page, 'Crear primer diseño').click();
  await expect(field).toHaveValue('Nuevo diseño');
  await expect(page.locator('#designer-paper')).toContainText('Cambios sin guardar');
  const name = 'Formato local ' + id;
  await field.fill(name);
  await field.press('Tab');
  await button(page, 'Guardar diseño').click();
  await expect(page.locator('.success-banner').filter({hasText:'Diseño guardado para esta empresa.'})).toBeVisible();
  await web(page, path);
  await button(page, 'Centro de reportes').click();
  await expect(page.getByRole('article').filter({ hasText: name })).toHaveCount(1);
  await expect(button(page, 'Crear primer diseño')).toHaveCount(0);
});

async function logout(page) {
  const account = page.locator('.workspace-nav-account');
  await Promise.all([
    page.waitForResponse(r => new URL(r.url()).pathname === '/account/logout' &&
      r.request().method() === 'POST' && r.status() === 302),
    button(account, 'Salir').click(),
  ]);
  await expect(page).toHaveURL('/account/login');
  await expect(heading(page, 'Bienvenido')).toBeVisible();
  await page.goto('/app/sales');
  await expect(page).toHaveURL(/\/account\/login\?/);
  await expect(page.locator('input[name="ReturnUrl"]')).toHaveValue('/app/sales');
  await expect(heading(page, 'Historial de ventas')).toHaveCount(0);
}

// No se parte de una cuenta de la semilla. Se invita a un lector en una empresa recién creada.
async function createReader(page) {
  const id = await newWorkspace(page, '/app/users');
  const email = 'lector-' + id + '@ojunny.test';
  const role = 'Lectura local ' + id;
  await button(page, 'Crear rol').click();
  const editor = modal(page, 'Crear rol');
  await editor.getByLabel('Nombre del rol').fill(role);
  await editor.getByRole('checkbox', { name: /^Historial de ventas/ }).check();
  await expect(editor.locator('input:checked')).toHaveCount(1);
  await button(editor, 'Guardar rol').click();
  await expect(editor).toBeHidden();
  await button(page, 'Agregar usuario').click();
  const invite = modal(page, 'Invitar usuario');
  await invite.getByLabel('Nombre completo').fill('Operador local ' + id);
  await invite.getByLabel('Correo electrónico').fill(email);
  for (const selected of await invite.locator('input[type=checkbox]:checked').all()) await selected.uncheck();
  await invite.getByRole('checkbox', { name: new RegExp('^' + role) }).check();
  await expect(invite.locator('input:checked')).toHaveCount(1);
  await button(invite, 'Enviar invitación').click();
  const pending = modal(page, 'La invitación está pendiente');
  await localLink(pending.locator('a'), '/account/accept-invitation');
  const password = freshPassword();
  await page.getByLabel('Nueva contraseña', { exact: true }).fill(password);
  await page.getByLabel('Confirma la contraseña', { exact: true }).fill(password);
  await button(page, 'Guardar contraseña').click();
  await expect(heading(page, 'Contraseña actualizada')).toBeVisible();
  await web(page, '/app/users');
  await logout(page);
  await access(page, email, password, '/app/sales');
  await expect(heading(page, 'Historial de ventas')).toBeVisible();
  await expect(page.locator('.workspace-nav-account')).toContainText(email);
  await expect(page.locator('#primary-navigation a[href="/app/users"]')).toHaveCount(0);
  const users = await page.request.get('/app/users', { maxRedirects: 0 });
  expect(users.status()).toBe(302);
  expect(new URL(users.headers().location, page.url()).pathname).toBe('/account/denied');
  return { email, password };
}

test('Acceso · cambiar solo la contraseña del lector nuevo y comprobar la salida de sesión', async ({ page }) => {
  const reader = await createReader(page);
  const next = freshPassword();
  const submit = async previous => {
    const form = page.locator('form[action="/account/change-password"]');
    await form.getByLabel('Contraseña temporal').fill(previous);
    await form.getByLabel('Nueva contraseña', { exact: true }).fill(next);
    await form.getByLabel('Repite la nueva contraseña', { exact: true }).fill(next);
    await button(form, 'Guardar contraseña').click();
  };
  await page.goto('/account/change-password');
  await submit(freshPassword());
  await expect(page).toHaveURL('/account/change-password');
  await expect(page.getByRole('alert')).toContainText(/\S/);
  await Promise.all([waitForInteractiveRender(page), submit(reader.password)]);
  await expect(page).toHaveURL('/app');
  await expect(page.locator('.workspace-nav-account')).toContainText(reader.email);
  await logout(page);
  await page.getByLabel('Correo electrónico').fill(reader.email);
  await page.getByLabel('Contraseña', { exact: true }).fill(reader.password);
  await button(page, 'Iniciar sesión').click();
  await expect(page.getByText('Correo o contraseña incorrectos.', { exact: true })).toBeVisible();
  await access(page, reader.email, next, '/app/sales');
  await expect(heading(page, 'Historial de ventas')).toBeVisible();
  await expect(page.locator('.workspace-nav-account')).toContainText(reader.email);
});

test('Acceso · seguir el inicio de sesión de la ruta interna denegada al lector', async ({ page }) => {
  await createReader(page);
  // Una carga HTTP de esta misma ruta la resuelve el middleware. El enlace A0819
  // pertenece al Router de Blazor y se presenta en la navegación interna.
  await page.evaluate(() => window.Blazor.navigateTo('/app/workspace'));
  await expect(heading(page, 'Inicia sesión')).toBeVisible();
  await expect(heading(page, 'Mi empresa')).toHaveCount(0);
  await expect(page.getByText('Accede a tu cuenta para continuar.')).toBeVisible();
  const [response] = await Promise.all([
    page.waitForResponse(r => r.request().isNavigationRequest() && new URL(r.url()).pathname === '/account/login'),
    link(page, 'Ir al inicio de sesión').click(),
  ]);
  // La sesión de lectura sigue autenticada. Login redirige a la portada.
  expect(response.status()).toBe(302);
  await expect(page).toHaveURL('/');
  await expect(page.getByRole('heading', { level: 1, name: /Tu negocio, en orden/ })).toBeVisible();
  await web(page, '/app/sales');
  await expect(heading(page, 'Historial de ventas')).toBeVisible();
});
