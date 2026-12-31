const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
test.describe.configure({ timeout: 135_000 });
const key = () => randomUUID().slice(0, 8).toUpperCase();
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const region = (page, name) => page.getByRole('region', { name, exact: true });
const open = (page, path) => Promise.all([waitForInteractiveRender(page), page.goto(path)]);
const kardex = '/app/inventory/kardex';

test.beforeEach(async ({ page, baseURL }) => {
  const target = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(target.hostname);
  await page.context().route(/^https?:/, route => new URL(route.request().url()).origin === target.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, kardex);
});

async function post(page, path, data, status = 201) {
  const response = await page.request.post('/api/v1/' + path, { data, maxRedirects: 0 });
  expect(response.status()).toBe(status);
  return response.json();
}
const warehouse = (page, code) => post(page, 'inventory/warehouses', { code, name: 'Depósito ' + code });
const product = (page, id, sku) => post(page, 'products', {
  sku, name: 'Repuesto ' + sku, category: 'Ensayo', unitPrice: 48, initialUnitCost: 10,
  initialWarehouseId: id, stockOnHand: 3, taxRateOverride: 0,
});

async function fits(page, area) {
  for (const width of [320, 390, 768, 1366]) {
    await page.setViewportSize({ width, height: 844 });
    await expect.poll(() => area.evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(1);
  }
}

async function exportPage(page, index, refs, sku, location, from, to) {
  const link = page.getByRole('link', { name: 'Exportar página ' + index + ' de 2', exact: true });
  const url = new URL(await link.getAttribute('href'), page.url());
  expect(url.origin).toBe(new URL(page.url()).origin);
  expect(url.pathname).toBe('/api/v1/inventory/kardex/export.csv');
  expect(Object.fromEntries(url.searchParams)).toMatchObject({ page: String(index), from, to, warehouseId: location.id });
  const [download] = await Promise.all([page.waitForEvent('download'), link.click()]);
  expect(download.suggestedFilename()).toMatch(new RegExp('-pagina-' + index + '[.]csv$'));
  const chunks = [];
  for await (const chunk of await download.createReadStream()) chunks.push(chunk);
  const csv = Buffer.concat(chunks).toString('utf8').replaceAll('"', '');
  expect(csv).toContain(sku);
  expect(csv).toContain(location.name);
  expect(csv).toContain('Saldo al corte,3');
  expect(csv).toContain('Movimientos con evidencia,0,Total,51');
  const lines = csv.split(/\r?\n/).filter(line => /^\d{4}-\d\d-\d\d /.test(line));
  expect(lines.map(line => line.split(',')[2])).toEqual(refs);
  if (index === 2) expect(lines[0]).toContain(',TransferIn,' + refs[0] + ',1,0,3,,,,Sin evidencia,');
}

test('Kardex cambia de página sin aplicar el borrador y concilia dos descargas con sus movimientos', async ({ page }) => {
  const seed = key();
  const origin = await warehouse(page, 'KA' + seed);
  const target = await warehouse(page, 'KB' + seed);
  const item = await product(page, origin.id, 'K-' + seed);
  // Apertura de tres unidades más 25 viajes de ida y vuelta entre almacenes propios.
  const references = ['Existencias iniciales del producto'];
  for (let i = 1; i <= 50; i++) {
    const outward = i % 2 === 1;
    const reference = 'QA-' + seed + '-' + i;
    const move = await post(page, 'inventory/transfers', {
      productId: item.id, sourceWarehouseId: outward ? origin.id : target.id,
      destinationWarehouseId: outward ? target.id : origin.id, quantity: 1,
      idempotencyKey: randomUUID(), reference,
    }, 200);
    expect(move.sourceBalance).toBe(outward ? 2 : 0);
    expect(move.destinationBalance).toBe(outward ? 1 : 3);
    references.push(reference);
  }
  await open(page, kardex + '?sku=' + item.sku + '&warehouse=' + origin.id);
  const filters = region(page, 'Filtros del Kardex');
  const from = filters.getByLabel('Desde');
  const to = filters.getByLabel('Hasta');
  await expect(filters.getByLabel('Producto')).toHaveValue(item.id);
  const date = await to.inputValue();
  const start = new Date(Date.parse(date) - 86400000).toISOString().slice(0, 10);
  await from.fill(start);
  await from.blur();
  await button(filters, 'Consultar').click();
  const pager = page.getByRole('navigation', { name: 'Páginas del Kardex' });
  const table = region(page, 'Movimientos del Kardex');
  const rows = table.locator('tbody tr');
  const shown = () => rows.locator('td:nth-child(3)').allTextContents();
  // MySQL may store multiple postings in the same second. Reference text does not encode time.
  // Check every persisted balance and its matching direction, every ID across both pages
  // and the exact page order twice instead of pretending to know an unrecorded tie order.
  const checkRows = async (balance) => {
    const lines=await rows.evaluateAll(rr=>rr.map(tr=>[...tr.querySelectorAll('td')].map(td=>td.textContent.trim())));
    for (const cells of lines) {
      const sequence=references.indexOf(cells[2]);
      expect(sequence).toBeGreaterThanOrEqual(0);
      const move=sequence===0 ? 3 : sequence%2===1 ? -1 : 1;
      expect(cells[move>0 ? 3 : 4]).toBe(String(Math.abs(move)));
      expect(cells[move>0 ? 4 : 3]).toBe('—');
      balance+=move;
      expect(cells[5]).toBe(String(balance));
      expect(balance).toBe(sequence%2===0 ? 3 : 2);
    }
    return balance;
  };
  await expect(pager).toContainText('Página 1 de 2');
  await expect(button(pager, 'Anterior')).toBeDisabled();
  await expect(rows).toHaveCount(50);
  const first=await shown();
  expect(first[0]).toBe(references[0]);
  const carry=await checkRows(0);
  expect(carry).toBe(2);
  await expect(region(page, 'Resumen del Kardex')).toContainText('51 movimientos');
  await fits(page, table);
  for (const width of [1366,390]) {
    await page.setViewportSize({width,height:width===390 ? 844 : 900});
    await page.evaluate(async () => {await document.fonts.ready;scrollTo(0,0);});
    if (width===390) {
      await button(filters, 'Consultar').click();
      const result = page.locator('[data-result-heading]');
      await expect(result).toBeFocused();
      await expect(result).toBeInViewport();
      await expect(rows.first()).toBeInViewport();
    }
    const measure=await rows.evaluateAll(list=>{
      const bounds=list.map(row=>row.getBoundingClientRect());
      return {first:Math.round(bounds[0].top),complete:bounds.filter(r=>r.top>=0 && r.bottom<=innerHeight).length,
        total:innerHeight,overflow:document.documentElement.scrollWidth-innerWidth};
    });
    const visual=await filters.evaluate(node=>{
      const heights=[...node.querySelectorAll('select,.search-control,input[type=date],button.button')].map(c=>c.getBoundingClientRect().height);
      const lightness=color=>{
        const c=document.createElement('canvas').getContext('2d');
        c.fillStyle=color;
        c.fillRect(0,0,1,1);
        const [r,g,b]=[...c.getImageData(0,0,1,1).data].slice(0,3).map(x=>x/255)
          .map(x=>x<=.04045?x/12.92:((x+.055)/1.055)**2.4);
        return .2126*r+.7152*g+.0722*b;
      };
      const panel=document.querySelector('.kardex-balance > section');
      const bg=lightness(getComputedStyle(panel).backgroundColor);
      const labels=[...panel.querySelectorAll('dt,dd,small,h3')];
      const contrast=Math.min(...labels.map(label=>(lightness(getComputedStyle(label).color)+.05)/(bg+.05)));
      return {heights,contrast};
    });
    console.log('Kardex '+width,JSON.stringify({...measure,...visual}));
    await page.screenshot({path:test.info().outputPath('kardex-'+width+'.png'),animations:'disabled'});
    expect(visual.heights).toHaveLength(6);
    expect(Math.max(...visual.heights)-Math.min(...visual.heights)).toBeLessThanOrEqual(1);
    expect(visual.contrast).toBeGreaterThanOrEqual(4.5);
    expect(measure.overflow).toBeLessThanOrEqual(1);
    if(width===1366) expect(measure.complete).toBeGreaterThanOrEqual(3);
    if(width===390) {
      await page.getByRole('link',{name:'Filtros',exact:true}).click();
      await expect(filters).toBeInViewport();
      await expect(from).toHaveValue(start);
    }
  }
  await exportPage(page, 1, first, item.sku, origin, start, date);
  await page.setViewportSize({ width: 390, height: 844 });
  await from.fill('2001-01-01');
  await from.blur();
  await expect(page.getByText(/Filtros sin aplicar/)).toBeVisible();
  await button(pager, 'Siguiente').click();
  await expect(pager).toContainText('Página 2 de 2');
  await expect(page.getByRole('heading', { name: 'Detalle · Página 2 de 2' })).toBeFocused();
  await expect(button(pager, 'Siguiente')).toBeDisabled();
  await expect(rows).toHaveCount(1);
  const last=await shown();
  expect([...first,...last].sort()).toEqual([...references].sort());
  expect(await checkRows(carry)).toBe(3);
  await expect(rows.locator('td').nth(5)).toHaveText('3');
  await expect(from).toHaveValue('2001-01-01');
  await exportPage(page, 2, last, item.sku, origin, start, date);
  await button(pager, 'Anterior').click();
  await expect(pager).toContainText('Página 1 de 2');
  await expect.poll(shown).toEqual(first);
  await button(page, 'Restaurar fechas').click();
  await expect(from).toHaveValue(start);
  await expect(page.getByText(/Filtros sin aplicar/)).toHaveCount(0);
});

async function selectProduct(page, location, item) {
  await open(page, '/app/purchase-requests');
  await page.getByLabel('Almacén destino').selectOption(location.id);
  const panel = region(page, 'Sugerencias por existencias bajas');
  await panel.getByText('Configurar mínimo por producto', { exact: true }).click();
  await panel.locator('#minimum-product').fill(item.sku);
  await expect(panel.getByText(/^1 productos? · página 1 de 1$/)).toBeVisible();
  const selector = panel.getByLabel('Producto para reposición');
  await expect(selector.locator('option[value="' + item.id + '"]')).toHaveCount(1);
  await selector.selectOption(item.id);
  const editor = region(page, 'Mínimo del producto en este almacén');
  await expect(editor.getByLabel('Mínimo en unidad base')).toBeVisible();
  return editor;
}

test('Reposición protege un cambio concurrente y recupera el mínimo general para el mismo almacén', async ({ page }) => {
  const mark = key();
  const location = await warehouse(page, 'RP' + mark);
  const item = await product(page, location.id, 'M-' + mark);
  const main = await selectProduct(page, location, item);
  const input = main.getByLabel('Mínimo en unidad base');
  await expect(input).toHaveValue('');
  await expect(button(main, 'Usar general')).toBeDisabled();
  await fits(page, main);
  const other = await page.context().newPage();
  try {
    const stale = await selectProduct(other, location, item);
    const second = stale.getByLabel('Mínimo en unidad base');
    await expect(second).toHaveValue('');
    await input.fill('12.34567');
    await button(main, 'Guardar mínimo').click();
    await expect(main.getByRole('alert')).toContainText('hasta cuatro decimales');
    await input.fill('12.375');
    await button(main, 'Guardar mínimo').click();
    await expect(main).toContainText('Mínimo guardado.');
    await expect(input).toHaveValue('12.375');
    await second.fill('16');
    await button(stale, 'Guardar mínimo').click();
    await expect(stale.getByRole('alert')).toContainText('El mínimo cambió');
    await expect(second).toHaveValue('16');
    await button(stale, 'Actualizar mínimo').click();
    await expect(second).toHaveValue('12.375');
    await expect(stale.getByRole('alert')).toHaveCount(0);
    for (const width of [1366,390]) {
      await other.setViewportSize({width,height:844});
      await stale.screenshot({path:test.info().outputPath('reposicion-'+width+'.png'),animations:'disabled'});
    }
    await button(stale, 'Recuperar borrador · 16 ud.').click();
    await expect(second).toHaveValue('16');
    await input.fill('0');
    await button(main, 'Guardar mínimo').click();
    await expect(main).toContainText('Sugerencia desactivada');
    await button(main, 'Usar general').click();
    await expect(main).toContainText('Mínimo general restablecido.');
    await expect(input).toHaveValue('');
    const restored = await selectProduct(page, location, item);
    await expect(restored).toContainText('Mínimo general');
    await expect(restored).toContainText('5 ud.');
    await expect(button(restored, 'Usar general')).toBeDisabled();
    await expect(restored.getByLabel('Mínimo en unidad base')).toHaveValue('');
  } finally { await other.close(); }
});
