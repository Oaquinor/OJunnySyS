const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');
const { newReceipt } = require('./local-receipt');

const reports = '/app/reports';
const designer = reports + '/designer';
const button = (root, name) => root.getByRole('button', { name, exact: true });
const field = (root, name) => root.getByLabel(name, { exact: true });
const csvLink = page => page.getByRole('link', { name: 'Descargar CSV', exact: true });
const day = (value, offset) => new Date(Date.parse(value + 'T00:00:00Z') + offset * 86400000).toISOString().slice(0, 10);
const local = iso => iso.split('-').reverse().join('/');
const compact = iso => iso.replaceAll('-', '');
const cents = n => Math.round(Number(n) * 100);
const money = text => (/[-−(]/.test(text) ? -1 : 1) * cents(text.replace(/[^\d.]/g, ''));

test.beforeEach(async ({ baseURL, context }) => {
  const base = new URL(baseURL);
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(base.hostname);
  await context.route(/^https?:/, r => new URL(r.request().url()).origin === base.origin ? r.continue() : r.abort());
});

async function visit(page, path) {
  const ready = page.waitForEvent('websocket', ws => ws.url().includes('/_blazor')).then(ws =>
    ws.waitForEvent('framereceived', f => String(f.payload).includes('JS.EndUpdateRootComponents')));
  await page.goto(path);
  await ready;
  await expect(page).toHaveURL(path);
}

// CSV con comillas duplicadas, comas y saltos dentro de campos. Conservar las celdas vacías.
function parse(text) {
  const rows = [];
  let row = [], value = '', quoted = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (c === '"') {
      if (quoted && text[i + 1] === '"') { value += '"'; i++; }
      else quoted = !quoted;
    } else if (!quoted && c === ',') {
      row.push(value);
      value = '';
    } else if (!quoted && c === '\n') {
      rows.push([...row, value]);
      row = []; value = '';
    } else if (c !== '\r') value += c;
  }
  expect(quoted).toBe(false);
  if (row.length || value.length) rows.push([...row, value]);
  return rows;
}

async function download(page, slug, start, end) {
  const ready = page.waitForEvent('download');
  await csvLink(page).click();
  const file = await ready;
  expect(file.suggestedFilename()).toBe('ojunny-' + slug + '-' + compact(start) + '-' + compact(end) + '.csv');
  const chunks = [];
  for await (const piece of await file.createReadStream()) chunks.push(piece);
  return parse(Buffer.concat(chunks).toString('utf8').replace(/^\uFEFF/, ''));
}

async function print(page, root, label = 'Imprimir') {
  await page.evaluate(() => {
    window.paper55 = null;
    addEventListener('beforeprint', () => {
      window.paper55 = document.getElementById('ojunnysy-receipt-page-size')?.textContent || 'native';
    }, { once: true });
  });
  await button(root, label).click();
  await expect.poll(() => page.evaluate(() => window.paper55)).toBeTruthy();
  return page.evaluate(() => window.paper55);
}

async function applyPeriod(page, route, start, end, action) {
  const csv = csvLink(page);
  await expect(csv).toBeVisible();
  const original = await csv.getAttribute('href');
  await field(page, 'Desde').fill(start);
  await field(page, 'Desde').blur();
  await expect(page.getByText(/Filtros sin aplicar/).first()).toBeVisible();
  await expect(csv).toHaveAttribute('href', original);
  await button(page, action).click();
  await expect(csv).toHaveAttribute('href', '/api/v1/reports/' + route + '.csv?from=' + start + '&to=' + end);
  await expect(page.getByText(/Filtros sin aplicar/)).toHaveCount(0);
}

test('diseñador ordena protege y revierte capas desde el lienzo y las propiedades', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, designer);
  const tools = page.locator('#designer-tools');
  const paper = page.locator('#designer-paper');
  const options = page.locator('#designer-options');
  const blocks = paper.locator('[data-designer-id]');
  const content = field(options, 'Contenido');
  const rulers = paper.locator('div[aria-hidden=true] > span');
  await expect(rulers).toHaveCount(11);
  await button(paper, 'Ocultar guías').click();
  await expect(rulers).toHaveCount(0);
  await button(paper, 'Mostrar guías').click();
  await expect(rulers).toHaveCount(11);
  await button(tools, 'Estilos').click();
  await button(tools, 'Azul corporativo').click();
  await expect(field(tools, 'Color principal')).toHaveValue('#224b80');
  await expect.poll(() => paper.locator('article').evaluate(el => el.style.getPropertyValue('--report-accent').trim())).toBe('#224b80');
  await button(options, 'Página').click();
  await button(options, 'Añadir encabezado').click();
  await expect(blocks).toHaveCount(2);
  await expect(blocks.nth(1)).toContainText('Encabezado del documento');
  await button(options, 'Añadir pie de página').click();
  await expect(blocks).toHaveCount(3);
  await expect(blocks.last()).toContainText('Pie de página');
  await button(options, 'Diseño').click();
  await expect(content).toHaveValue('Pie de página');
  const header = blocks.nth(1);
  await header.getByText('Encabezado del documento', { exact: true }).click();
  await expect(content).toHaveValue('Encabezado del documento');
  await expect(header).toHaveClass(/\bselected\b/);
  await expect(field(options, 'Fila')).toHaveValue('2');
  await button(options, 'Subir').click();
  await expect(header).toHaveCSS('grid-row-start', '1');
  await expect(blocks.first()).toHaveCSS('grid-row-start', '2');
  await button(options, 'Bajar').click();
  await expect(header).toHaveCSS('grid-row-start', '2');
  await expect(blocks.first()).toHaveCSS('grid-row-start', '1');

  await button(paper, 'Bloquear').click();
  await expect(header.locator('[data-designer-drag-handle]')).toHaveCount(0);
  await expect(button(options, 'Eliminar')).toBeDisabled();
  await expect(content).toBeDisabled();
  await expect(button(paper, 'Duplicar')).toBeDisabled();
  await expect(button(options, 'Duplicar')).toBeDisabled();
  await blocks.first().click();
  await expect(button(options, 'Bajar')).toBeDisabled();
  await header.getByText('Encabezado del documento', { exact: true }).click();
  await button(options, 'Desbloquear').click();
  await expect(header.locator('[data-designer-drag-handle]')).toBeVisible();
  await expect(button(options, 'Eliminar')).toBeEnabled();
  await button(paper, 'Duplicar').click();
  await expect(blocks).toHaveCount(4);
  await expect(content).toHaveValue('Encabezado del documento (copia)');
  await button(paper, 'Deshacer').click();
  await expect(blocks).toHaveCount(3);
  await expect(content).toHaveCount(0);
  await button(paper, 'Rehacer').click();
  await expect(blocks).toHaveCount(4);
  await expect(content).toHaveValue('Encabezado del documento (copia)');
  await button(options, 'Duplicar').click();
  await expect(blocks).toHaveCount(5);
  await expect(content).toHaveValue('Encabezado del documento (copia) (copia)');
  await button(options, 'Eliminar').click();
  await expect(blocks).toHaveCount(4);
  await expect(blocks.last()).toContainText('Encabezado del documento (copia)');
  await expect(blocks.last()).not.toContainText('(copia) (copia)');
  await button(tools, 'Nuevo diseño').click();
  await expect(blocks).toHaveCount(1);
  await expect(field(tools, 'Nombre del diseño')).toHaveValue('Nuevo diseño');
  await expect(button(paper, 'Deshacer')).toBeDisabled();
});

test('centro de reportes recupera su favorito e imprime el resumen con campos de ventas', async ({ page, baseURL }) => {
  test.setTimeout(90_000);
  await openLocalWorkspace(page, baseURL, designer);
  const title = 'Plantilla local ' + randomUUID().slice(0, 8);
  const paper = page.locator('#designer-paper');
  const tools = page.locator('#designer-tools');
  const options = page.locator('#designer-options');
  const center = button(page, 'Centro de reportes');
  await center.click();
  await button(page, 'Crear reporte').click();
  const name = field(tools, 'Nombre del diseño');
  await expect(name).toHaveValue('Nuevo diseño');
  await tools.getByLabel('Tipo de documento').selectOption('Reporte de ventas');
  await name.fill(title);
  await name.blur();
  await button(options, 'Datos').click();
  await expect(options.getByText('Fuentes disponibles')).toBeVisible();
  await expect(options).toContainText(/Ventas del \d{2}\/\d{2}\/\d{4} al /);
  await button(options, 'Explorar campos dinámicos').click();
  const fields = tools.locator('[data-report-field]');
  await expect(fields.filter({ hasText: '{{venta.cliente}}' })).toHaveCount(0);
  await fields.filter({ hasText: '{{ventas.cantidad}}' }).click();
  await expect(paper.locator('[data-designer-id]')).toHaveCount(2);
  await expect(paper.locator('[data-designer-id]').last().locator(':scope > span')).toHaveText(/^\d+$/);
  await button(page, 'Guardar diseño').click();
  await expect(page.getByText(/Diseño guardado para esta empresa/)).toBeVisible();
  await center.click();
  const card = page.locator('article').filter({ hasText: title });
  await field(page, 'Buscar plantillas').fill(title);
  await button(card, 'Favorito').click();
  await expect(button(card, 'Favorito')).toHaveAttribute('title', 'Quitar de favoritos');
  await visit(page, designer);
  await center.click();
  await field(page, 'Buscar plantillas').fill(title);
  await page.locator('select').filter({ hasText: 'Todos los reportes' }).selectOption({ label: 'Favoritos' });
  await expect(card).toHaveCount(1);
  await button(card, 'Editar diseño').click();
  await expect(name).toHaveValue(title);
  await expect(tools.getByLabel('Tipo de documento')).toHaveValue('Reporte de ventas');
  await expect(paper.locator('[data-designer-id]')).toHaveCount(2);
  const handles = paper.locator('[data-designer-drag-handle]');
  await expect(handles).toHaveCount(2);
  await button(paper, 'Vista previa').click();
  await expect(handles).toHaveCount(0);
  await expect(paper.locator('article')).toContainText('RESUMEN');
  await expect(paper.locator('article')).toContainText('TOTAL');
  expect(await print(page, paper)).toContain('size: 210mm 297mm');
  await button(paper, 'Volver al editor').click();
  await expect(handles).toHaveCount(2);
});

test('ventas aplica períodos rápidos y concilia una venta a crédito con el CSV y la bitácora', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(120_000);
  const sale = await newReceipt(page, baseURL);
  await visit(page, reports);
  const from = field(page, 'Desde');
  const to = field(page, 'Hasta');
  const today = await to.inputValue();
  const month = today.slice(0, 8) + '01';
  const previousEnd = day(month, -1);
  const start = day(today, -29);
  const overview = page.locator('#sales-overview');
  const csv = csvLink(page);
  const url = (a, b) => '/api/v1/reports/sales.csv?from=' + a + '&to=' + b;
  const period = async (label, a, b) => {
    await button(page, label).click();
    await expect(from).toHaveValue(a);
    await expect(to).toHaveValue(b);
    await expect(csv).toHaveAttribute('href', url(a, b));
    await expect(overview).toContainText(local(a) + ' — ' + local(b));
  };
  await period('Mes anterior', previousEnd.slice(0, 8) + '01', previousEnd);
  await period('Este mes', month, today);
  await period('Últimos 7 días', day(today, -6), today);
  await period('Últimos 30 días', start, today);
  const document = field(page, 'Número de venta o nota');
  await document.fill(sale.number);
  await button(page, 'Generar reporte').click();
  const applied = url(start, today) + '&documentNumber=' + encodeURIComponent(sale.number);
  await expect(csv).toHaveAttribute('href', applied);
  await expect(page.locator('#sales-documents')).toContainText('Coincide con el neto del período.');
  const section=page.getByRole('navigation',{name:'Contenido del reporte'});
  const here=page.url().split('#')[0];
  await section.getByRole('link',{name:'Indicadores',exact:true}).click();
  await expect(page).toHaveURL(here+'#sales-overview');
  await expect(document).toHaveValue(sale.number);
  await expect(csv).toHaveAttribute('href',applied);
  await overview.evaluate(el=>el.scrollIntoView({block:'start',behavior:'instant'}));
  await page.screenshot({path:testInfo.outputPath('ventas-1280.png'),animations:'disabled'});
  await document.fill('CAMBIO-SIN-APLICAR');
  await document.blur();
  await expect(page.getByText(/Filtros sin aplicar/)).toBeVisible();
  await expect(csv).toHaveAttribute('href', applied);
  const rows = await download(page, 'ventas', start, today);
  const totals = rows.find(r => r[0] === 'Resumen' && r[2] === 'Ventas');
  expect(totals.slice(1, 6)).toEqual([start + ' a ' + today, 'Ventas', '', '1', '30.00']);
  const matches = rows.filter(r => r[0] === sale.number);
  expect(matches).toHaveLength(1);
  expect(matches[0].slice(9, 12)).toEqual(['30.00', '0.00', '30.00']);
  expect(money(await overview.locator('strong').innerText())).toBe(3000);
  await visit(page, reports + '/history');
  const events = page.locator('tbody tr');
  await expect(events.first()).toContainText('Ventas generales');
  await expect(events.first()).toContainText(start + ' — ' + today);
  await expect(events.first()).toContainText('Documento: Filtrado');
  await expect(events.first()).not.toContainText(sale.number);
  const count = page.getByText(/^\d+ exportación\(es\) registradas en esta empresa/);
  const total = parseInt(await count.innerText(), 10);
  expect(total).toBeGreaterThan(0);
  // Solo en la empresa efímera. Generar únicamente las exportaciones necesarias para cruzar
  // la frontera de 50 eventos y al menos una nueva para comprobar el botón Actualizar.
  const needed = Math.max(1, 51 - total);
  for (let i = 0; i < needed; i++) {
    const date = day(today, -100 - i);
    const response = await page.request.get(url(date, date), { maxRedirects: 0 });
    expect(response.status()).toBe(200);
    expect(response.headers()['content-type']).toContain('text/csv');
    await response.dispose();
  }
  await button(page, 'Actualizar').click();
  await expect(count).toHaveText((total + needed) + ' exportación(es) registradas en esta empresa.');
  await expect(events).toHaveCount(50);
  const lastDay = day(today, -99 - needed);
  // MySQL conserva los eventos al segundo y la consulta desempata por Id.
  // Se comprueba la fecha más reciente y el orden de las 50 filas, incluso al volver.
  const history = await page.request.get('/api/v1/reports/exports?page=1&pageSize=50');
  expect(history.status()).toBe(200);
  const { items, totalCount } = await history.json();
  expect(totalCount).toBe(total + needed);
  expect(items).toHaveLength(50);
  const periodOf = item => ['Desde', 'Hasta'].map(key =>
    item.changedValues.find(change => change.field === key)?.after ?? '—').join(' — ');
  const lastRange = lastDay + ' — ' + lastDay;
  const newest = items.find(item => periodOf(item) === lastRange);
  expect(newest).toBeDefined();
  expect(newest.occurredAtUtc).toBe(items[0].occurredAtUtc);
  const ranges = items.map(periodOf);
  const timestamps = items.map(item => Date.parse(item.occurredAtUtc));
  expect(timestamps).toEqual([...timestamps].sort((a, b) => b - a));
  const visibleRanges = page.locator('tbody tr td:nth-child(4)');
  await expect(visibleRanges).toHaveText(ranges);
  await history.dispose();
  await button(page, 'Siguiente').click();
  await expect(page.getByText(/^Página 2 de /)).toBeVisible();
  await expect(events).toHaveCount(Math.min(50, total + needed - 50));
  await expect(button(page, 'Anterior')).toBeEnabled();
  await button(page, 'Anterior').click();
  await expect(page.getByText(/^Página 1 de /)).toBeVisible();
  await expect(visibleRanges).toHaveText(ranges);
  await expect(button(page, 'Anterior')).toBeDisabled();
});

test('biblioteca personal conserva el favorito y concilia resultados por producto y centro de costo', async ({ page, baseURL }) => {
  test.setTimeout(110_000);
  const sale = await newReceipt(page, baseURL, 2);
  const result = await page.request.get('/api/v1/sales/' + sale.id + '/receipt', { maxRedirects: 0 });
  expect(result.status()).toBe(200);
  const sku = (await result.json()).lines[0].sku;
  expect(sku).toMatch(/^IMP53-/);
  await visit(page, reports);
  const title = 'Rentabilidad por producto';
  const library = page.locator('summary').filter({ hasText: 'Biblioteca de informes y favoritos' });
  const saved = page.getByRole('region', { name: 'Mis informes favoritos' });
  const catalog = page.getByRole('region', { name: 'Informes disponibles' });
  const favorite = saved.getByRole('link').filter({ hasText: title });
  const star = catalog.getByRole('button', { name: new RegExp('favorito: ' + title) });
  await library.click();
  await expect(catalog).toBeVisible();
  await expect(saved).toBeVisible();
  const wasSaved = (await star.getAttribute('aria-pressed')) === 'true';
  const toggle = async active => {
    await star.click();
    await expect(star).toHaveAttribute('aria-pressed', String(active));
    await expect(favorite).toHaveCount(active ? 1 : 0);
  };
  if (wasSaved) await toggle(false);
  await toggle(true);
  await visit(page, reports);
  await library.click();
  await expect(star).toHaveAttribute('aria-pressed', 'true');
  await favorite.click();
  await expect(page).toHaveURL(reports + '/product-profitability');
  await expect(page.getByRole('heading', { name: title, exact: true })).toBeVisible();
  const end = await field(page, 'Hasta').inputValue();
  const start = day(end, -31);
  await applyPeriod(page, 'product-profitability', start, end, 'Generar reporte');
  const item = page.getByRole('row').filter({ hasText: sku });
  await expect(item).toHaveCount(1);
  const gross = (await item.locator('td').allInnerTexts()).slice(6, 9).map(money);
  expect(gross).toEqual([6000, 2000, 4000]);
  const products = await download(page, 'rentabilidad-productos', start, end);
  expect(products.find(r => r[0] === sku).slice(6, 9).map(cents)).toEqual(gross);
  await visit(page, reports);
  await library.click();
  if (!wasSaved) await toggle(false);
  const centers = 'Ventas por centro de costo';
  await catalog.getByRole('link').filter({ hasText: centers }).click();
  await expect(page).toHaveURL(reports + '/cost-centers');
  await expect(page.getByRole('heading', { name: centers, exact: true })).toBeVisible();
  await applyPeriod(page, 'cost-centers', start, end, 'Generar reporte');
  await expect(page.getByRole('heading', { name: local(start) + ' — ' + local(end) })).toBeVisible();
  const rows = await download(page, 'ventas-centros-costo', start, end);
  expect(rows[0].slice(3)).toEqual(['Ingresos netos', 'Costo de ventas', 'Utilidad bruta']);
  expect(rows.at(-1)[0]).toBe('TOTALES');
  expect(rows.length).toBeGreaterThan(2);
  const [revenue, cost, profit] = rows.at(-1).slice(3).map(cents);
  expect(revenue - cost).toBe(profit);
  expect(rows.slice(1, -1).reduce((sum, row) => sum + cents(row[5]), 0)).toBe(profit);
  const summary = page.locator('dl[aria-label="Ingresos netos menos costo de ventas"] dd');
  expect((await summary.allInnerTexts()).map(money)).toEqual([profit, revenue, cost]);
  await print(page, page.locator('.report-heading'));
});

test('estados financieros valida las diez columnas y reconcilia el cierre del flujo de efectivo', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(95_000);
  // El endpoint protegido tampoco debe entregar el archivo a un visitante anónimo.
  const guest = await page.request.get('/api/v1/reports/financial-statements.csv?from=2026-01-01&to=2026-01-02', { maxRedirects: 0 });
  expect([302, 401, 403]).toContain(guest.status());
  expect(guest.headers()['content-type'] || '').not.toContain('text/csv');
  await newReceipt(page, baseURL);
  await visit(page, reports + '/financial-statements');
  const end = await field(page, 'Hasta / corte').inputValue();
  const start = day(end, -31);
  await applyPeriod(page, 'financial-statements', start, end, 'Actualizar estados');
  const rows = await download(page, 'estados-financieros', start, end);
  expect(rows[0]).toEqual(['Informe', 'Período', 'Sección', 'Código', 'Cuenta', 'Tipo', 'Importe', '% base', 'Importe comparativo', 'Variación']);
  for (const [i, row] of rows.entries()) expect(row, 'Fila financiera ' + (i + 1)).toHaveLength(10);
  const totals = rows.filter(r => r[5] === 'Total');
  expect(totals).toHaveLength(8);
  for (const row of totals) {
    expect(row.slice(3, 5)).toEqual(['', '']);
    expect(row[6]).toMatch(/^-?\d+\.\d{2}$/);
    expect(row[7]).toBe('');
    expect(row[8]).toMatch(/^-?\d+\.\d{2}$/);
  }
  const total = section => {
    const matches = rows.filter(row => row[2] === section);
    expect(matches, section).toHaveLength(1);
    const row = matches[0];
    expect(row[5]).toBe('Total');
    expect(row[1]).toBe(row[0] === 'Estado de resultados' ? start + ' a ' + end : 'Al ' + end);
    return cents(row[6]);
  };
  const income = total('Total ingresos');
  const expenses = total('Total gastos');
  const net = total('Utilidad / pérdida neta');
  expect(income - expenses).toBe(net);
  expect((await page.locator('#resultados dl dd').allInnerTexts()).map(money)).toEqual([net, income, expenses]);
  const assets = total('Total activos');
  const liabilities = total('Total pasivos');
  const equity = total('Patrimonio más resultado acumulado');
  expect(assets).toBe(liabilities + equity);
  expect(total('Pasivos más patrimonio')).toBe(assets);
  for(const [width,height] of [[1366,900],[768,1024],[320,740],[390,844]]) {
    await page.setViewportSize({width,height});
    await page.locator('#resultados').evaluate(el=>el.scrollIntoView({block:'start',behavior:'instant'}));
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    const details = page.locator('.statement-ledger');
    expect(await details.count()).toBeGreaterThan(0);
    await expect.poll(()=>details.evaluateAll(nodes=>nodes.filter(n=>n.scrollWidth>n.clientWidth+1 ||
      [...n.querySelectorAll('td,th[scope=row]')].some(cell=>cell.scrollWidth>cell.clientWidth+1 ||
        cell.getBoundingClientRect().right>n.getBoundingClientRect().right+1)
    ).length)).toBe(0);
    if(width===390 || width===1366)
      await page.screenshot({path:testInfo.outputPath('estados-'+width+'.png'),animations:'disabled'});
  }
  await page.setViewportSize({width:1280,height:720});
  const reconciliation = rows.find(row => row[2] === 'Cuadre');
  expect(reconciliation.slice(3, 10)).toEqual(['', '', 'Estado de cuadre', '0.00', '', '0.00', 'Cuadrado']);
  await expect(page.getByText('Estado cuadrado', { exact: true })).toBeVisible();
  const detail = rows.slice(1).filter(r => r[3] !== '');
  expect(detail.length).toBeGreaterThan(0);
  for (const row of detail) {
    expect(row[5]).toMatch(/^(Ingreso|Gasto|Activo|Pasivo|Patrimonio)$/);
    expect(row[6]).toMatch(/^-?\d+\.\d{2}$/);
  }
  const controls = page.locator('section[aria-label="Período del informe"]');
  await expect(controls).toBeVisible();
  await page.emulateMedia({ media: 'print' });
  await expect(controls).toBeHidden();
  await expect(page.locator('#resultados')).toBeVisible();
  await expect(page.locator('#situacion')).toBeVisible();
  if (page.context().browser()?.browserType().name()==='chromium') {
    // Mantener la paginación nativa del ERP. Solo rotular el archivo de ensayo.
    const label = await page.addStyleTag({ content:
      '@page ledger { @bottom-left { content: "OJunnySyS   /   Datos sintéticos de ensayo"; } }' });
    const pdf = await page.pdf({path:testInfo.outputPath('estados-ensayo.pdf'), format:'A4',
      printBackground:true, preferCSSPageSize:true, displayHeaderFooter:false});
    await label.evaluate(element => element.remove());
    expect(pdf.subarray(0,5).toString()).toBe('%PDF-');
  }
  await page.emulateMedia({ media: 'screen' });
  await print(page, page.locator('.report-heading'));
  const printedStatementsAt = Date.now();
  await page.getByRole('navigation', { name: 'Reportes relacionados' }).getByRole('link', { name: 'Flujo de efectivo' }).click();
  await expect(page).toHaveURL(reports + '/cash-flow');
  await applyPeriod(page, 'cash-flow', start, end, 'Actualizar flujo');
  const cash = await download(page, 'flujo-efectivo', start, end);
  expect(cash[0]).toEqual(['Resumen', 'Desde', 'Hasta', 'Saldo inicial', 'Entradas', 'Salidas', 'Saldo final']);
  expect(cash[1].slice(0, 3)).toEqual(['Flujo de efectivo', start, end]);
  const [opening, inflow, outflow, closing] = cash[1].slice(3).map(cents);
  expect(opening + inflow - outflow).toBe(closing);
  const balances = page.locator('dl[aria-label="Saldos y movimientos de caja y bancos"] dd');
  expect((await balances.allInnerTexts()).map(money)).toEqual([closing, opening, inflow, outflow]);
  // Chromium no abre dos diálogos nativos consecutivos en una sola ráfaga.
  // El ensayo sin interfaz no dedica tiempo al primer diálogo. Mantener un único clic por informe.
  if (page.context().browser()?.browserType().name() === 'chromium')
    await expect.poll(() => Date.now() - printedStatementsAt).toBeGreaterThanOrEqual(2200);
  await print(page, page.locator('.report-heading'));
});

test('diseñador mantiene separados los historiales al abrir una plantilla de la empresa', async ({page,baseURL})=>{
  test.setTimeout(90000);
  await openLocalWorkspace(page,baseURL,designer);
  const tools=page.locator('#designer-tools'), paper=page.locator('#designer-paper');
  const options=page.locator('#designer-options');
  const title='Ficha '+randomUUID().slice(0,8);
  const name=field(tools,'Nombre del diseño');
  await name.fill(title);
  await name.press('Tab');
  await button(page,'Guardar diseño').click();
  await expect(page.getByText('Diseño guardado para esta empresa.',{exact:false})).toBeVisible();
  const picker=tools.getByRole('combobox',{name:/Plantilla guardada/});
  const saved=await picker.inputValue();
  expect(saved).not.toBe('');
  await button(tools,'Nuevo diseño').click();
  await button(options,'Página').click();
  await button(options,'Añadir encabezado').click();
  await button(options,'Añadir pie de página').click();
  await button(paper,'Deshacer').click();
  await expect(button(paper,'Deshacer')).toBeEnabled();
  await expect(button(paper,'Rehacer')).toBeEnabled();
  await picker.selectOption(saved);
  await expect(name).toHaveValue(title);
  await expect(paper.locator('[data-designer-id]')).toHaveCount(1);
  await expect(button(paper,'Deshacer')).toBeDisabled();
  await expect(button(paper,'Rehacer')).toBeDisabled();
});
