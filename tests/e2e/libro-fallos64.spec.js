const { test, expect } = require('@playwright/test');
const { openLocalWorkspace } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
test.describe.configure({ timeout: 135_000 });
const path = '/app/cooperative';
const modal = page => page.locator('#components-reconnect-modal');
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const tabs = page => page.getByRole('navigation', { name: 'Apartados de cooperativa' });

test.beforeEach(async ({ page, baseURL, browserName }) => {
  test.skip(browserName !== 'chromium', 'Transporte local de Chromium.');
  const target = new URL(baseURL);
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(target.hostname);
  await page.context().route(/^https?:/, route =>
    new URL(route.request().url()).origin === target.origin ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, path);
});

async function choose(page, tab, label) {
  const item = button(tabs(page), tab);
  await item.click();
  await expect(item).toHaveAttribute('aria-pressed', 'true');
  await expect(item).toBeEnabled();
  await expect(page.getByRole('region', { name: 'Buscar en cooperativa' }).getByRole('searchbox')).toHaveAccessibleName(label);
}

test('conexión reintenta tras agotar las negociaciones y conserva el circuito activo', async ({ page, baseURL }) => {
  const origin = new URL(baseURL);
  // Este puente deja pasar ambos sentidos al servidor local sin leer ni modificar las tramas.
  let socket, upstream;
  await page.routeWebSocket(url => url.host === origin.host && url.pathname === '/_blazor', ws => {
    socket = ws;
    upstream = ws.connectToServer();
  });
  await page.clock.install();
  const connected = page.waitForResponse(r => new URL(r.url()).pathname === '/_blazor/negotiate' && r.ok());
  await page.reload();
  await connected;
  await expect.poll(() => Boolean(socket && upstream)).toBe(true);
  // El primer clic tras la recarga puede preceder a la hidratación del HTML.
  await expect(async () => {
    const tab = button(tabs(page), 'Préstamos');
    if (await tab.getAttribute('aria-pressed') !== 'true') await tab.click();
    expect(await tab.getAttribute('aria-pressed')).toBe('true');
  }).toPass({ timeout: 20_000, intervals: [250, 500, 1000] });
  await expect(button(tabs(page), 'Préstamos')).toBeEnabled();
  let reloads = 0;
  page.on('framenavigated', frame => { if (frame === page.mainFrame()) reloads++; });
  const negotiate = url => url.origin === origin.origin && url.pathname === '/_blazor/negotiate';
  let failures = 0;
  const interrupt = async route => {
    failures++;
    await route.fulfill({ status: 503, body: '' });
  };
  await page.route(negotiate, interrupt);
  const dialog = modal(page);
  const retry = button(dialog, 'Reintentar');
  try {
    // Cortar solo este WebSocket. El servidor sigue atendiendo las demás pestañas.
    await Promise.all([socket.close({ code: 4000 }), upstream.close({ code: 4000 })]);
    await expect(dialog).toBeVisible();
    // Adelantar únicamente los temporizadores del navegador, sin sustituir el gestor de Blazor.
    await expect.poll(async () => {
      if (!await retry.isVisible()) await page.clock.runFor(31_000);
      return retry.isVisible();
    }, { timeout: 65_000, intervals: [100, 150, 250] }).toBe(true);
    expect(failures).toBeGreaterThan(1);
    await expect(dialog).toContainText('No fue posible restablecer la conexión');
  } finally {
    await page.unroute(negotiate, interrupt);
  }
  const restored = page.waitForResponse(r => negotiate(new URL(r.url())) && r.ok());
  await retry.press('Enter');
  await restored;
  await expect(dialog).toBeHidden();
  await expect(button(tabs(page), 'Préstamos')).toHaveAttribute('aria-pressed', 'true');
  await choose(page, 'Movimientos', 'Referencia o código de cuenta');
  expect(reloads).toBe(0);
});

test('conexión reanuda una pausa aceptada por el servidor y vuelve a responder sin recargar', async ({ page }) => {
  await choose(page, 'Préstamos', 'Propósito, nombre o código de afiliado');
  let reloads = 0;
  page.on('framenavigated', frame => { if (frame === page.mainFrame()) reloads++; });
  // API pública de .NET 10. La aceptación de la pausa proviene del servidor.
  const paused = await page.evaluate(() => window.Blazor.pauseCircuit());
  expect(paused).toBe(true);
  const dialog = modal(page);
  await expect(dialog).toBeVisible();
  await expect(dialog).toContainText('El servidor pausó la sesión');
  const resume = button(dialog, 'Reanudar');
  await expect(resume).toBeVisible();
  const negotiated = page.waitForResponse(r => new URL(r.url()).pathname === '/_blazor/negotiate' && r.ok());
  await resume.click();
  await negotiated;
  await expect(dialog).toBeHidden();
  await choose(page, 'Cuentas', 'Código de cuenta, banco o afiliado');
  expect(reloads).toBe(0);
});
