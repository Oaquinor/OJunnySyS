const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

const tenants = '/platform/tenants';
const billing = '/platform/billing';
const invoices = '/app/workspace/billing';
const home = '/app';
const button = (root, name) => root.getByRole('button', { name, exact: true });
const heading = (page, name) => expect(page.getByRole('heading', { name, exact: true })).toBeVisible();
const owners = page => page.getByRole('navigation', { name: 'Administración de plataforma' });
const trialRow = (page, trial) => page.locator('tbody tr')
  .filter({ has: page.getByText('/' + trial.slug, { exact: true }) })
  .filter({ has: page.getByRole('cell', { name: trial.email, exact: true }) });

test.use({ screenshot: 'off', trace: 'off', video: 'off', serviceWorkers: 'block' });
test.describe.configure({ timeout: 115000 });

async function isolate(context, baseURL, testPlan = '') {
  const local = new URL(baseURL);
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(local.hostname);
  await context.route('**/*', route => {
    const request = route.request();
    const url = new URL(request.url());
    if (url.origin !== local.origin) return route.abort();
    if (testPlan && request.method() === 'POST' && url.pathname === '/platform/plans') {
      const data = new URLSearchParams(request.postData() || '');
      return data.get('Code') === testPlan && data.get('Name') === 'Ensayo local 63' ? route.continue() : route.abort();
    }
    // Bloquear incluso un envío accidental desde los dos paneles económicos.
    if (request.method() !== 'GET' && (url.pathname.startsWith(billing) ||
        url.pathname.startsWith(invoices) || url.pathname.startsWith('/platform/plans'))) return route.abort();
    return route.continue();
  });
}

test.beforeEach(async ({ context, baseURL }, info) => {
  const fixture = info.title.startsWith('Plataforma exige') && process.env.OJUNNYSYS_E2E_SYNTHETIC_PLANS === '1';
  if (fixture) localOnly(info);
  await isolate(context, baseURL, fixture ? 'qa-' + info.testId.slice(0, 10) : '');
});
test.afterEach(async ({ page }) => { await page.close(); });

async function follow(page, scope, path, text) {
  const link = scope.locator('a[href="' + path + '"]');
  await expect(link).toContainText(text);
  // También en el enlace a la página actual se exige una respuesta nueva del servidor.
  const [response] = await Promise.all([
    page.waitForResponse(r => r.request().isNavigationRequest() &&
      r.request().method() === 'GET' && new URL(r.url()).pathname === path),
    link.click(),
  ]);
  expect(response.status()).toBe(200);
  await expect(page).toHaveURL(path);
  if (path === tenants) {
    await heading(page, 'Empresas y accesos');
    await heading(page, 'Espacios de empresa');
    await expect(page.getByRole('region', { name: 'Catálogo de planes' })).toBeVisible();
  } else if (path === billing) {
    await heading(page, 'Suscripciones y cobros');
    await heading(page, 'Pagos pendientes de conciliación');
    await heading(page, 'Contratos de empresa');
  } else {
    await heading(page, 'Resumen del negocio');
    await expect(button(page, 'Organizar tablero')).toBeEnabled();
  }
}

test('Plataforma recorre empresas y cobros desde cada menú y vuelve al resumen', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, home);
  await page.goto(tenants);
  const nav = owners(page);
  const top = page.locator('main header');
  await follow(page, nav, tenants, 'Empresas');
  await follow(page, nav, billing, 'Suscripciones y cobros');
  await follow(page, nav, billing, 'Suscripciones y cobros');
  await follow(page, nav, tenants, 'Empresas y planes');
  await follow(page, nav, home, 'Espacio de trabajo');
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(billing);
  await follow(page, top, tenants, 'Empresas');
  await follow(page, top, home, 'Volver al sistema');
  await page.goto(billing);
  await follow(page, nav, home, 'Espacio de trabajo');
});

test('Plataforma cierra sesión desde Plan y facturas y exige autenticación al regresar', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, home);
  await page.goto(invoices);
  await heading(page, 'Plan y facturas');
  const [logout] = await Promise.all([
    page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname === '/account/logout'),
    button(page.locator('header'), 'Cerrar sesión').click(),
  ]);
  expect(logout.status()).toBe(302);
  await heading(page, 'Bienvenido');
  await page.goto(invoices);
  await expect(page).toHaveURL(/\/account\/login(?:\?|$)/i);
  await heading(page, 'Bienvenido');
  await expect(page.getByRole('heading', { name: 'Plan y facturas' })).toHaveCount(0);
});

// Validación negativa separada de la cobertura de facturación. Nunca se envía un plan.
test('Plataforma exige elegir un plan antes de generar factura sin enviar la contratación', async ({ page, baseURL }, info) => {
  await openLocalWorkspace(page, baseURL, home);
  if (process.env.OJUNNYSYS_E2E_SYNTHETIC_PLANS === '1') {
    // El catálogo desechable se prepara vacío. Esta ficha no genera contratos ni facturas.
    await page.goto(tenants);
    const plans = page.locator('form[action="/platform/plans"]');
    if (await plans.count() === 1) {
      const code = 'qa-' + info.testId.slice(0, 10);
      const create = plans.last();
      for (const [field,value] of Object.entries({Code:code,Name:'Ensayo local 63',MonthlyPrice:'10.00',CurrencyCode:'DOP',MaxUsers:'10',MaxProducts:'100'}))
        await create.locator('[name="' + field + '"]').fill(value);
      await button(create,'Crear plan').click();
      await expect(plans).toHaveCount(2);
    }
  }
  await page.goto(invoices);
  await heading(page, 'Plan y facturas');
  const form = page.locator('form[action="/app/workspace/billing/start"]');
  test.skip(await form.count() !== 1, 'La semilla no ofrece contratación inicial.');
  const plan = form.locator('select[name="planCode"]');
  await expect(plan).toHaveValue('');
  const attempts = [];
  page.on('request', r => {
    if (r.method() === 'POST' && new URL(r.url()).pathname.startsWith(invoices)) attempts.push(r.method());
  });
  await plan.evaluate(el => {
    el.addEventListener('invalid', () => el.dataset.invalidPlan = 'yes', { once: true });
  });
  await button(form, 'Continuar y generar factura').click();
  await expect(plan).toHaveAttribute('data-invalid-plan', 'yes');
  expect(await plan.evaluate(el => el.validity.valueMissing && !!el.validationMessage)).toBe(true);
  await expect(plan).toBeFocused();
  await expect(page).toHaveURL(invoices);
  expect(attempts).toHaveLength(0);
});

function localOnly(info) {
  const server = info.config.webServer?.env || {};
  const settings = { ...process.env, ...server };
  const provider = [process.env, server].some(env => Object.entries(env).some(([k, v]) =>
    !!v && !/^(false|0)$/i.test(v) && /^(Email__Smtp__Host|Email__Provider|OJUNNYSYS_E2E_SMTP_HOST|CardNet__.+|OJUNNYSYS_E2E_CARDNET_.+)$/i.test(k)));
  test.skip(process.env.OJUNNYSYS_E2E_LOCAL_INVITATIONS !== '1' || provider ||
    (settings.ASPNETCORE_ENVIRONMENT || settings.DOTNET_ENVIRONMENT) !== 'Development' ||
    (settings.DOTNET_ENVIRONMENT && settings.DOTNET_ENVIRONMENT !== 'Development'),
    'Solo semilla local de Development con enlaces locales y sin SMTP ni proveedor.');
}

// El segundo caso usa exclusivamente el identificador producido por el primero.
// La empresa ficticia queda suspendida si hay un plan disponible en la semilla.
test.describe(() => {
  test.describe.configure({ mode: 'serial' });
  let trial;
  test('Plataforma crea una empresa ficticia y confirma localmente su administrador', async ({ page, baseURL }, info) => {
    localOnly(info);
    await openLocalWorkspace(page, baseURL, home);
    await page.goto(tenants);
    const slug = 'ensayo63-' + randomUUID().slice(0, 12).replace('-', '');
    const email = slug + '@ojunny.test';
    const name = 'Empresa de ensayo ' + slug;
    const temporary = 'Local63!' + randomUUID();
    const form = page.locator('form[action="/platform/tenants"]');
    const row = trialRow(page, { slug, email });
    await expect(row).toHaveCount(0);
    for (const [field, value] of Object.entries({
      Name: name, Slug: slug, OwnerEmail: email, AdministratorName: 'Responsable de ensayo',
      AdministratorEmail: email, InitialPassword: temporary,
    })) await form.locator('[name="' + field + '"]').fill(value);
    await button(form, 'Crear espacio de prueba').click();
    await expect(page.getByRole('status')).toContainText('El espacio ' + name + ' quedó creado. Confirma el correo administrador con el enlace local');
    await expect(row).toHaveCount(1);
    await expect(row.locator('strong').first()).toHaveText(name);
    await expect(row.locator('td').nth(3)).toHaveText('1');
    await expect(row.locator('td').nth(4)).toHaveText('Prueba');
    const statusPath = await row.locator('form[action$="/status"]').getAttribute('action');
    expect(statusPath).toMatch(/^\/platform\/tenants\/[0-9a-f-]{36}\/status$/i);
    const confirm = page.getByRole('link', { name: 'Confirmar el correo del administrador', exact: true });
    expect(await confirm.evaluate(a => a.origin === location.origin && a.pathname === '/account/confirm-email')).toBe(true);
    await confirm.click();
    await heading(page, 'Correo confirmado');
    await expect(page.getByText('Tu correo está confirmado. Ya puedes iniciar sesión.', { exact: true })).toBeVisible();
    await page.goto(tenants);
    await expect(row).toHaveCount(1);
    await expect(row.locator('td').nth(3)).toHaveText('1');
    await expect(row.locator('td').nth(4)).toHaveText('Prueba');
    await expect(confirm).toHaveCount(0);
    trial = { slug, email, statusPath, temporary };
  });

  test('Plataforma suspende solo su empresa ficticia y bloquea la sesión de esa empresa', async ({ page, baseURL, browser }, info) => {
    localOnly(info);
    test.skip(!trial, 'Ejecutar el grupo junto con la creación de su empresa propia.');
    await openLocalWorkspace(page, baseURL, home);
    await page.goto(tenants);
    const row = trialRow(page, trial);
    await expect(row).toHaveCount(1);
    await expect(row.locator('td').nth(4)).toHaveText('Prueba');
    const plan = row.locator('select[name="planCode"]');
    const available = plan.locator('option:not([disabled])').first();
    test.skip(await available.count() === 0, 'Se necesita un plan disponible. No se crean ni se editan planes.');
    const code = await available.getAttribute('value');
    expect(code).toBeTruthy();
    const forms = row.locator('form[action="' + trial.statusPath + '"]');
    await page.route('**/platform/tenants/*/status', route =>
      route.request().url() === new URL(trial.statusPath, baseURL).href ? route.continue() : route.abort());
    await plan.selectOption(code);
    await button(forms, 'Activar con plan').click();
    await expect(row.locator('td').nth(4)).toHaveText('Activa');
    await expect(plan).toHaveValue(code);
    const separate = await browser.newContext({ baseURL, serviceWorkers: 'block' });
    try {
      await isolate(separate, baseURL);
      const member = await separate.newPage();
      await member.goto('/account/login');
      await member.getByLabel('Correo electrónico').fill(trial.email);
      await member.getByLabel('Contraseña', { exact: true }).fill(trial.temporary);
      await button(member, 'Iniciar sesión').click();
      await heading(member, 'Crea tu nueva contraseña');
      const next = 'Local63!' + randomUUID();
      await member.getByLabel('Contraseña temporal').fill(trial.temporary);
      await member.getByLabel('Nueva contraseña', { exact: true }).fill(next);
      await member.getByLabel('Repite la nueva contraseña').fill(next);
      await button(member, 'Guardar contraseña').click();
      await expect(member).toHaveURL(home);
      await heading(member, 'Resumen del negocio');
      await button(forms, 'Suspender').click();
      await expect(page.getByRole('status')).toHaveText('Empresa suspendida. Sus usuarios ya no pueden operar.');
      await page.reload();
      await expect(row.locator('td').nth(4)).toHaveText('Suspendida');
      await expect(button(forms, 'Suspender')).toHaveCount(0);
      await expect(button(forms, 'Activar con plan')).toBeEnabled();
      await member.goto(home);
      await expect(member).toHaveURL('/account/tenant-unavailable');
      await heading(member, 'No hay una empresa activa');
      await expect(member.getByRole('heading', { name: 'Resumen del negocio' })).toHaveCount(0);
    } finally {
      await separate.close();
    }
  });
});
