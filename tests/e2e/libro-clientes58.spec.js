const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { readFile } = require('node:fs/promises');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

const button = (scope,name) => scope.getByRole('button',{name,exact:true});
const combo = (scope,name) => scope.getByRole('combobox',{name,exact:true});
const section = (page,name) => page.locator('section').filter({has:page.getByRole('heading',{name,exact:true})}).last();
const visit = async (page,path) => Promise.all([waitForInteractiveRender(page),page.goto(path)]);
const api = async (page,path,data,status=data ? 201 : 200) => {
  const response = await page.request.fetch('/api/v1/' + path,{method:data?'POST':'GET',data,maxRedirects:0});
  expect(response.status(),path).toBe(status);
  return response.json();
};

// Exclusivo de la empresa local desechable de Playwright. Cada documento tiene su propia serie.
async function setup(page,baseURL,path) {
  test.setTimeout(176000);
  const origin = new URL(baseURL).origin;
  await page.context().route('**/*',route => new URL(route.request().url()).origin === origin
    ? route.continue() : route.abort());
  await page.setViewportSize({width:1366,height:900});
  await openLocalWorkspace(page,baseURL,path);
  expect(new URL(page.url()).origin).toBe(origin);
  const key = 'QA58-' + randomUUID().slice(0,7).toUpperCase();
  const email = key.toLowerCase() + '@example.test';
  const registers = await api(page,'pos/registers?includeInactive=false');
  const {warehouseId} = registers.find(x => x.code === 'MAIN') ?? registers[0];
  const product = await api(page,'products',{sku:key,name:'Filtro de ensayo ' + key,category:'Pruebas',
    stockOnHand:2,unitPrice:100,taxRateOverride:0,initialUnitCost:25,initialWarehouseId:warehouseId});
  return {key,email,warehouseId,product};
}

async function prepareCustomer(page,baseURL) {
  const {key,email,product,warehouseId} = await setup(page,baseURL,'/app/customer-advances');
  const customer = await api(page,'customers',{firstName:'Ensayo ' + key,lastName:'Local',email,phone:'8095550141'});
  const register = await api(page,'pos/registers',{code:key,name:'Mostrador ' + key,warehouseId});
  const transfer = (await api(page,'pos/client/payment-options')).find(m => m.code === 'transfer');
  expect(transfer?.id).toBeTruthy();
  const sell = async () => {
    const invoice = {customerId:customer.id,registerCode:register.code,dueDate:'2099-12-31',
      lines:[{productId:product.id,quantity:1}]};
    const preview = await api(page,'sales/invoices/preview',invoice,200);
    const sale = await api(page,'sales/invoices/',{invoice,expectedPricingVersion:preview.pricingVersion,
      idempotencyKey:randomUUID()},200);
    expect(sale).toMatchObject({total:100,balanceDue:100});
    return sale;
  };
  return {key,customer,register,transfer,sell};
}

async function registerAdvance(page,party,method,key,supplier=false) {
  const search = page.locator(supplier ? '#advance-supplier-search' : '#customer-advance-customer');
  const form = page.locator('form').filter({has:search});
  await search.fill(party.email);
  await expect(search.locator('..').locator('..').getByRole('status')).toContainText(supplier?'1 proveedores':'1 clientes');
  await combo(form,supplier?'Proveedor':'Cliente').selectOption(party.id);
  await form.getByLabel('Monto',{exact:true}).fill('40');
  await combo(form,supplier?'Medio de pago':'Medio de cobro').selectOption(method);
  await form.getByPlaceholder(/^Transferencia,/).fill('TR-' + key);
  await button(form,supplier?'Registrar y contabilizar anticipo':'Registrar y contabilizar').click();
  const scope = supplier ? 'supplier' : 'customer';
  const available = () => api(page,scope + '-advances/?search=' + key);
  const row = section(page,'Anticipos pendientes').locator('tbody tr').filter({hasText:key});
  await expect(row).toHaveCount(1);
  await expect(row.locator('td').last()).toContainText(/40[.,]00/);
  const balances = await available();
  expect(balances).toHaveLength(1);
  const [advance] = balances;
  expect(advance).toMatchObject({[scope+'Id']:party.id,amount:40,remainingAmount:40,appliedAmount:0,reference:'TR-'+key});
  await expect(row).toContainText(advance.number);
  const hint = advance.number.slice(0,advance.number.indexOf('-')+9);
  await expect(page.getByRole('status').filter({hasText:hint})).toContainText('registrado por');
  await expect(row.locator('summary')).toContainText(hint);
  await row.locator('summary').click();
  await expect(row.locator('details strong')).toHaveText(advance.number);
  await expect(row.locator('details strong')).toBeVisible();
  return {advance,available,row};
}

async function apply(page,advance,documentId,amount,supplier=false) {
  const panel = section(page,supplier ? 'Aplicar a factura abierta' : 'Aplicar a una cuenta de crédito');
  const select = combo(panel,'Anticipo');
  const directory=section(page,'Anticipos pendientes');
  const filter=directory.getByRole('searchbox',{name:'Buscar anticipos'});
  await filter.fill('faltante-' + advance.id);
  await filter.press('Enter');
  await expect(directory.getByRole('status')).toContainText('No hay anticipos que coincidan');
  await filter.fill(advance.number.slice(0,advance.number.indexOf('-')+9));
  await button(directory,'Filtrar').click();
  await expect(directory.locator('tbody tr')).toHaveCount(1);
  const pick=directory.getByRole('button',{name:'Elegir anticipo ' + advance.number,exact:false});
  await expect(pick).toBeVisible();
  await pick.click();
  await expect(select).toHaveValue(advance.id);
  const document = combo(panel,supplier ? 'Factura abierta' : 'Cuenta abierta');
  await expect(document).toBeEnabled();
  await expect(document).toBeFocused();
  await select.selectOption('00000000-0000-0000-0000-000000000000');
  await expect(document).toBeDisabled();
  await select.selectOption(advance.id);
  await document.selectOption(documentId);
  await expect(document.locator('option')).toHaveCount(2);
  const input = panel.getByLabel('Monto',{exact:true});
  await expect(input).toHaveAttribute('max',/^40([.,]0+)?$/);
  const confirm = button(panel,'Aplicar anticipo');
  await input.fill('41');
  await expect(confirm).toBeDisabled();
  await expect(panel.getByRole('alert')).toContainText('supera el máximo');
  await input.fill('0.001');
  await expect(confirm).toBeDisabled();
  await button(panel,'Usar máximo').click();
  await expect(input).toHaveValue('40.00');
  await expect(confirm).toBeEnabled();
  await input.fill(String(amount));
  await input.blur();
  const preview=panel.locator('.advance-result [role=status]');
  await expect(preview).toContainText('Anticipo restante');
  await expect(preview).toContainText('Por pagar');
  await expect(preview.locator('strong')).toHaveText(['RD$'+(40-amount)+'.00','RD$'+(100-amount)+'.00']);
  await expect(select.locator('option:checked')).not.toContainText(advance.number);
  const reference = panel.locator('.advance-reference');
  await reference.locator('summary').press('Enter');
  await expect(reference.locator('strong')).toBeVisible();
  await expect(reference.locator('strong')).toHaveText(advance.number);
  await reference.locator('summary').press('Enter');
  await filter.fill('fuera-'+advance.id);
  await filter.press('Enter');
  await expect(panel).toContainText('Se conserva tu selección.');
  await expect(input).toHaveValue(String(amount));
  await button(directory,'Limpiar').click();
  await expect(filter).toHaveValue('');
  await expect(select).toHaveValue(advance.id);
  await expect(document).toHaveValue(documentId);
  await expect(input).toHaveValue(String(amount));
  for(const width of [320,390,768,1366]){
    await page.setViewportSize({width,height:width===1366 ? 888 : 844});
    await expect.poll(()=>page.evaluate(()=>window.document.documentElement.scrollWidth-innerWidth)).toBe(0);
    await expect.poll(()=>panel.evaluate(el=>el.scrollWidth-el.clientWidth)).toBeLessThanOrEqual(1);
    if (width===390 || width===1366) {
      const name=(supplier?'proveedor':'cliente')+'-anticipo-'+width+'.png';
      await panel.screenshot({path:test.info().outputPath(name),animations:'disabled'});
    }
  }
  await expect(confirm).toBeEnabled();
  await confirm.click();
  await expect(page.getByRole('status').filter({hasText:/Se aplicaron/})).toContainText(new RegExp(amount + '[.,]00'));
  const history = section(page,'Aplicaciones recientes').locator('tbody tr').filter({hasText:advance.number});
  await expect(history).toHaveCount(1);
  await expect(history.locator('td').last()).toContainText(new RegExp(amount + '[.,]00'));
  return history;
}

test('Anticipos de clientes · registro y aplicación única sobre venta nueva', async ({page,baseURL}) => {
  const {key,customer,transfer,sell} = await prepareCustomer(page,baseURL);
  const {advance,available,row} = await test.step('A0190 · Saldo disponible del cliente',
    () => registerAdvance(page,customer,transfer.id,key));
  const sale = await sell();
  const open = () => api(page,'customer-advances/customers/' + customer.id + '/open-sales');
  expect(await open()).toMatchObject([{saleId:sale.id,balanceDue:100}]);
  const history = await test.step('A0191 · Agotar el anticipo y conciliar el saldo', async () => {
    const entry = await apply(page,advance,sale.id,40);
    await expect(row).toHaveCount(0);
    expect(await available()).toEqual([]);
    expect(await open()).toMatchObject([{saleId:sale.id,balanceDue:60}]);
    const matches = (await api(page,'customer-advances/applications')).filter(a => a.advanceNumber === advance.number);
    expect(matches).toMatchObject([{saleId:sale.id,saleNumber:sale.number,amount:40}]);
    const printable = await api(page,'sales/' + sale.id + '/receipt');
    await require('node:fs/promises').writeFile(test.info().outputPath('conciliacion-anticipo.json'),
      JSON.stringify({venta:sale.total,anticipo:advance.amount,creditoEsperado:60,creditoImpreso:printable.balanceDue}));
    expect(printable).toMatchObject({total:100,balanceDue:60});
    const print = await page.context().newPage();
    await visit(print,'/app/sales/invoices/'+sale.id+'/print');
    const paper=print.locator('#invoice-print-document');
    await expect(paper).toContainText(/Saldo pendiente:\s*(RD\$|DOP)\s*60[.,]00/);
    await expect(paper).toContainText(/Total:\s*(RD\$|DOP)\s*100[.,]00/);
    const snapshot = paper.locator('section').filter({hasText:'Saldo pendiente:'});
    await expect(snapshot).toHaveCount(1);
    await snapshot.screenshot({path:test.info().outputPath('anticipo-factura-total.png'),animations:'disabled'});
    await print.close();
    return entry;
  });
  await test.step('A0192 · Seguimiento desde la aplicación hasta el comprobante', async () => {
    await history.getByRole('link',{name:sale.number,exact:true}).click();
    await expect(page).toHaveURL('/app/receipts/' + sale.id);
    await expect(page.locator('article.receipt-paper')).toContainText(sale.number);
  });
});

test('Estado de cuenta · conciliar el abono y rastrear venta, asiento y ficha', async ({page,baseURL},testInfo) => {
  const {key,customer,register,transfer,sell} = await prepareCustomer(page,baseURL);
  const sale = await sell();
  await visit(page,'/app/reports/customer-statement?customerId=' + customer.id);
  const metric = label => page.getByText(label,{exact:true}).locator('..');
  const balance = metric('SALDO AL CORTE');
  const from = await page.getByLabel('Desde',{exact:true}).inputValue();
  const to = await page.getByLabel('Hasta / corte').inputValue();
  const report = await test.step('A0228 · Generar de nuevo después de un abono', async () => {
    await expect(balance).toContainText('RD$100.00');
    await api(page,'sales/' + sale.id + '/receipts',{idempotencyKey:randomUUID(),amount:25,
      paymentMethodId:transfer.id,registerCode:register.code,reference:key},200);
    await button(page,'Generar estado').click();
    await expect(balance).toContainText('RD$75.00');
    await expect(metric('COBROS DEL PERÍODO')).toContainText('RD$25.00');
    const result = await api(page,'customers/' + customer.id + '/statement?from=' + from + '&to=' + to);
    expect(result).toMatchObject({customerId:customer.id,openingBalance:0,invoiced:100,collected:25,closingBalance:75});
    expect(result.entries).toHaveLength(2);
    return result;
  });
  for (const width of [320,390,768,1366]) {
    await page.emulateMedia({reducedMotion:width===320?'reduce':'no-preference'});
    await page.setViewportSize({width,height:width===390 ? 844 : 900});
    await page.evaluate(()=>window.scrollTo(0,0));
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    if(width < 768) {
      await expect(balance).toBeInViewport();
      const toggle=button(page,'Cambiar cliente o período');
      await toggle.press('Enter');
      await expect(page.getByLabel('Desde',{exact:true})).toHaveValue(from);
      await button(page,'Ocultar filtros').click();
      await expect(page.getByLabel('Desde',{exact:true})).toBeHidden();
    }
    if(width===390 || width===1366) await page.screenshot({path:testInfo.outputPath('estado-'+width+'.png'),animations:'disabled',fullPage:true});
  }
  await test.step('A0226 · Descargar y conciliar el archivo CSV del período', async () => {
    const [file] = await Promise.all([page.waitForEvent('download'),
      page.getByRole('link',{name:'Descargar CSV',exact:true}).click()]);
    expect(file.suggestedFilename()).toBe('ojunny-estado-cuenta-' + to.replaceAll('-','') + '.csv');
    const csv = await readFile(await file.path(),'utf8');
    expect(csv).toContain(customer.name);
    expect(csv).toContain(from + ' a ' + to);
    expect(csv).toContain(sale.number);
    expect(csv).toContain('"Ventas","100.00","Cobros","25.00"');
    expect(csv).toContain('"Saldo al corte","75.00"');
  });
  await test.step('A0227 · Verificar la orden de impresión y la salida en modo impresión', async () => {
    await page.evaluate(() => {
      window.print = () => { window.printCalls = (window.printCalls || 0) + 1; };
    });
    await button(page,'Imprimir').click();
    await expect.poll(() => page.evaluate(() => window.printCalls)).toBe(1);
    await page.emulateMedia({media:'print'});
    await expect(balance).toBeVisible();
    await expect(balance).toContainText('RD$75.00');
    await expect(button(page,'Generar estado')).toBeHidden();
    const pdf = await page.pdf({path:testInfo.outputPath('estado58.pdf'),preferCSSPageSize:true});
    expect(pdf.subarray(0,5).toString()).toBe('%PDF-');
    expect((pdf.toString('latin1').match(/\/Type\s*\/Page\b/g) || []).length).toBe(1);
    await page.emulateMedia({media:'screen'});
  });
  await test.step('A0230 · Seguir la referencia de venta', async () => {
    const line = page.locator('tbody tr').filter({hasText:'Venta a crédito'});
    const [receipt] = await Promise.all([page.context().waitForEvent('page'),
      line.getByRole('link',{name:sale.number,exact:true}).click()]);
    await expect(receipt).toHaveURL('/app/receipts/' + sale.id);
    await expect(receipt.locator('article.receipt-paper')).toContainText(sale.number);
    await receipt.close();
  });
  const payment = report.entries.find(entry => entry.receipt);
  const receipt = payment.receipt;
  const detail = page.locator('details').filter({has:page.locator('summary').filter({hasText:receipt.number})}).last();
  await test.step('A0231 · Desplegar la descripción del abono', async () => {
    await expect(detail.locator('p').first()).toBeHidden();
    await detail.locator('summary').click();
    await expect(detail.locator('p').first()).toBeVisible();
    await expect(detail).toContainText(customer.name);
    await expect(detail).toContainText(receipt.method);
    await expect(detail).toContainText('Cobro RD$25.00 · Saldo RD$75.00');
  });
  await test.step('A0232 · Seguir el asiento de cobro y su venta de origen', async () => {
    expect(receipt.entryId).toBeTruthy();
    const [book] = await Promise.all([page.context().waitForEvent('page'),
      detail.getByRole('link',{name:'Ver asiento ' + receipt.number,exact:true}).click()]);
    const hash = '#journal-' + receipt.entryId;
    await expect(book).toHaveURL('/app/accounting?receiptDay=' + receipt.entryDate + '&entry=' + receipt.entryId + hash);
    const entry = book.locator(hash);
    await expect(entry.locator('summary')).toContainText('25.00');
    await expect(entry.locator('table')).toBeVisible();
    await expect(entry.locator('table')).toContainText(sale.number);
    await book.close();
  });
  await test.step('A0229 · Abrir el perfil del titular', async () => {
    const date = page.getByLabel('Desde',{exact:true});
    await date.fill(from.slice(0,8)+'02');
    await date.blur();
    await expect(page.getByText(/Cambió el período/)).toBeVisible();
    await expect(balance).toBeHidden();
    await expect(page.getByRole('link',{name:'Descargar CSV'})).toBeHidden();
    await date.fill(from);
    await date.blur();
    await expect(balance).toContainText('RD$75.00');
    await page.getByRole('link',{name:/^Ver ficha/}).click();
    await expect(page).toHaveURL('/app/customers/' + customer.id);
    await expect(page.getByRole('heading',{name:customer.name,level:2,exact:true})).toBeVisible();
  });
});

test('Anticipos a proveedores · actualizar otra vista y cruzar el saldo con la factura', async ({page,baseURL}) => {
  const path = '/app/supplier-advances';
  const {key,email,product,warehouseId} = await setup(page,baseURL,path);
  const supplier = await api(page,'suppliers',{name:'Proveedor ' + key,email,phone:'8095550158'});
  const observer = await page.context().newPage();
  await visit(observer,path);
  const {advance,available,row} = await test.step('A0712 · Contabilizar por transferencia',
    () => registerAdvance(page,supplier,'BankTransfer',key,true));
  await test.step('A0713 · Actualizar la pestaña abierta antes del alta', async () => {
    const panel = section(observer,'Anticipos pendientes');
    const item = panel.locator('tbody tr').filter({hasText:advance.number});
    await expect(item).toHaveCount(0);
    await button(panel,'Actualizar').click();
    await expect(item).toContainText(supplier.name);
    await expect(item.locator('td').last()).toContainText(/40[.,]00/);
    await observer.close();
  });
  const order = await api(page,'purchases',{supplierId:supplier.id,warehouseId,reference:key,
    lines:[{productId:product.id,quantity:4,unitCost:25,taxRate:0}]});
  const lineId = order.lines[0].id;
  await api(page,'purchases/' + order.id + '/receive',{idempotencyKey:randomUUID(),lines:[{lineId,quantity:4}]},200);
  const invoice = await api(page,'supplier-invoices/',{purchaseOrderId:order.id,invoiceNumber:'FP-' + key,
    issuedOn:advance.issuedOn,dueDate:advance.issuedOn,reference:key,lines:[{purchaseOrderLineId:lineId,quantity:4}]});
  const open = () => api(page,'supplier-advances/suppliers/' + supplier.id + '/open-invoices');
  await test.step('A0714 · Aplicar parcialmente y conciliar ambos saldos', async () => {
    expect(await open()).toMatchObject([{supplierInvoiceId:invoice.id,balanceDue:100}]);
    const history = await apply(page,advance,invoice.id,30,true);
    await expect(history).toContainText(invoice.invoiceNumber);
    await expect(row.locator('td').last()).toContainText(/10[.,]00/);
    expect(await available()).toMatchObject([{id:advance.id,appliedAmount:30,remainingAmount:10}]);
    expect(await open()).toMatchObject([{supplierInvoiceId:invoice.id,balanceDue:70}]);
    const matches = (await api(page,'supplier-advances/applications')).filter(a => a.advanceNumber === advance.number);
    expect(matches).toMatchObject([{invoiceNumber:invoice.invoiceNumber,amount:30}]);
  });
});
