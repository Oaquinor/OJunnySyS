const { test, expect } = require('@playwright/test');

test('el fallback offline informa sobre borradores y ofrece reintentar sin aparentar cobros', async ({ page }) => {
  await page.route('**/health/live', route => route.abort());
  await page.goto('/offline.html');

  await expect(page.getByRole('heading', { name: 'Tu equipo está sin conexión' })).toBeVisible();
  await expect(page.getByText(/una venta solo se confirma cuando el servidor responde/i)).toBeVisible();
  await expect(page.getByText(/su borrador se conserva cifrado en este dispositivo/i)).toBeVisible();

  await page.getByRole('button', { name: 'Comprobar conexión' }).click();
  await expect(page.getByRole('status')).toHaveText(/Aún no podemos conectar/i);
});

test('service worker muestra el fallback al abrir el POS sin red', async ({ browser, baseURL }) => {
  const context = await browser.newContext({ serviceWorkers: 'allow' });
  let page = await context.newPage();

  try {
    await page.goto(baseURL);
    const workerResponse = await page.evaluate(async () => {
      const response = await fetch('/service-worker.js');
      return { status: response.status, contentType: response.headers.get('content-type') };
    });
    expect(workerResponse.status, JSON.stringify(workerResponse)).toBe(200);
    await page.evaluate(() => navigator.serviceWorker.register('/service-worker.js', { scope: '/' }));
    await page.waitForFunction(async () => (await navigator.serviceWorker.getRegistrations()).some(registration => registration.active), { timeout: 15_000 });
    await page.close();
    page = await context.newPage();
    await page.goto(baseURL);
    await page.waitForFunction(() => Boolean(navigator.serviceWorker.controller), { timeout: 20_000 });
    await context.setOffline(true);
    await page.goto(new URL('/app/pos/client', baseURL).toString(), { waitUntil: 'domcontentloaded' });

    await expect(page.getByRole('heading', { name: 'Tu equipo está sin conexión' })).toBeVisible();
    await expect(page.getByText(/una venta solo se confirma cuando el servidor responde/i)).toBeVisible();
    await expect(page.getByRole('link', { name: 'Ir al POS cliente al reconectar' })).toHaveAttribute('href', '/app/pos/client');
    await page.getByRole('button', { name: 'Comprobar conexión' }).click();
    await expect(page.getByRole('status')).toHaveText(/Aún no podemos conectar/i);
  } finally {
    await context.setOffline(false).catch(() => {});
    await context.close().catch(() => {});
  }
});
