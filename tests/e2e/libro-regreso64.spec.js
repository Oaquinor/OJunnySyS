const { test, expect } = require('@playwright/test');
const fs = require('node:fs');
const path = require('node:path');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
const home = '/app';
const account = '/app/workspace/billing';
const link = (scope, name) => scope.getByRole('link', { name, exact: true });
const button = (scope, name) => scope.getByRole('button', { name, exact: true });

test.beforeEach(async ({ page, baseURL }, info) => {
  test.setTimeout(85000);
  const local = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(local.hostname);
  const env = [info.config.webServer].flat().filter(Boolean)[0]?.env || {};
  const environments = [env, process.env].flatMap(e =>
    [e.ASPNETCORE_ENVIRONMENT, e.DOTNET_ENVIRONMENT].filter(Boolean));
  test.skip(!environments.length || environments.some(x => x !== 'Development'),
    'Solo E2E local en Development. Para servidor reutilizado declarar ASPNETCORE_ENVIRONMENT=Development.');
  await page.context().route('**/*', route => {
    const req = route.request();
    const url = new URL(req.url());
    if (url.origin !== local.origin) return route.abort();
    if (req.method() !== 'GET' && !['/account/login', '/_blazor/negotiate', '/_blazor/disconnect'].includes(url.pathname)) {
      return route.abort();
    }
    return route.continue();
  });
  await openLocalWorkspace(page, baseURL, home);
});

test('Regreso recupera la ruta y la interacción tras una negociación sin transporte', async ({ page, baseURL }) => {
  const url = new URL('/app?ensayo=regreso64', baseURL).href;
  const notice = page.locator('#blazor-error-ui');
  await expect(notice).toBeHidden();
  // Simular una sola indisponibilidad en el cliente. El aviso y su gesto son los de Blazor.
  const negotiate = new URL('/_blazor/negotiate', baseURL);
  let outage = false;
  await page.route(u => u.origin === negotiate.origin && u.pathname === negotiate.pathname, async route => {
    expect(route.request().method()).toBe('POST');
    outage = true;
    await route.fulfill({ status: 200, json: { negotiateVersion: 1, connectionId: 'local64',
      connectionToken: 'ensayo-local64', availableTransports: [] } });
  }, { times: 1 });
  await page.goto(url);
  const reload = link(notice, 'Recargar');
  await expect(reload).toBeVisible({ timeout: 16000 });
  expect(outage).toBe(true);
  await expect(page).toHaveURL(url);
  const [response] = await Promise.all([
    page.waitForResponse(r => r.request().isNavigationRequest() && r.request().method() === 'GET' &&
      r.request().frame() === page.mainFrame(), { timeout: 12000 }),
    waitForInteractiveRender(page),
    reload.click(),
  ]);
  expect(response.status()).toBe(200);
  expect(response.url()).toBe(url);
  await expect(page).toHaveURL(url);
  await expect(notice).toBeHidden();
  await expect(page.getByRole('heading', { name: 'Resumen del negocio', exact: true })).toBeVisible();
  await button(page, 'Organizar tablero').click();
  await expect(page.locator('#dashboard-organizer')).toBeVisible();
  await button(page, 'Cerrar organización').click();
  await expect(page.locator('#dashboard-organizer')).toBeHidden();
});

// Evidencia separada, excluida del CSV de operaciones integradas.
// El origen es el render MVC local de qa/checkout/Program.cs. No se inicia ninguna sesión de pago.
async function fromTemplate(page, baseURL, info, id, label) {
  info.annotations.push({ type: 'plantilla-local', description: id + ' · solo enlace en vista sintética' });
  const fixture = path.resolve(__dirname, '../../../qa/checkout/preview.html');
  const source = path.resolve(__dirname, '../../src/OJunnySyS.Web/Views/Workspace/CardNetCheckout.cshtml');
  const html = fs.readFileSync(fixture, 'utf8');
  const links = s => s.match(/<a\b[^>]*>[\s\S]*?<\/a>/g);
  expect(links(html)).toHaveLength(2);
  expect(links(html)).toEqual(links(fs.readFileSync(source, 'utf8')));
  expect(html).toContain('SESION-SINTETICA');
  expect(html).toContain('QA-000045');
  const preview = new URL('/__ensayo64/plantilla-local', baseURL).href;
  const destination = new URL(account, baseURL).href;
  // Tras autenticar al usuario local solo se permiten lecturas en el mismo origen.
  let attempts = 0;
  await page.route('**/*', route => {
    const req = route.request();
    if (req.method() !== 'GET') {
      if (new URL(req.url()).pathname !== '/_blazor/disconnect') attempts++;
      return route.abort();
    }
    if (req.url() === preview) return route.fulfill({ status: 200, contentType: 'text/html; charset=utf-8',
      headers: { 'Content-Security-Policy': "form-action 'none'; default-src 'self'; connect-src 'none'" }, body: html });
    return route.fallback();
  });
  await page.goto(preview);
  await expect(page.getByRole('heading', { name: 'Continuar a CardNET' })).toBeVisible();
  await expect(page.locator('main')).toContainText('QA-000045');
  const back = link(page, label);
  await expect(back).toHaveAttribute('href', account);
  const [response] = await Promise.all([
    page.waitForResponse(r => r.request().isNavigationRequest() && r.url() === destination),
    back.click(),
  ]);
  expect(response.request().method()).toBe('GET');
  expect(response.status()).toBe(200);
  await expect(page).toHaveURL(destination);
  await expect(page.getByRole('heading', { name: 'Plan y facturas', exact: true })).toBeVisible();
  await expect(link(page, 'Volver a Mi empresa')).toHaveAttribute('href', '/app/workspace');
  await expect(page.locator('input[name="SESSION"]')).toHaveCount(0);
  expect(attempts).toBe(0);
}

test('Plantilla local A0905 abre Plan y facturas desde el logotipo', async ({ page, baseURL }, info) => {
  await fromTemplate(page, baseURL, info, 'A0905', 'Volver a Plan y facturas');
});

test('Plantilla local A0907 vuelve sin enviar el formulario desde el enlace de cancelar', async ({ page, baseURL }, info) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await fromTemplate(page, baseURL, info, 'A0907', 'Cancelar y volver');
});
