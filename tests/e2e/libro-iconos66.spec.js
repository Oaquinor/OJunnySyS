const { test, expect } = require('@playwright/test');
const path = require('node:path');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ serviceWorkers: 'block', trace: 'off', video: 'off', screenshot: 'off' });
test.describe.configure({ timeout: 150_000 });

const catalog = 'svg[data-oj-icon]';
const screens = [
  ['reports', 'button', 'Imprimir', 'print'],
  ['sales', 'link', 'Nueva factura', 'add'],
  ['crm', 'button', 'Nueva oportunidad', 'add'],
  ['products', 'button', 'Nuevo producto', 'add'],
  ['pos', 'button', 'Buscar', 'search'],
];

async function checkIcons(page, screen, width, anchor) {
  await expect(anchor.first(), screen).toBeVisible({ timeout: 25_000 });
  await page.evaluate(async () => {
    await document.fonts.ready;
    await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
  });
  const icons = page.locator(catalog + ':visible');
  const result = await icons.evaluateAll(list => {
    const invalid = [], names = new Set();
    for (const svg of list) {
      const name = svg.dataset.ojIcon;
      const { width, height } = svg.getBoundingClientRect();
      const drawing = svg.getBBox();
      names.add(name);
      if (!name.trim() || svg.querySelector('[data-unknown-icon]') || (svg.getAttribute('aria-hidden') !== 'true' && !(svg.getAttribute('role') === 'img' && svg.getAttribute('aria-label')?.trim())) ||
          svg.getAttribute('focusable') !== 'false' || svg.tabIndex >= 0 ||
          (!drawing.width && !drawing.height) || Math.min(width, height) < 8 ||
          Math.max(width, height) > 64 || Math.abs(width - height) > 1) {
        invalid.push([name, width, height, svg.outerHTML.slice(0, 240)]);
      }
    }
    const root = document.documentElement;
    return { count: list.length, distinct: names.size, overflow: root.scrollWidth - root.clientWidth, invalid };
  });
  console.log(screen, width, JSON.stringify(result));
  expect.soft(result.count, screen).toBeGreaterThan(0);
  expect.soft(result.invalid, screen).toEqual([]);
  expect.soft(result.overflow, screen).toBeLessThanOrEqual(1);
  // Playwright calcula el nombre accesible, incluido aria-labelledby y texto para lectores.
  for (const role of ['button', 'link']) {
    const unnamed = page.getByRole(role, { name: /^\s*$/ }).filter({ has: icons });
    await expect.soft(unnamed, screen + ' ' + role).toHaveCount(0, { timeout: 1000 });
  }
  if (process.env.OJ66_SHOTS) {
    await page.screenshot({
      path: path.join(process.env.OJ66_SHOTS, screen + '-' + width + '.png'),
      fullPage: false, animations: 'disabled', caret: 'hide', scale: 'css',
    });
  }
}

for (const [width, height] of [[1366, 820], [390, 844]]) {
  test.describe('Catálogo SVG ' + width, () => {
    test.use({ viewport: { width, height }, hasTouch: width < 768, reducedMotion: width < 768 ? 'reduce' : 'no-preference' });

    test('Acceso MVC, informes, menú, ventas, CRM, productos y POS', async ({ page, baseURL, context }) => {
      const local = new URL(baseURL);
      expect(['localhost', '127.0.0.1', '[::1]']).toContain(local.hostname);
      await context.route(/^https?:/, route => new URL(route.request().url()).origin === local.origin
        ? route.continue() : route.abort());

      await page.goto('/account/login');
      await checkIcons(page, 'login', width, page.getByRole('button', { name: 'Iniciar sesión', exact: true })
        .locator('svg[data-oj-icon="unlock"]:visible'));

      for (const [screen, role, label, icon] of screens) {
        const url = '/app/' + screen;
        if (screen === 'reports') await openLocalWorkspace(page, baseURL, url);
        else if (screen === 'pos') {
          // La terminal usa un punto de entrada distinto al circuito de los informes.
          await page.goto(url);
          await expect(page.locator('#pos-search')).toBeVisible({ timeout: 45_000 });
          await expect(page.locator('#pos-register')).toBeEnabled();
        } else await Promise.all([waitForInteractiveRender(page), page.goto(url)]);
        await expect(page).toHaveURL(url);
        const action = page.getByRole(role, { name: label, exact: true });
        await checkIcons(page, screen, width, action.locator('svg[data-oj-icon="' + icon + '"]:visible'));
        if (screen === 'reports') {
          await expect(page.locator('.report-heading svg[data-oj-icon="download"]')).toBeVisible();
          const modules = page.getByRole('button', { name: 'Módulos', exact: true });
          await modules.press('Enter');
          const menu = page.locator('#module-switcher');
          const query = menu.getByRole('searchbox');
          await expect(query).toBeFocused();
          await checkIcons(page, 'menu', width, menu.locator('a svg[data-oj-icon]:visible'));
          await query.press('Escape');
          await expect(menu).toBeHidden();
          await expect(modules).toBeFocused();
        }
      }
    });
  });
}



test('A0254 · apertura CerteCF por teclado se intercepta antes de salir del equipo', async ({ page, context, baseURL }) => {
  const local = new URL(baseURL);
  const portal = 'https://ecf.dgii.gov.do/certecf/';
  const external = [];
  await context.route(/^https?:/, async route => {
    const request = route.request();
    if (new URL(request.url()).origin === local.origin) return route.continue();
    if (request.resourceType() === 'stylesheet' && new URL(request.url()).hostname === 'fonts.googleapis.com') return route.abort();
    external.push({ url: request.url(), method: request.method(), referrer: request.headers().referer || '' });
    return route.abort();
  });
  await openLocalWorkspace(page, baseURL, '/app/settings/electronic-certification');
  const link = page.getByRole('link', { name: 'Abrir portal CerteCF en otra pestaña' });
  await expect(link).toHaveAttribute('href', portal);
  await expect(link).toHaveAttribute('target', '_blank');
  await expect(link).toHaveAttribute('rel', 'noopener noreferrer');
  const [popup] = await Promise.all([context.waitForEvent('page'), link.press('Enter')]);
  await expect.poll(() => external).toEqual([{ url: portal, method: 'GET', referrer: '' }]);
  await popup.close();
  await expect(page).toHaveURL('/app/settings/electronic-certification');
});
