const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

// Solo con la semilla desechable de Playwright. Marcar enviada cambia el estado local.
async function setup(page, baseURL) {
  await openLocalWorkspace(page, baseURL, '/app/sales/quotes');
  const local = new URL(baseURL);
  expect(new URL(page.url()).origin).toBe(local.origin);
  const request = async (path, data) => {
    const response = await page.request.fetch('/api/v1/' + path, {
      method:data ? 'POST' : 'GET', data, maxRedirects:0
    });
    expect(response.status(),path).toBe(data ? 201 : 200);
    return response.json();
  };
  const key = 'CQ53-' + randomUUID().slice(0,8).toUpperCase();
  const registers = await request('pos/registers?includeInactive=false');
  const register = registers.find(r => r.code === 'MAIN') ?? registers[0];
  expect(register?.warehouseId).toBeTruthy();
  const customer = await request('customers', {
    firstName:'Cliente ' + key, lastName:'Ensayo', email:key.toLowerCase() + '@example.test', phone:'8095550142'
  });
  const product = await request('products', {
    sku:key, name:'Artículo ' + key, category:'Ensayo', unitPrice:100,
    stockOnHand:10, taxRateOverride:0.18, initialUnitCost:30, initialWarehouseId:register.warehouseId
  });
  const form = page.locator('form').filter({has:page.locator('#quote-product-search')});
  const rows = page.getByRole('region',{name:'Cotizaciones por cliente y folio'}).locator('tbody tr');
  const row = quote => rows.filter({has:page.locator('a[href="/app/sales/quotes/' + quote.id + '/print"]')});
  const read = quote => request('sales/quotes/' + quote.id);
  const catalog = async () => (await request('sales/quotes/catalog?search=' + key + '&pageSize=100')).items;
  const stock = async () => (await request('products?search=' + key)).find(p => p.id === product.id).stockOnHand;
  return {request, key, register, customer, product, form, rows, row, read, catalog, stock};
}
const button = (where, name) => where.getByRole('button',{name,exact:true});
const status = async (row, expected) => expect(row.locator('.status-pill')).toHaveText(expected);

test('Cotizaciones · corrección de borrador y conversión a crédito con trazabilidad', async ({page, baseURL}, testInfo) => {
  test.setTimeout(120000);
  await page.setViewportSize({width:1366,height:900});
  const {request, key, register, customer, product, form, row, read, catalog, stock} = await setup(page,baseURL);
  const notes = form.getByLabel('Notas para el cliente');
  const price = form.getByLabel('Precio cotizado');
  const amount = form.getByLabel('Cantidad');
  const lines = form.getByRole('list',{name:'Artículos de la cotización'});
  const add = button(form,'Agregar línea');
  const save = button(form,'Guardar borrador');
  const selectProduct = async () => {
    await form.locator('select').nth(1).selectOption(product.id);
    await expect(add).toBeEnabled();
    await expect(price).toHaveValue(/^100([.,]0+)?$/);
  };
  await test.step('A0670 A0671 · Validar precio, quitar y volver a agregar', async () => {
    await expect(save).toBeDisabled();
    await page.locator('#quote-customer-search').fill(customer.email);
    await form.locator('select').first().selectOption(customer.id);
    await notes.fill('Oferta de ensayo ' + key);
    await page.locator('#quote-product-search').fill(key);
    await selectProduct();
    await price.fill('101');
    await add.click();
    await expect(form.getByRole('alert')).toContainText('Revisa el producto');
    await expect(lines).toHaveCount(0);
    await price.fill('100');
    await add.click();
    await expect(lines.getByRole('listitem')).toHaveCount(1);
    await expect(lines).toContainText(product.sku);
    await button(lines,'Quitar ' + product.name).click();
    await expect(lines).toHaveCount(0);
    await expect(save).toBeDisabled();
    await selectProduct();
    await add.click();
    await expect(lines).toContainText('118.00');
    await expect(save).toBeEnabled();
  });
  await save.click();
  await expect(page.getByRole('status').filter({hasText:/Borrador .* guardado/})).toBeVisible();
  const drafts = await catalog();
  expect(drafts).toHaveLength(1);
  const original = drafts[0];
  expect(original).toMatchObject({customerId:customer.id,subtotal:100,taxAmount:18,total:118});
  const target = row(original);
  await page.locator('#quote-search').fill(key);
  await expect(page.getByRole('navigation',{name:'Paginación de cotizaciones'})).toContainText('Mostrando 1 de 1');
  await status(target,'Borrador');
  for (const width of [1366,390,320,768,1440]) {
    await page.setViewportSize({width,height:900});
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    await expect.poll(()=>target.evaluate(el=>{const wrapper=el.closest('[role="region"]');return wrapper.scrollWidth-wrapper.clientWidth;})).toBe(0);
  }
  await page.setViewportSize({width:1366,height:900});
  await test.step('A0677 A0673 · Descartar la edición sin cancelar la oferta', async () => {
    await button(target,'Editar').click();
    await expect(notes).toHaveValue(original.notes);
    await expect(lines).toContainText(product.name);
    await notes.fill('Texto descartado');
    await button(form,'Cancelar').click();
    await expect(notes).toHaveValue('');
    await expect(lines).toHaveCount(0);
    await expect(save).toBeDisabled();
    expect(await read(original)).toEqual(original);
  });
  await test.step('A0672 · Corregir unidades y precio en el mismo folio', async () => {
    await button(target,'Editar').click();
    await expect(notes).toHaveValue(original.notes);
    await button(lines,'Quitar ' + product.name).click();
    await selectProduct();
    await amount.fill('2');
    await price.fill('90');
    await add.click();
    await expect(lines).toContainText('212.40');
    await notes.fill('Dos unidades ' + key);
    await button(form,'Actualizar borrador').click();
    const result = page.getByRole('status').filter({hasText:/Borrador .* guardado/}).or(form.getByRole('alert'));
    await expect(result).toBeVisible();
    const corrected = await read(original);
    expect({notice:await result.textContent(),savedTotal:corrected.total}).toMatchObject({savedTotal:212.4});
    await expect(target.locator('td').nth(3)).toContainText('212.40');
    expect(corrected).toMatchObject({number:original.number, total:212.4, subtotal:180, taxAmount:32.4,
      notes:'Dos unidades ' + key, lines:[{productId:product.id, quantity:2, unitPrice:90}]});
    expect(corrected.revision).toBeGreaterThan(original.revision);
    const stale = await page.request.put('/api/v1/sales/quotes/'+original.id,{data:{
      customerId:customer.id,validUntil:original.validUntil,expectedRevision:original.revision,
      notes:'Edición obsoleta',lines:[{productId:product.id,quantity:1,unitPrice:100}]
    }});
    expect(stale.status()).toBe(409);
    expect(await read(original)).toEqual(corrected);
    expect(await catalog()).toHaveLength(1);
    expect(await stock()).toBe(10);
  });
  await test.step('A0676 · Verificar la oferta imprimible sin imprimir ni compartir', async () => {
    const popup = page.waitForEvent('popup');
    await target.getByRole('link',{name:'Ver / imprimir'}).click();
    const print = await popup;
    await expect(print).toHaveURL('/app/sales/quotes/' + original.id + '/print');
    const paper = print.locator('article.quote-printable');
    await expect(paper).toContainText(product.name);
    await expect(paper).toContainText('212.40');
    await expect(paper).toContainText('Dos unidades ' + key);
    await print.close();
  });
  await button(target,'Marcar enviada').click();
  await status(target,'Enviada');
  await expect(button(target,'Editar')).toHaveCount(0);
  await button(target,'Aceptar').click();
  await status(target,'Aceptada');
  await expect(button(target,'Rechazar')).toHaveCount(0);
  const accepted = await read(original);
  expect(accepted.convertedSaleId ?? null).toBeNull();
  const show = button(target,'Convertir a venta');
  const dialog = page.getByRole('dialog',{name:'Convertir ' + original.number});
  const terminal = dialog.getByLabel('Terminal');
  const due = dialog.getByLabel('Vencimiento del crédito');
  const submit = dialog.getByRole('button',{name:/Crear venta .*212\.40/});
  await test.step('A0682 A0686 A0687 A0688 · Salidas sin escritura y protección del fondo',async () => {
    await show.click();
    await expect(dialog).toContainText('venta a crédito');
    await terminal.selectOption('');
    await expect(submit).toBeDisabled();
    await due.fill('2099-12-15');
    await page.mouse.click(3,3);
    await expect(dialog).toBeVisible();
    await expect(due).toHaveValue('2099-12-15');
    await expect(terminal).toHaveValue('');
    await button(dialog,'Cerrar').click();
    await expect(dialog).toHaveCount(0);
    expect(await read(original)).toEqual(accepted);
    await show.click();
    await button(dialog,'Volver').click();
    await expect(dialog).toHaveCount(0);
    expect(await read(original)).toEqual(accepted);
    expect(await stock()).toBe(10);
  });
  await show.click();
  await terminal.selectOption(register.code);
  const dueDate = await due.inputValue();
  await expect(submit).toBeEnabled();
  await page.screenshot({path:testInfo.outputPath('cotizacion-1366.png'),animations:'disabled'});
  await submit.click();
  await expect(dialog).toHaveCount(0);
  await status(target,'Convertida');
  await expect(show).toHaveCount(0);
  const converted = await read(original);
  expect(converted.convertedSaleId).toBeTruthy();
  const receipt = await request('sales/' + converted.convertedSaleId + '/receipt');
  expect(receipt).toMatchObject({customerName:original.customerName, registerCode:register.code,
    total:212.4, balanceDue:212.4, dueDate, lines:[{sku:key, quantity:2, unitPrice:90}]});
  expect([3,'Credit','credit']).toContain(receipt.paymentMethod);
  expect(await stock()).toBe(8);
  await target.getByRole('link',{name:'Abrir venta'}).click();
  await expect(page).toHaveURL('/app/receipts/' + converted.convertedSaleId);
  await expect(page.locator('article.receipt-paper')).toContainText(receipt.number);
});

test('Cotizaciones · paginación y selección con rechazo y cancelación independientes', async ({page,baseURL}) => {
  test.setTimeout(130000);
  await page.setViewportSize({width:1366,height:900});
  const {request,key,customer,product,form,rows,row,read,catalog,stock} = await setup(page,baseURL);
  const validUntil = await form.getByLabel('Válida hasta').inputValue();
  // La página real tiene 25 filas. La serie es única y no depende de cotizaciones anteriores.
  for (let i=1;i<=26;i++) {
    await request('sales/quotes/', {customerId:customer.id,validUntil,notes:key + ' muestra ' + i,
      lines:[{productId:product.id,quantity:1,unitPrice:100}]});
  }
  const list = await catalog();
  expect(list).toHaveLength(26);
  const [first,second] = list;
  const last = list[25];
  const pager = page.getByRole('navigation',{name:'Paginación de cotizaciones'});
  await page.locator('#quote-search').fill(key);
  await expect(pager).toContainText('Mostrando 25 de 26 · página 1 de 2');
  await expect(rows).toHaveCount(25);
  await expect(row(first)).toBeVisible();
  await expect(row(last)).toHaveCount(0);
  await button(pager,'Siguiente').click();
  await expect(pager).toContainText('Mostrando 1 de 26 · página 2 de 2');
  await expect(row(last)).toBeVisible();
  await expect(button(pager,'Siguiente')).toBeDisabled();
  await button(pager,'Anterior').click();
  await expect(pager).toContainText('Mostrando 25 de 26 · página 1 de 2');
  await expect(button(pager,'Anterior')).toBeDisabled();
  const select = async quote => {
    await row(quote).locator('td').first().getByRole('button').click();
    await expect(row(quote)).toHaveClass(/bg-brand-50\/60/);
  };
  await select(first);
  await select(second);
  await expect(row(first)).not.toHaveClass(/bg-brand-50\/60/);
  await button(row(first),'Marcar enviada').click();
  await status(row(first),'Enviada');
  await button(row(first),'Rechazar').click();
  await status(row(first),'Rechazada');
  await expect(button(row(first),'Aceptar')).toHaveCount(0);
  await expect(button(row(first),'Cancelar')).toHaveCount(0);
  await status(row(second),'Borrador');
  await button(row(second),'Cancelar').click();
  await status(row(second),'Cancelada');
  await expect(button(row(second),'Editar')).toHaveCount(0);
  await expect(button(row(second),'Marcar enviada')).toHaveCount(0);
  const rejected = await read(first);
  const cancelled = await read(second);
  expect([3,'Rejected','rejected']).toContain(rejected.status);
  expect([5,'Cancelled','cancelled']).toContain(cancelled.status);
  expect(rejected.convertedSaleId ?? null).toBeNull();
  expect(cancelled.convertedSaleId ?? null).toBeNull();
  expect(await stock()).toBe(10);
});

test('Cotizaciones · acceso al directorio, al historial y al punto de venta', async ({page,baseURL}) => {
  test.setTimeout(95000);
  const path = '/app/sales/quotes';
  await openLocalWorkspace(page, baseURL, path);
  await page.locator('section.panel').filter({has:page.locator('#quote-customer-search')})
    .getByRole('link',{name:'Clientes',exact:true}).click();
  await expect(page).toHaveURL('/app/customers');
  await expect(button(page,'Nuevo cliente')).toBeVisible();
  await page.goto(path);
  await page.locator('a.button[href="/app/sales"]').filter({hasText:'Historial de ventas'}).click();
  await expect(page).toHaveURL('/app/sales');
  await expect(page.locator('#sales-search')).toBeVisible();
  await page.goto(path);
  await page.locator('a.button[href="/app/pos"]').filter({hasText:'Abrir POS'}).click();
  await expect(page).toHaveURL('/app/pos');
  await expect(page.locator('#pos-modules-open')).toBeVisible({timeout:60000});
});
