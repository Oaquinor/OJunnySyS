const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

const invoicePath = '/app/sales/invoices/new';
const button = (scope, name) => scope.getByRole('button', {name, exact:true});
const link = (scope, name) => scope.getByRole('link', {name, exact:true});

// Entorno desechable local. Las cantidades y los documentos pertenecen a este ensayo.
async function seed(page, baseURL, path) {
  await page.setViewportSize({width:1366,height:900});
  await openLocalWorkspace(page, baseURL, path);
  expect(new URL(page.url()).origin).toBe(new URL(baseURL).origin);
  const request = async (url, data) => {
    const res = await page.request.fetch('/api/v1/' + url, {
      method:data ? 'POST' : 'GET', data, maxRedirects:0
    });
    expect(res.status(),url).toBe(data ? 201 : 200);
    return res.json();
  };
  const key = 'F57' + randomUUID().slice(0,7).toUpperCase();
  const customer = await request('customers', {
    firstName:'Cliente ' + key, lastName:'Ensayo', email:key.toLowerCase() + '@example.test', phone:'8095550194'
  });
  const registers = await request('pos/registers?includeInactive=false');
  const {warehouseId} = registers.find(x => x.code === 'MAIN') ?? registers[0];
  const product = await request('products', {
    sku:key, name:'Café de ensayo ' + key, category:'Pruebas', unitPrice:100, taxRateOverride:0.18,
    stockOnHand:10, initialUnitCost:25, initialWarehouseId:warehouseId
  });
  const stock = async () => (await request('products?search=' + key)).find(x => x.id === product.id).stockOnHand;
  return {request, key, customer, product, warehouseId, stock};
}

test('Factura · recuperación, borradores y corrección del cobro antes de emitir', async ({page,baseURL}, testInfo) => {
  test.setTimeout(220000);
  const {request,key,customer,product,warehouseId,stock} = await seed(page,baseURL,invoicePath);
  const register = await request('pos/registers',{code:key,name:'Mostrador ' + key,warehouseId});
  const options = await request('pos/client/payment-options');
  const transfer = options.find(x => x.code === 'transfer');
  const card = options.find(x => x.code === 'card');
  const dueDate = await page.getByLabel('Vencimiento',{exact:true}).inputValue();
  const drafts = page.getByRole('region',{name:'Borradores de facturación'});
  const pager = drafts.getByRole('navigation',{name:'Paginación de borradores'});
  const row = d => drafts.locator('div.rounded-xl').filter({has:page.getByText(d.title,{exact:true})});
  const review = page.getByRole('complementary',{name:'Resumen de facturación'});
  const detail = page.getByRole('region',{name:'Detalle revisado'});
  const issued = page.getByRole('region',{name:'Factura emitida'});
  const title = page.getByLabel('Nombre del borrador');
  const check = page.getByLabel('Registrar cobro inicial');
  const extra = page.getByLabel('Importe adicional',{exact:true});
  const amount = page.getByLabel('Importe del cobro');
  const customerSelect = page.getByRole('combobox',{name:'Cliente',exact:true});
  const next = button(pager,'Siguiente');
  const previous = button(pager,'Anterior');
  const invoice = {customerId:customer.id,registerCode:register.code,dueDate,
    lines:[{productId:product.id,quantity:2,discountPercent:0}]};
  const batch = [];
  for (let i=0;i<26;i++) {
    batch.push(await request('sales/invoices/drafts',{title:key + ' · Lote ' + i,invoice}));
  }
  let first, last, draft;

  await test.step('A0641 · Fallo de lectura local una sola vez y recuperación sin recargar', async () => {
    await page.addInitScript(() => {
      if (location.pathname !== '/app/sales/invoices/new') return;
      const get = Storage.prototype.getItem;
      Storage.prototype.getItem = function (key) {
        if (String(key).startsWith('ojunny:invoice-submission:v1:')) {
          Storage.prototype.getItem = get;
          throw new DOMException('Lectura de prueba bloqueada','SecurityError');
        }
        return get.call(this,key);
      };
    });
    await Promise.all([waitForInteractiveRender(page),page.reload()]);
    const alert = page.getByRole('alert').filter({hasText:'No se pudo leer la operación pendiente'});
    await expect(alert).toBeVisible();
    await expect(title).toBeDisabled();
    await button(page,'Reintentar recuperación').click();
    await expect(title).toBeEnabled();
    await expect(alert).toHaveCount(0);
  });
  await test.step('A0659 A0658 · Cruce del límite de 25 documentos', async () => {
    // Un mismo segundo puede contener varias altas. El repositorio desempata por Id.
    const visible = drafts.locator('strong').filter({hasText:key+' · Lote '});
    await expect(visible).toHaveCount(25);
    const titles = new Set(await visible.allTextContents());
    expect(titles.size).toBe(25);
    [first,draft] = batch.filter(x=>titles.has(x.title));
    const remaining = batch.filter(x=>!titles.has(x.title));
    expect(remaining).toHaveLength(1);
    last = remaining[0];
    await expect(row(first)).toBeVisible();
    await expect(row(last)).toHaveCount(0);
    await next.click();
    await expect(row(last)).toBeVisible();
    await expect(row(first)).toHaveCount(0);
    await expect(pager).toContainText('página 2');
    await previous.click();
    await expect(row(first)).toBeVisible();
    await expect(row(last)).toHaveCount(0);
    await expect(previous).toBeDisabled();
  });
  await test.step('A0655 · Cambiar de documento no arrastra cobros pendientes', async () => {
    await button(row(first),'Abrir borrador').click();
    await expect(title).toHaveValue(first.title);
    await button(page,'Revisar factura').click();
    await check.check();
    await button(review,'Agregar otro medio').click();
    await amount.fill('75');
    await extra.fill('20');
    await extra.blur();
    await expect(review).toContainText('Total del cobro: RD$95.00');
    await button(row(draft),'Abrir borrador').click();
    await expect(title).toHaveValue(draft.title);
    await button(page,'Revisar factura').click();
    await expect(check).not.toBeChecked();
    await check.check();
    await expect(extra).toHaveCount(0);
    await expect(review).toContainText('Total del cobro: RD$236.00');
    await check.uncheck();
  });
  await test.step('A0654 A0648 A0645 A0646 A0647 · Corregir la línea y recuperar el precio vigente', async () => {
    await button(review,'Modificar factura').click();
    await expect(detail).toHaveCount(0);
    await expect(customerSelect).toHaveValue(customer.id);
    const remove = button(page,'Quitar ' + product.name);
    await remove.click();
    await expect(remove).toHaveCount(0);
    await expect(button(page,'Revisar factura')).toBeDisabled();
    await page.locator('#invoice-product-search').fill(key);
    await expect(page.locator('#invoice-product-search').locator('..').locator('..').getByRole('status')).toContainText('1 productos');
    await page.getByRole('combobox',{name:'Artículo',exact:true}).selectOption(product.id);
    await page.getByLabel('Cantidad',{exact:true}).fill('2');
    await button(page,'Agregar artículo').click();
    await expect(remove).toBeVisible();
    await button(page,'Usar precio manual').click();
    const manual = page.getByLabel('Precio manual de ' + product.name,{exact:true});
    await manual.fill('90');
    await page.getByLabel('Motivo del precio').fill('Ensayo de precio temporal');
    await button(page,'Revisar factura').click();
    await expect(detail).toContainText('Ensayo de precio temporal');
    await expect(review).toContainText('RD$212.40');
    await button(review,'Modificar factura').click();
    await button(page,'Restaurar precio de catálogo').click();
    await expect(manual).toHaveCount(0);
    await expect(page.getByLabel('Motivo del precio')).toHaveCount(0);
    await button(page,'Revisar factura').click();
    await expect(review).toContainText('RD$236.00');
    await expect(detail).toContainText(product.name);
    await expect(detail).not.toContainText('Precio manual');
    expect(await stock()).toBe(10);
  });
  await test.step('A0652 A0651 · Quitar solo el segundo medio y recalcular el abono', async () => {
    await check.check();
    await amount.fill('80');
    await page.getByLabel('Medio del cobro').selectOption(transfer.id);
    await page.getByLabel('Referencia del cobro').fill('TR-' + key);
    await button(review,'Agregar otro medio').click();
    await extra.fill('20');
    await page.getByRole('combobox',{name:'Medio adicional',exact:true}).selectOption(card.id);
    await page.getByLabel('Referencia adicional',{exact:true}).fill('TC-' + key);
    await expect(review).toContainText('Total del cobro: RD$100.00');
    for (const width of [1366,390]) {
      await page.setViewportSize({width,height:width===390 ? 844 : 900});
      await amount.evaluate(el => el.scrollIntoView({block:'center',behavior:'instant'}));
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      await page.screenshot({path:testInfo.outputPath('factura-' + width + '.png'),animations:'disabled'});
    }
    await button(review,'Quitar medio').click();
    await expect(extra).toHaveCount(0);
    await expect(review).toContainText('Total del cobro: RD$80.00');
    await expect(page.getByLabel('Referencia del cobro')).toHaveValue('TR-' + key);
  });

  await button(review,'Emitir factura').click();
  await expect(issued).toContainText('Saldo RD$156.00',{timeout:30000});
  await expect(issued).toContainText('Abonos registrados: RD$80.00');
  const saved = await request('sales/invoices/drafts/' + draft.id);
  expect(saved.issuedSaleId).toBeTruthy();
  const sale = await request('sales/' + saved.issuedSaleId + '/receipt');
  expect(sale).toMatchObject({total:236,balanceDue:156,lines:[{sku:key,quantity:2,unitPrice:100}]});
  expect(await stock()).toBe(8);
  await test.step('A0643 · El comprobante conserva la venta del borrador', async () => {
    const [receipt] = await Promise.all([
      page.context().waitForEvent('page'),
      link(issued,'Comprobantes y devoluciones').click({modifiers:['ControlOrMeta']})
    ]);
    await expect(receipt).toHaveURL('/app/receipts/' + saved.issuedSaleId);
    await expect(receipt.locator('article.receipt-paper')).toContainText(sale.number);
    await receipt.close();
  });
  await test.step('A0644 A0657 · Iniciar otra factura y consultar la emitida', async () => {
    await button(issued,'Nueva factura').click();
    await expect(issued).toHaveCount(0);
    await expect(title).toHaveValue('Factura en preparación');
    await expect(customerSelect).toHaveValue('');
    await expect(page.locator('#invoice-product-search')).toHaveValue('');
    await expect(button(page,'Quitar ' + product.name)).toHaveCount(0);
    await expect(button(page,'Revisar factura')).toBeDisabled();
    await page.getByLabel('Estado del borrador').selectOption('Issued');
    await link(row(draft),'Ver factura').click();
    await expect(page).toHaveURL('/app/sales/invoices/' + saved.issuedSaleId + '/print');
    const paper = page.locator('#invoice-print-document');
    await expect(paper).toContainText(sale.number);
    await expect(paper).toContainText(product.name);
    await expect(paper).toContainText('RD$156.00');
    await expect(paper).not.toContainText('TC-' + key);
    expect(await stock()).toBe(8);
  });
});

test('Cotización · impresión A4 y regreso al mismo folio sin convertir', async ({page,baseURL},testInfo) => {
  test.setTimeout(90000);
  const {request,key,customer,product,stock} = await seed(page,baseURL,'/app/sales/quotes');
  const validUntil = await page.getByLabel('Válida hasta').inputValue();
  const quote = await request('sales/quotes/',{customerId:customer.id,validUntil,notes:'Ensayo ' + key,
    lines:[{productId:product.id,quantity:2,unitPrice:100}]});
  const read = () => request('sales/quotes/' + quote.id);
  const before = await read();
  const path = '/app/sales/quotes/' + quote.id + '/print';
  await Promise.all([waitForInteractiveRender(page),page.goto(path)]);
  const paper = page.locator('article.quote-printable');
  await expect(paper).toContainText(quote.number);
  await expect(paper).toContainText(product.name);
  await expect(paper).toContainText('236.00');
  await test.step('A0667 · Invocación de impresión y PDF de Chromium sin impresora física', async () => {
    await page.evaluate(() => {
      window.print = () => { window.printCalls = (window.printCalls || 0) + 1; };
    });
    const print = button(page,'Imprimir / guardar PDF');
    await print.click();
    await expect.poll(() => page.evaluate(() => window.printCalls)).toBe(1);
    await page.emulateMedia({media:'print'});
    await expect(print).toBeHidden();
    await expect(paper).toBeVisible();
    await expect(paper.locator('tbody tr')).toContainText(product.name);
    const pdf = await page.pdf({path:testInfo.outputPath('cotizacion-57.pdf'),preferCSSPageSize:true});
    const box = pdf.toString('latin1').match(/\/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]/);
    expect(box).toBeTruthy();
    expect(Number(box[1])).toBeCloseTo(595.28,0);
    expect(Number(box[2])).toBeCloseTo(841.89,0);
    await page.emulateMedia({media:'screen'});
  });
  await test.step('A0666 · Regreso al listado con la misma oferta y existencia', async () => {
    await link(page,'Volver a cotizaciones').click();
    await expect(page).toHaveURL('/app/sales/quotes');
    await page.locator('#quote-search').fill(key);
    const target = page.locator('tbody tr').filter({has:page.locator('a[href="' + path + '"]')});
    await expect(target.locator('.status-pill')).toHaveText('Borrador');
    await expect(target).toContainText('236.00');
    expect(await read()).toEqual(before);
    expect(await stock()).toBe(10);
  });
});
