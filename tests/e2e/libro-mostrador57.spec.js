const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { writeFileSync } = require('node:fs');
const { openLocalWorkspace } = require('./local-workspace');

const baseline = process.env.OJUNNY_BASELINE === '1';
const catalog = [
  ['Café de origen 250 g', 480],
  ['Caja de degustación', 850],
  ['Cold brew clásico', 220],
  ['Filtro reutilizable', 325],
  ['Vaso térmico', 650],
];

test.use({ hasTouch: true, reducedMotion: 'reduce', viewport: { width: 1366, height: 768 } });

async function create(page, path, data) {
  const result = await page.request.post('/api/v1/' + path, { data, maxRedirects: 0 });
  expect(result.status()).toBe(201);
  return result.json();
}

async function measure(page, info, name) {
  await page.evaluate(async () => {
    await document.fonts.ready;
    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
  });
  // No enfocar ni desplazar la orden para hacer visibles los controles antes de medir.
  const metrics = await page.evaluate(() => {
    const panel = document.querySelector('#pos-order-panel');
    const dock = panel.querySelector('.pos-checkout-dock')?.getBoundingClientRect();
    const shown = el => el && el.getClientRects().length > 0;
    const round = n => Math.round(n * 10) / 10;
    const inside = el => {
      if (!shown(el)) return false;
      const r = el.getBoundingClientRect();
      if (r.width <= 0 || r.height <= 0 || r.top < -0.5 || r.left < -0.5 ||
          r.bottom > innerHeight + 0.5 || r.right > innerWidth + 0.5) return false;
      if (dock?.height && r.bottom > dock.top + 0.5 && r.right > dock.left && r.left < dock.right) return false;
      for (let box = el.parentElement; box; box = box.parentElement) {
        const rect = box.getBoundingClientRect();
        const css = getComputedStyle(box);
        const x = rect.left + box.clientLeft;
        const y = rect.top + box.clientTop;
        if (css.overflowY !== 'visible' && (r.top < y - 0.5 || r.bottom > y + box.clientHeight + 0.5)) return false;
        if (css.overflowX !== 'visible' && (r.left < x - 0.5 || r.right > x + box.clientWidth + 0.5)) return false;
      }
      return true;
    };
    const rows = [...panel.querySelectorAll('.pos-order-line')].map(row => {
      const qty = row.querySelector('input[id^="pos-quantity-"]');
      const r = row.getBoundingClientRect();
      return { top: round(r.top), bottom: round(r.bottom), height: round(r.height),
        quantityWidth: round(qty.getBoundingClientRect().width), lineVisible: inside(row), quantityVisible: inside(qty), quantity: qty?.valueAsNumber };
    });
    const scroll = [...panel.querySelectorAll('[role=region], .pos-line-editor, .pos-payment-editor, .pos-ticket'), panel].filter(shown)
      .map(el => ({ top: el.scrollTop, height: el.clientHeight, content: el.scrollHeight }));
    const containers = [document.documentElement, document.body, ...document.querySelectorAll(
      '.pos-ui-shell, .pos-ui-shell main, .pos-catalog, #pos-order-panel, #pos-order-panel [role=region], .pos-line-editor, .pos-payment-editor, .pos-ticket, .pos-order-line')];
    const overflow = containers.filter(el => shown(el) && el.clientWidth && el.scrollWidth > el.clientWidth + 1)
      .map(el => ({ element: el.id || el.classList[0] || el.tagName, excess: el.scrollWidth - el.clientWidth }));
    return { width: innerWidth, height: innerHeight, rows, scroll, overflow,
      lines: rows.filter(row => row.lineVisible).length,
      quantities: rows.filter(row => row.quantityVisible).length };
  });
  await page.screenshot({ path: info.outputPath(name + '.png'), animations: 'disabled', fullPage: false });
  console.log(name, JSON.stringify(metrics));
  return metrics;
}

test('POS mostrador conserva cinco artículos y mide la venta sin desplazar el panel', async ({ page, context, baseURL }, info) => {
  test.setTimeout(145_000);
  const base = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(base.hostname);
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === base.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, '/app/sales');
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const previous = registers.find(r => r.code === 'MBAR57' && r.name === 'Mostrador');
  const prefix = process.env.OJUNNY_POS_PREFIX ||
    (!previous && registers.some(r => r.code === 'MBAR57') ? 'B' + randomUUID().slice(0, 4).toUpperCase() : 'BAR57');
  expect(prefix).toMatch(/^[A-Z0-9]{3,10}$/);
  const reuse = previous && previous.code === 'M' + prefix;
  const { code, warehouseId } = reuse ? previous : await create(page, 'pos/registers', {
    code: 'M' + prefix, name: prefix === 'BAR57' ? 'Mostrador' : 'Mostrador ' + prefix, warehouseId: registers[0].warehouseId,
  });
  if (!reuse) {
    for (const [index, [name, unitPrice]] of catalog.entries()) {
      await create(page, 'products', { name, sku: prefix + '-0' + (index + 1), category: 'Cafetería',
        unitPrice, stockOnHand: 20, initialUnitCost: 100, taxRateOverride: 0, initialWarehouseId: warehouseId });
    }
  }
  await page.goto('/app/pos');
  const search = page.locator('#pos-search');
  const register = page.locator('#pos-register');
  const panel = page.locator('#pos-order-panel');
  await expect(search).toBeVisible({ timeout: 60_000 });
  await expect(register).toBeEnabled();
  const ready = () => page.waitForResponse(r => r.ok() && r.url().endsWith('/api/v1/pos/parked-sales/?registerCode=' + code));
  if (await register.inputValue() !== code) await Promise.all([ready(), register.selectOption(code)]);
  await search.fill(prefix);
  await Promise.all([ready(), page.getByRole('button', { name: 'Buscar', exact: true }).click()]);
  const products = page.locator('.pos-product-action');
  await expect(products).toHaveCount(5);
  await expect(panel.locator('.pos-order-line')).toHaveCount(0);
  for (const [name] of catalog) {
    await products.filter({ has: page.getByText(name, { exact: true }) }).click();
    await expect(panel.locator('input[aria-label="Cantidad de ' + name + '"]')).toHaveValue('1');
  }
  await expect(panel.locator('.pos-order-line')).toHaveCount(5);
  await expect(page.locator('.pos-draft-state')).toBeVisible();
  await expect(panel.locator('#pos-checkout')).toContainText(/2[.,]525[.,]00/);
  const geometry = [await measure(page, info, 'mostrador-1366')];
  await page.setViewportSize({ width: 1280, height: 720 });
  geometry.push(await measure(page, info, 'mostrador-1280'));
  await page.setViewportSize({ width: 390, height: 844 });
  const open = page.locator('#pos-order-open');
  await expect(open).toBeVisible();
  geometry.push(await measure(page, info, 'mostrador-390'));
  await open.tap();
  await expect(panel).toBeVisible();
  geometry.push(await measure(page, info, 'mostrador-venta-390'));
  writeFileSync(info.outputPath('mostrador-geometria.json'), JSON.stringify({ baseline, geometry }, null, 2));
  if (baseline) return;
  for (const screen of geometry) {
    expect.soft(screen.overflow, 'Exceso horizontal en ' + screen.width).toEqual([]);
    expect.soft(screen.rows.map(row => row.quantity)).toEqual([1, 1, 1, 1, 1]);
  }
  expect(geometry[0].scroll.every(region => region.top === 0)).toBe(true);
  for (const i of [0, 1, 3]) {
    const screen = geometry[i];
    expect.soft(screen.lines, 'Líneas completas a ' + screen.width).toBe(5);
    expect.soft(screen.quantities, 'Cantidades a ' + screen.width).toBe(5);
    expect.soft(Math.min(...screen.rows.map(r => r.quantityWidth)), 'Ancho de cantidad a ' + screen.width).toBeGreaterThanOrEqual(44);
  }
});
