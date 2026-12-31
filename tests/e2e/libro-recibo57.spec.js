const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');
const { loadReceipt, newReceipt } = require('./local-receipt');

const action = (scope, name) => scope.getByRole('button', {name, exact:true});
const link = (scope, name) => scope.getByRole('link', {name, exact:true});
const receiptPath = sale => 'sales/' + sale.id + '/receipt';

// La prueba solo usa el servidor local de ensayo. Las llamadas fiscales se limitan a una
// venta sin RNC: la validación local de E31 debe impedir cualquier firma o transmisión.
test.beforeEach(async ({page,baseURL})=>{
  const {origin,hostname} = new URL(baseURL);
  expect(['localhost','127.0.0.1','[::1]']).toContain(hostname);
  await page.route('**/*', route => new URL(route.request().url()).origin===origin
    ? route.continue() : route.abort());
});

async function api(page,path,data,status=data?201:200) {
  const response=await page.request.fetch('/api/v1/'+path,{
    method:data?'POST':'GET', data, maxRedirects:0
  });
  expect(response.status(),path).toBe(status);
  return response.json();
}

async function setup(page,baseURL,units) {
  await page.setViewportSize({width:1366,height:900});
  await openLocalWorkspace(page,baseURL,'/app/sales');
  expect(new URL(page.url()).origin).toBe(new URL(baseURL).origin);
  const key=randomUUID().slice(0,8).toUpperCase();
  const locations=await api(page,'pos/registers?includeInactive=false');
  const main=locations.find(x=>x.code==='MAIN')??locations[0];
  const register=await api(page,'pos/registers',{code:'R7'+key,name:'Ensayo '+key,warehouseId:main.warehouseId});
  const registerCode=register.code;
  const customer=await api(page,'customers',{firstName:'Cliente de ensayo',lastName:key,
    email:'recibo-'+key.toLowerCase()+'@example.test',phone:'8095550131'});
  const item=await api(page,'products',{sku:'R57-'+key,name:'Lámpara de lectura '+key,category:'Pruebas',
    unitPrice:100,initialUnitCost:25,stockOnHand:units,taxRateOverride:0,initialWarehouseId:register.warehouseId});
  const stock=async()=> (await api(page,'products?search='+item.sku)).find(x=>x.id===item.id).stockOnHand;
  async function issue(quantity,initialReceipt) {
    const invoice={customerId:customer.id,registerCode,dueDate:'2099-12-31',lines:[{productId:item.id,quantity}]};
    const preview=await api(page,'sales/invoices/preview',invoice,200);
    expect(preview.total).toBe(quantity*100);
    return api(page,'sales/invoices/',{idempotencyKey:randomUUID(),invoice,
      expectedPricingVersion:preview.pricingVersion,initialReceipt},200);
  }
  return {key,item,registerCode,stock,issue};
}

async function layout(page,info,panel,stem) {
  await page.evaluate(()=>document.fonts.ready);
  for (const width of [320,390,768,1366]) {
    await page.setViewportSize({width,height:width<768?844:900});
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth),
      {message:stem+' · ancho de página '+width}).toBeLessThanOrEqual(1);
    await expect.poll(()=>panel.evaluate(el=>el.scrollWidth-el.clientWidth),
      {message:stem+' · ancho de devolución '+width}).toBeLessThanOrEqual(1);
    if (width===390 || width===1366) {
      await panel.screenshot({path:info.outputPath(stem+'-'+width+'.png'),animations:'disabled'});
    }
  }
}

test('Ventas · recorrer 26 facturas sin duplicaciones y abrir el POS desde un filtro vacío',async ({page,baseURL})=>{
  test.setTimeout(180000);
  const {registerCode,stock,issue}=await setup(page,baseURL,30);
  const sales=[];
  for(let i=0;i<26;i++) sales.push(await issue(1));
  const history=page.getByRole('region',{name:'Historial de ventas'});
  const pager=history.getByRole('navigation',{name:'Paginación de ventas'});
  const next=action(pager,'Siguiente');
  const prev=action(pager,'Anterior');
  const search=history.locator('#sales-search');
  const status=history.getByLabel('Filtrar por estado');
  const numbers=history.locator('tbody tr td.sale-reference a');
  const searchValue='V-'+registerCode+'-';
  await search.fill(searchValue);
  await expect(pager).toContainText('Mostrando 1–25 de 26 · página 1 de 2');
  await expect(numbers).toHaveCount(25);
  await expect(prev).toBeDisabled();
  const first=await numbers.allInnerTexts();
  await page.setViewportSize({width:390,height:844});
  await next.click();
  await expect(pager).toContainText('Mostrando 26–26 de 26 · página 2 de 2');
  await expect(next).toBeDisabled();
  await expect(numbers).toHaveCount(1);
  const last=(await numbers.innerText()).trim();
  expect([...first.map(s=>s.trim()),last].sort()).toEqual(sales.map(s=>s.number).sort());
  await prev.click();
  await expect(pager).toContainText('Mostrando 1–25 de 26 · página 1 de 2');
  await expect(numbers).toHaveCount(25);
  expect(await numbers.allInnerTexts()).toEqual(first);
  await expect(search).toHaveValue(searchValue);
  await status.selectOption('Voided');
  await expect(history).toContainText('No hay ventas para estos filtros');
  await expect(numbers).toHaveCount(0);
  expect(await stock()).toBe(4);
  await link(history,'Abrir punto de venta').click();
  await expect(page).toHaveURL('/app/pos');
  await expect(page.getByRole('heading',{name:'Punto de venta',exact:true})).toBeVisible({timeout:60000});
  expect(await stock()).toBe(4);
});

test('Recibo · E31 rechaza el cliente sin RNC antes de emitir un documento fiscal',async ({page,baseURL})=>{
  test.setTimeout(80000);
  const sale=await newReceipt(page,baseURL,1);
  const noDocument=async()=>{
    const result=await page.request.get('/api/v1/sales/'+sale.id+'/electronic-fiscal',{maxRedirects:0});
    expect(result.status()).toBe(404);
  };
  await loadReceipt(page,sale);
  const before=await api(page,receiptPath(sale));
  await noDocument();
  const section=page.locator('section').filter({has:page.getByRole('heading',{name:'Comprobante e-CF',exact:true})}).last();
  await section.getByLabel('Tipo de comprobante').selectOption('31');
  await expect(section).toContainText('E31 necesita un cliente con RNC');
  await action(section,'Preparar y firmar e-CF').click();
  await expect(section.getByRole('alert')).toContainText('La factura E31 requiere un cliente con RNC');
  await expect(action(section,'Enviar e-CF a DGII')).toHaveCount(0);
  await noDocument();
  expect(await api(page,receiptPath(sale))).toEqual(before);
});

test('Recibo · cambio de precio, devolución mixta y reembolso en la caja de origen',async ({page,baseURL},info)=>{
  test.setTimeout(150000);
  const {item,registerCode,stock,issue}=await setup(page,baseURL,10);
  const method=(await api(page,'pos/client/payment-options')).find(x=>x.code==='cash');
  expect(method).toBeTruthy();
  const session=await api(page,'cash/sessions',{registerCode,openingFloat:0},200);
  const cash=()=>api(page,'cash/session?registerCode='+registerCode);
  const sale=await issue(2,{idempotencyKey:randomUUID(),amount:125,paymentMethodId:method.id,registerCode});
  const read=()=>api(page,receiptPath(sale));
  const original=await read();
  expect(original).toMatchObject({total:200,balanceDue:75,registerCode,returns:[]});
  expect(await stock()).toBe(8);
  expect(await cash()).toMatchObject({id:session.id,registerCode,expectedCash:125,cashOut:0});
  await loadReceipt(page,sale);
  const panel=page.locator('#sale-returns');
  await expect(panel).toContainText('Caja de la devolución · '+registerCode);
  const qty=panel.getByLabel('Cantidad a devolver de '+item.name);
  const damaged=panel.getByLabel('Dañado sin reingreso de '+item.name);
  const submit=action(panel,'Registrar devolución');
  const refund=panel.getByLabel('Medio de reembolso (solo si el valor ya fue pagado)');
  await expect(submit).toBeDisabled();
  await qty.fill('3');
  await expect(panel.getByRole('alert')).toContainText('Comprueba la cantidad disponible');
  await expect(submit).toBeDisabled();
  await qty.fill('1');
  await damaged.check();
  await qty.fill('0');
  await expect(damaged).toHaveCount(0);
  await qty.fill('1');
  await expect(damaged).not.toBeChecked();
  await damaged.check();
  await panel.locator('summary').filter({hasText:'Comparar con otro artículo'}).click();
  const replacement=panel.getByLabel('Total del reemplazo con impuestos');
  const preview=panel.locator('#exchange-preview');
  for(const [value,effect] of [['100','Mismo precio'],['80','20.00 más económico'],['130.50','30.50 más caro']]){
    await replacement.fill(value);
    await expect(preview).toContainText(effect);
  }
  await expect(panel).toContainText(/Crédito estimado.*100[.,]00/);
  await layout(page,info,panel,'cambio');
  expect(await read()).toEqual(original);
  expect(await stock()).toBe(8);
  // La comparación no crea una nueva venta. El servicio valida el medio de reembolso.
  await submit.click();
  await expect(panel.getByRole('alert')).toContainText('Selecciona el medio de pago para devolver el importe pagado');
  await expect(qty).toHaveValue('1');
  await expect(damaged).toBeChecked();
  expect(await read()).toEqual(original);
  expect(await cash()).toMatchObject({id:session.id,expectedCash:125,cashOut:0});
  await refund.selectOption(method.id);
  await submit.click();
  const notes=panel.getByRole('group',{name:/^Nota de crédito NC-/});
  await expect(notes).toHaveCount(1);
  await expect(panel.getByRole('alert')).toHaveCount(0);
  await expect(qty).toHaveValue('0');
  await expect(refund).toHaveValue('');
  await expect(damaged).toHaveCount(0);
  await expect(preview).toHaveCount(0);
  const after=await read();
  expect(after.balanceDue).toBe(0);
  expect(after.returns).toHaveLength(1);
  const first=after.returns[0];
  expect(first.number).toMatch(new RegExp('^NC-'+registerCode+'-'));
  expect(first).toMatchObject({receivableCredit:75,refundAmount:25,total:100,
    lines:[{saleLineId:original.lines[0].saleLineId,quantity:1,isDamaged:true}]});
  const summary=number=>panel.getByRole('group',{name:'Nota de crédito '+number,exact:true});
  await expect(summary(first.number)).toContainText('Dañado · sin reingreso');
  await expect(summary(first.number).locator('dt')).toHaveText(['Aplicado a la deuda','Reembolsado','Total de la nota']);
  await expect(summary(first.number).locator('dd')).toHaveText([/75[.,]00/,/25[.,]00/,/100[.,]00/]);
  expect(await stock()).toBe(8);
  const partial=await cash();
  expect(partial).toMatchObject({id:session.id,registerCode,expectedCash:100,cashOut:25});
  expect(partial.movements.filter(x=>x.description==='Reembolso · '+first.number)).toHaveLength(1);
  await layout(page,info,panel,'reembolso');
  await qty.fill('1');
  await expect(damaged).not.toBeChecked();
  await refund.selectOption(method.id);
  await submit.click();
  await expect(notes).toHaveCount(2);
  await expect(qty).toBeDisabled();
  await expect(submit).toBeDisabled();
  const final=await read();
  expect(final.returns).toHaveLength(2);
  const second=final.returns.find(r=>r.id!==first.id);
  expect(second.number).toMatch(new RegExp('^NC-'+registerCode+'-'));
  expect(second.number).not.toBe(first.number);
  expect(second).toMatchObject({receivableCredit:0,refundAmount:100,total:100,
    lines:[{saleLineId:original.lines[0].saleLineId,quantity:1,isDamaged:false}]});
  await expect(summary(second.number)).toContainText('Vendible · reintegrado');
  await expect(summary(second.number).locator('dt')).toHaveText(['Reembolsado','Total de la nota']);
  expect(await stock()).toBe(9);
  const settled=await cash();
  expect(settled).toMatchObject({id:session.id,registerCode,expectedCash:0,cashOut:125});
  expect(settled.movements.filter(m=>m.description==='Reembolso · '+second.number)).toHaveLength(1);
  const closed=await api(page,'cash/sessions/'+session.id+'/close',{countedCash:0},200);
  expect(closed).toMatchObject({id:session.id,difference:0,expectedCash:0});
  await link(page,'Historial de ventas').click();
  await expect(page).toHaveURL('/app/sales');
  const ledger=page.getByRole('region',{name:'Historial de ventas'});
  const search=ledger.locator('#sales-search');
  await search.fill('sin-resultados-'+registerCode);
  await expect(ledger).toContainText('No hay ventas para estos filtros');
  await search.fill(first.number);
  const row=ledger.locator('tbody tr').filter({hasText:sale.number});
  await expect(row).toContainText('Con devolución');
  await expect(row).toContainText('Caja '+registerCode);
  await link(row,'Ver recibo').click();
  await expect(page).toHaveURL('/app/receipts/'+sale.id);
  await expect(notes).toHaveCount(2);
  await expect(qty).toBeDisabled();
  expect(await stock()).toBe(9);
});
