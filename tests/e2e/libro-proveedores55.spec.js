const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

// Solo en la empresa desechable de Playwright. Cada caso filtra por su propia serie de ensayo.
const button = (scope,name) => scope.getByRole('button',{name,exact:true});
const number = i => String(i).padStart(2,'0');
const series = () => 'QA55-' + randomUUID().slice(0,8).toUpperCase();
const api = async (page,path,data,status=data?201:200) => {
  const result = await page.request.fetch('/api/v1/' + path, {method:data?'POST':'GET',data,maxRedirects:0});
  expect(result.status(),path).toBe(status);
  return result.json();
};
const supplierData = (key,i) => ({name:key + ' Empresa ' + number(i),
  email:key.toLowerCase() + '-' + number(i) + '@example.test',phone:'8095550144'});
async function size(page,width) {
  await page.setViewportSize({width,height:width===390?844:900});
  await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBeLessThanOrEqual(1);
}
async function open(page,baseURL,path) {
  await page.setViewportSize({width:1366,height:900});
  const origin = new URL(baseURL).origin;
  await page.route('**/*', route=>new URL(route.request().url()).origin===origin ? route.continue() : route.abort());
  await openLocalWorkspace(page,baseURL,path);
  expect(new URL(page.url()).origin).toBe(new URL(baseURL).origin);
}
async function visit(page,path) {
  const ready = page.waitForEvent('websocket',s=>s.url().includes('/_blazor')).then(s=>
    s.waitForEvent('framereceived',f=>String(f.payload).includes('JS.EndUpdateRootComponents')));
  await page.goto(path);
  await ready;
}
async function setup(page) {
  const key = series();
  const supplier = await api(page,'suppliers',supplierData(key,1));
  const registers = await api(page,'pos/registers?includeInactive=false');
  const register = registers.find(item=>item.code==='MAIN') ?? registers[0];
  const warehouseId = register.warehouseId;
  const product = await api(page,'products',{name:'Pieza ' + key,sku:key,category:'Ensayo',
    unitPrice:50,initialUnitCost:20,stockOnHand:1,taxRateOverride:0,initialWarehouseId:warehouseId});
  const stock = async () => (await api(page,'products?search=' + key)).find(x=>x.id===product.id).stockOnHand;
  const order = (i,quantity=1) => api(page,'purchases',{supplierId:supplier.id,warehouseId,
    reference:key+' orden '+number(i),lines:[{productId:product.id,quantity,unitCost:20,taxRate:0}]});
  const receive = purchase => api(page,'purchases/'+purchase.id+'/receive',{idempotencyKey:randomUUID(),
    lines:[{lineId:purchase.lines[0].id,quantity:purchase.lines[0].quantity}]},200);
  return {key,supplier,product,register,warehouseId,stock,order,receive};
}
async function turnPages(page,section,first,last,directory=false) {
  const pager = page.getByRole('navigation',{name:'Paginación de ' + section,exact:true});
  const next = button(pager,'Siguiente');
  const previous = button(pager,'Anterior');
  const initial = directory ? /1–25 de 26/ : /Mostrando 25 de 26 · página 1 de 2/;
  await expect(pager).toContainText(initial);
  await expect(first).toBeVisible();
  await expect(last).toHaveCount(0);
  await expect(previous).toBeDisabled();
  await next.click();
  await expect(pager).toContainText(directory ? /26–26 de 26/ : /Mostrando 1 de 26 · página 2 de 2/);
  await expect(last).toBeVisible();
  await expect(first).toHaveCount(0);
  await expect(next).toBeDisabled();
  await previous.click();
  await expect(pager).toContainText(initial);
  await expect(first).toBeVisible();
  await expect(last).toHaveCount(0);
}

test('Proveedores · alta móvil, edición protegida, páginas y reactivación',async ({page,baseURL},testInfo)=>{
  test.setTimeout(120000);
  await open(page,baseURL,'/app/suppliers');
  const key = series();
  const item = supplierData(key,1);
  await size(page,390);
  await button(page,'Nuevo proveedor').click();
  const add = page.getByRole('dialog',{name:'Nuevo proveedor'});
  await add.getByLabel('Nombre comercial').fill(item.name);
  await add.getByLabel('Correo electrónico').fill(item.email);
  await add.getByLabel('Teléfono').fill(item.phone);
  await button(add,'Guardar proveedor').click();
  await expect(page.getByText(/Proveedor creado y disponible/)).toBeVisible();
  const search = page.getByPlaceholder('Buscar por nombre, RNC, correo o teléfono…');
  await search.fill(item.email);
  const directory = page.getByRole('region',{name:'Directorio de proveedores'});
  const row = name => directory.getByRole('row').filter({hasText:name});
  const target = row(item.name);
  await expect(target).toContainText(item.email);
  const record = async () => (await api(page,'suppliers/catalog?includeInactive=true&search=' + encodeURIComponent(item.email))).items[0];
  const original = await record();
  await size(page,1366);
  await button(target,'Editar').click();
  const editor = page.getByRole('dialog',{name:'Editar proveedor'});
  await expect(editor.getByLabel('Nombre comercial')).toHaveValue(item.name);
  const note = 'Recepción por el acceso norte';
  await editor.getByLabel('Notas').fill(note);
  await page.mouse.click(2,2);
  await expect(editor.getByLabel('Notas')).toHaveValue(note);
  await button(editor,'Cerrar').click();
  await expect(editor.getByRole('alert')).toContainText('sin guardar');
  await button(editor,'Seguir editando').click();
  await expect(editor.getByLabel('Notas')).toHaveValue(note);
  await size(page,390);
  expect(await editor.evaluate(el=>el.scrollWidth <= el.clientWidth+1)).toBeTruthy();
  await editor.evaluate(el=>el.scrollTop=0);
  const cancel = await button(editor,'Cancelar').boundingBox();
  const save = await button(editor,'Guardar proveedor').boundingBox();
  expect(Math.abs(cancel.y-save.y)).toBeLessThan(2);
  expect(Math.min(cancel.height,save.height)).toBeGreaterThanOrEqual(44);
  const notes=await editor.getByLabel('Notas').boundingBox();
  expect(notes.y+notes.height).toBeLessThanOrEqual(save.y);
  expect(await editor.getByLabel('Correo electrónico').evaluate(el=>{
    const text=el.closest('label').querySelector('span');
    return text.getBoundingClientRect().height < 30;
  })).toBeTruthy();
  await page.screenshot({path:testInfo.outputPath('proveedor-390.png'),animations:'disabled'});
  await button(editor,'Guardar proveedor').click();
  await expect(target).toContainText(note);
  const edited = await record();
  expect(edited).toMatchObject({id:original.id,notes:note,isActive:true});
  expect(edited.revision).toBeGreaterThan(original.revision);
  await button(target,'Editar').click();
  await button(editor,'Cancelar').click();
  await expect(editor).toHaveCount(0);
  expect(await record()).toEqual(edited);
  await button(target,'Desactivar').click();
  const dialog = page.getByRole('dialog',{name:'Desactivar proveedor'});
  await expect(dialog).toContainText(item.name);
  await page.mouse.click(2,2);
  await expect(dialog).toBeVisible();
  await button(dialog,'Cancelar').click();
  await expect(dialog).toHaveCount(0);
  expect(await record()).toEqual(edited);
  await button(target,'Desactivar').click();
  await button(dialog,'Desactivar').click();
  await expect(target).toHaveCount(0);
  expect(await record()).toMatchObject({id:original.id,isActive:false,notes:note});
  await page.getByLabel('Incluir inactivos').check();
  await expect(target).toContainText('Inactivo');
  await button(target,'Reactivar').click();
  await button(page.getByRole('dialog',{name:'Reactivar proveedor'}),'Reactivar').click();
  await expect(button(target,'Desactivar')).toBeVisible();
  expect(await record()).toMatchObject({id:original.id,isActive:true,notes:note});
  for (let i=2;i<=26;i++) await api(page,'suppliers',supplierData(key,i));
  await search.fill(key);
  await turnPages(page,'proveedores',target,row(supplierData(key,26).name),true);
  await size(page,1366);
});

test('Solicitudes · filtrar, rechazar con motivo, cancelar y abrir la orden creada',async ({page,baseURL})=>{
  test.setTimeout(135000);
  await open(page,baseURL,'/app/purchase-requests');
  const {key,supplier,product,warehouseId,stock} = await setup(page);
  const neededBy = await page.getByLabel('Fecha requerida').inputValue();
  for(let i=1;i<=26;i++) await api(page,'purchase-requests/',{
    warehouseId,neededBy,justification:key + ' solicitud ' + number(i),
    lines:[{productId:product.id,quantity:3,estimatedUnitCost:20}]
  });
  const read = async () => (await api(page,'purchase-requests/?pageSize=100&search='+key)).items;
  const items = await read();
  expect(items).toHaveLength(26);
  const row = item => page.locator('table tbody tr').filter({hasText:item.number});
  const [a,b,c] = items;
  await page.locator('#purchase-request-search').fill(key);
  await turnPages(page,'solicitudes',row(a),row(items[25]));
  await size(page,390);
  await button(row(a),'Enviar').click();
  await expect(row(a)).toContainText('Pendiente');
  await button(row(a),'Rechazar').click();
  await expect(page.getByText('Escribe el motivo del rechazo en el campo de decisión.',{exact:true}).first()).toBeVisible();
  await expect(row(a)).toContainText('Pendiente');
  const reason = 'Existencia suficiente de ensayo';
  await row(a).getByPlaceholder('Obligatoria al rechazar').fill(reason);
  await button(row(a),'Rechazar').click();
  await expect(row(a)).toContainText('Rechazada');
  await expect(row(a)).toContainText(reason);
  await button(row(b),'Cancelar').click();
  await expect(row(b)).toContainText('Cancelada');
  await expect(button(row(b),'Enviar')).toHaveCount(0);
  await size(page,1366);
  await button(row(c),'Enviar').click();
  await expect(row(c)).toContainText('Pendiente');
  await button(row(c),'Aprobar').click();
  await expect(row(c)).toContainText('Aprobada');
  const convert = button(row(c),'Crear orden');
  const dialog = page.getByRole('dialog',{name:'Convertir ' + c.number + ' en orden'});
  const confirm = button(dialog,'Crear orden de compra');
  const choose = async () => {
    await convert.click();
    await expect(dialog).toContainText(product.name);
    await expect(confirm).toBeDisabled();
    await dialog.locator('#request-supplier-search').fill(key);
    const select = dialog.getByRole('combobox',{name:'Proveedor',exact:true});
    await select.selectOption(supplier.id);
    await expect(confirm).toBeEnabled();
    return select;
  };
  const selected = await choose();
  await page.mouse.click(2,2);
  await expect(dialog).toBeVisible();
  await expect(selected).toHaveValue(supplier.id);
  await button(dialog,'Volver').click();
  await expect(dialog).toHaveCount(0);
  await expect(row(c)).toContainText('Aprobada');
  expect((await api(page,'purchases?search='+key)).totalItems).toBe(0);
  await choose();
  await confirm.click();
  await expect(row(c)).toContainText('Orden creada');
  const current = await read();
  expect(current.find(x=>x.id===a.id).decisionNote).toBe(reason);
  for(const draft of [a,b]) expect(current.find(x=>x.id===draft.id).purchaseOrderId ?? null).toBeNull();
  const createdId = current.find(x=>x.id===c.id).purchaseOrderId;
  expect(createdId).toBeTruthy();
  const orders = await api(page,'purchases?search='+key);
  expect(orders.items).toHaveLength(1);
  expect(orders.items[0]).toMatchObject({id:createdId,purchaseRequestId:c.id,supplierName:supplier.name,
    lines:[{productId:product.id,quantity:3,unitCost:20}]});
  expect(await stock()).toBe(1);
  await row(c).getByRole('link',{name:'Orden generada'}).click();
  await expect(page).toHaveURL('/app/purchases/'+createdId+'/print');
  const paper = page.locator('#purchase-print-document');
  await expect(paper).toContainText(supplier.name);
  await expect(paper).toContainText(product.name);
  await page.getByRole('link',{name:'Volver a compras',exact:true}).click();
  await expect(page).toHaveURL('/app/purchases');
  await expect(page.locator('#purchase-search')).toBeVisible();
});

test('Compras · paginar órdenes y cancelar una sin alterar existencias',async ({page,baseURL})=>{
  test.setTimeout(125000);
  await open(page,baseURL,'/app/purchases');
  const {key,order,stock} = await setup(page);
  for(let i=1;i<=26;i++) await order(i);
  const read = async () => (await api(page,'purchases?pageSize=100&search='+key)).items;
  const purchases = await read();
  expect(purchases).toHaveLength(26);
  const row = item => page.locator('table tbody tr').filter({has:page.locator('a[href="/app/purchases/'+item.id+'/print"]')});
  const first = purchases[0];
  const target = row(first);
  await page.locator('#purchase-search').fill(key);
  await turnPages(page,'órdenes de compra',target,row(purchases[25]));
  await size(page,390);
  const cancel = button(target,'Cancelar orden');
  // El cuadro de confirmación de compras usa una sección sin role=dialog.
  const dialog = page.locator('section.confirm-card').filter({hasText:first.number});
  const prompt = async () => {
    await cancel.click();
    await expect(dialog).toContainText(first.supplierName);
    await expect(dialog).toContainText(first.number);
  };
  await prompt();
  await page.mouse.click(2,2);
  await expect(dialog).toHaveCount(0);
  await expect(target.locator('td').first()).toContainText('Pendiente');
  await prompt();
  await button(dialog,'Cerrar').click();
  await expect(dialog).toHaveCount(0);
  await expect(cancel).toBeEnabled();
  await size(page,1366);
  await prompt();
  await button(dialog,'Volver').click();
  await expect(dialog).toHaveCount(0);
  expect((await read()).find(x=>x.id===first.id)).toEqual(first);
  await prompt();
  await button(dialog,'Confirmar cancelación').click();
  await expect(dialog).toHaveCount(0);
  await expect(target).toContainText('Cancelada');
  await expect(cancel).toHaveCount(0);
  const current = await read();
  expect(current).toHaveLength(26);
  expect(current.filter(x=>x.status!==first.status).map(x=>x.id)).toEqual([first.id]);
  expect(current.find(x=>x.id===first.id)).toMatchObject({amountPaid:0,balanceDue:0,payments:[],lines:[{receivedQuantity:0}]});
  expect(await stock()).toBe(1);
});

const invoiceFields = (order,issuedOn,invoiceNumber) => ({
  purchaseOrderId:order.id,invoiceNumber,issuedOn,lines:[{purchaseOrderLineId:order.lines[0].id,quantity:1}]
});

test('Facturas de proveedores · conciliación, comprobantes privados y paginación',async ({page,baseURL})=>{
  test.setTimeout(155000);
  await open(page,baseURL,'/app/purchase-invoices');
  const {key,product,stock,order,receive} = await setup(page);
  const purchase = await order(1,26);
  await receive(purchase);
  expect(await stock()).toBe(27);
  const issuedOn = await page.getByLabel('Fecha de emisión').inputValue();
  const invoice = i => key + '-FC-' + number(i);
  for (let i=1;i<=25;i++) await api(page,'supplier-invoices/',invoiceFields(purchase,issuedOn,invoice(i)));
  await visit(page,'/app/purchase-invoices?order='+purchase.id);
  await expect(page.getByRole('combobox',{name:'Orden recibida',exact:true})).toHaveValue(purchase.id);
  await expect(page.getByText(/Recibidas 26 · Facturadas 25/)).toBeVisible();
  const quantity = page.getByLabel('Facturar');
  const register = button(page,'Registrar factura');
  await page.getByLabel('Número de factura del proveedor').fill(invoice(26));
  await quantity.fill('2');
  await expect(quantity).toHaveAttribute('aria-invalid','true');
  await expect(register).toBeDisabled();
  await quantity.fill('1');
  const file = page.locator('fieldset input[type=file]').first();
  const remove = button(page,'Quitar comprobante');
  await file.setInputFiles({name:'invalido.txt',mimeType:'text/plain',buffer:Buffer.from('Ensayo')});
  await expect(page.getByText('Elige otro archivo o quita el comprobante para continuar.')).toBeVisible();
  await expect(register).toBeDisabled();
  await remove.click();
  await expect(remove).toHaveCount(0);
  const source = page.locator('fieldset strong').filter({hasText:product.name});
  const image = await source.screenshot({animations:'disabled'});
  const firstFile = key+'-recibido.png';
  await file.setInputFiles({name:firstFile,mimeType:'image/png',buffer:image});
  await expect(remove).toBeVisible();
  await expect(register).toBeEnabled();
  await register.click();
  await expect(page.getByText(new RegExp('Factura '+invoice(26)+' conciliada por'))).toBeVisible();
  const invoices = async () => (await api(page,'supplier-invoices/?pageSize=100&search='+key)).items;
  const list = await invoices();
  expect(list).toHaveLength(26);
  expect(list.reduce((sum,x)=>sum+x.total,0)).toBe(520);
  const saved = list.find(x=>x.invoiceNumber===invoice(26));
  expect(saved).toMatchObject({purchaseOrderId:purchase.id,total:20,attachments:[{fileName:firstFile,sizeBytes:image.length}]});
  const row = value => page.locator('table tbody tr').filter({hasText:value.invoiceNumber});
  await page.locator('#supplier-invoice-search').fill(key);
  await turnPages(page,'facturas',row(list[0]),row(list[25]));
  await size(page,390);
  const target = row(saved);
  const expand = target.locator('summary');
  await expand.click();
  const detail = target.locator('details');
  await expect(detail).toHaveAttribute('open','');
  await expect(detail).toContainText(product.name);
  await expect(detail).toContainText('1/5 comprobantes');
  const downloadReady = page.waitForEvent('download');
  await target.getByRole('link',{name:'Descargar '+firstFile,exact:true}).click();
  const download = await downloadReady;
  expect(download.suggestedFilename()).toBe(firstFile);
  const chunks = [];
  for await(const chunk of await download.createReadStream()) chunks.push(chunk);
  expect(Buffer.concat(chunks).equals(image)).toBeTruthy();
  await size(page,1366);
  const secondFile = key + '-detalle.png';
  const secondImage = await target.locator('td').first().screenshot({animations:'disabled'});
  await detail.locator('input[type=file]').setInputFiles({name:secondFile,mimeType:'image/png',buffer:secondImage});
  await expect(page.getByText(new RegExp('Se guardó '+secondFile+' de forma privada'))).toBeVisible();
  const updated = (await invoices()).find(x=>x.id===saved.id);
  expect(updated.attachments.map(x=>x.fileName).sort()).toEqual([firstFile,secondFile].sort());
  expect(updated.total).toBe(saved.total);
  expect(await stock()).toBe(27);
});

test('Compras · detalle del abono parcial vinculado a una factura de ensayo',async ({page,baseURL})=>{
  test.setTimeout(90000);
  await open(page,baseURL,'/app/purchase-invoices');
  const {key,order,register,receive,stock} = await setup(page);
  const purchase = await order(1);
  await receive(purchase);
  const issuedOn = await page.getByLabel('Fecha de emisión').inputValue();
  const invoice = await api(page,'supplier-invoices/',invoiceFields(purchase,issuedOn,key+'-AB'));
  // Asiento sintético del ERP local sin integración bancaria.
  const paid = await api(page,'purchases/'+purchase.id+'/payments',{idempotencyKey:randomUUID(),
    amount:5,method:1,reference:key,registerCode:register.code,supplierInvoiceId:invoice.id},200);
  expect(paid).toMatchObject({amountPaid:5,balanceDue:15,payments:[{reference:key,amount:5}]});
  // La respuesta de creación conserva fracciones de segundo que el catálogo no persiste.
  // Comparamos dos lecturas del catálogo para detectar cualquier cambio al desplegar el detalle.
  const readOrder = async () => {
    const {items} = await api(page,'purchases?search='+key);
    expect(items).toHaveLength(1);
    return items[0];
  };
  const before = await readOrder();
  expect(before).toMatchObject({id:purchase.id,amountPaid:5,balanceDue:15,payments:[{
    id:paid.payments[0].id,idempotencyKey:paid.payments[0].idempotencyKey,reference:key,amount:5,method:1
  }]});
  await visit(page,'/app/purchases');
  await page.locator('#purchase-search').fill(key);
  const row = page.locator('table tbody tr').filter({hasText:purchase.supplierName});
  await expect(row).toContainText(/Pendiente de pago por lo recibido.*15[.,]00/);
  await expect(row).toContainText(/Abonado.*5[.,]00/);
  const details = row.locator('details').filter({hasText:'1 pago(s)'});
  await details.locator('summary').click();
  await expect(details.locator('span').filter({hasText:/5[.,]00 · Transferencia/})).toBeVisible();
  await details.locator('summary').click();
  await expect(details.locator('span').filter({hasText:'Transferencia'})).toBeHidden();
  expect(await stock()).toBe(2);
  expect(await readOrder()).toEqual(before);
});

test('Pagos a proveedores · corte, paginación y abono con saldo comprobado', async ({page,baseURL}, testInfo)=>{
  test.setTimeout(190000);
  await open(page,baseURL,'/app/payables');
  const cutoff = page.getByLabel('Fecha de corte');
  const today = await cutoff.getAttribute('max');
  const prior = new Date(Date.parse(today+'T00:00:00Z')-86400000).toISOString().slice(0,10);
  const balance = page.getByRole('region',{name:'Resumen de vencimientos'}).locator('strong').first();
  const cents = async()=>Number((await balance.innerText()).replace(/\D/g,''));
  const initial = await cents();
  const {key,order,receive} = await setup(page);
  const purchase = await order(1,27);
  await receive(purchase);
  for(let i=1;i<=26;i++) await api(page,'supplier-invoices/',invoiceFields(purchase,today,key+'-FC-'+number(i)));
  expect(await cents()).toBe(initial);
  await button(page,'Actualizar').click();
  await expect.poll(cents).toBe(initial+52000);
  const pending = page.getByRole('region',{name:'Mercancía recibida pendiente de factura'});
  await expect(pending).toBeVisible();
  const download = page.locator('a[href*="payables-aging.csv"]');
  await cutoff.fill(prior);
  await expect(page.getByText(/Fecha sin aplicar/)).toBeVisible();
  await expect(download).toHaveAttribute('href',new RegExp(today));
  await button(page,'Consultar corte').click();
  await expect(page.getByText('Corte histórico de solo consulta.')).toBeVisible();
  await expect(download).toHaveAttribute('href',new RegExp(prior));
  await expect(button(page,'Registrar pago')).toHaveCount(0);
  await button(page,'Volver a hoy').click();
  await expect(download).toHaveAttribute('href',new RegExp(today));
  await expect.poll(cents).toBe(initial+52000);
  const pager = page.getByRole('navigation',{name:'Paginación de cuentas por pagar'});
  const table = page.getByRole('region',{name:'Facturas de proveedores',exact:true});
  const rows = table.locator('tbody tr');
  const first = await rows.first().locator('td').first().innerText();
  const go = async(label,n)=>{
    await button(pager,label).click();
    await expect(pager).toContainText('Página '+n+' de');
    await expect.poll(cents).toBe(initial+52000);
  };
  await go('Siguiente',2);
  expect(await rows.first().locator('td').first().innerText()).not.toEqual(first);
  await go('Anterior',1);
  expect(await rows.first().locator('td').first().innerText()).toEqual(first);
  const ours = rows.filter({hasText:key}).first();
  const pages = Number((await pager.innerText()).match(/Página 1 de (\d+)/)[1]);
  for(let n=2;!(await ours.count()) && n<=pages; n++) await go('Siguiente',n);
  const invoice = await ours.locator('td strong').first().innerText();
  expect(invoice.startsWith(key+'-FC-')).toBeTruthy();
  const row = rows.filter({hasText:invoice});
  const action = button(row,'Registrar pago');
  const reference = row.locator('details summary');
  await expect(reference).toContainText(purchase.number.slice(-8));
  await expect(row.getByText(purchase.number,{exact:true})).toBeHidden();
  await reference.focus();
  await page.keyboard.press('Enter');
  await expect(row.getByText(purchase.number,{exact:true})).toBeVisible();
  await page.keyboard.press('Enter');
  await expect(row.getByText(purchase.number,{exact:true})).toBeHidden();
  for (const width of [1366,320,768,390]) {
    await size(page,width);
    await expect.poll(()=>table.evaluate(t=>t.scrollWidth-t.clientWidth)).toBeLessThanOrEqual(1);
    await action.evaluate(b=>b.scrollIntoView({block:'center',behavior:'instant'}));
    await expect(action).toBeInViewport({ratio:0.99});
    if(width<=768) expect((await action.boundingBox()).height).toBeGreaterThanOrEqual(44);
    if([1366,390].includes(width)) await page.screenshot({path:testInfo.outputPath('pago-'+width+'.png'),animations:'disabled'});
  }
  const dialog = page.getByRole('dialog',{name:'Registrar pago'});
  for (const exit of ['Cancelar','Cerrar','Escape','fondo']) {
    await action.click();
    await expect(dialog).toContainText(invoice);
    expect(Number(await dialog.getByLabel('Importe').inputValue())).toBe(20);
    await dialog.getByLabel('Importe').fill('7.25');
    if(exit==='fondo') await page.locator('.modal-backdrop').click({position:{x:2,y:2}});
    else if(exit==='Escape') await page.keyboard.press('Escape');
    else await button(dialog,exit).click();
    await expect(dialog).toHaveCount(0);
    expect(await cents()).toBe(initial+52000);
  }
  await action.click();
  await dialog.getByLabel('Importe').fill('7.25');
  await dialog.getByLabel('Método').selectOption({label:'Transferencia'});
  await dialog.getByLabel(/Referencia/).fill('TR-'+key);
  await page.screenshot({path:testInfo.outputPath('pago-formulario-390.png'),animations:'disabled'});
  await button(dialog,'Confirmar pago').click();
  await expect(page.getByText('Pago aplicado a la factura '+invoice+'.')).toBeVisible();
  await expect.poll(cents).toBe(initial+52000-725);
  await expect(row.locator('[data-ledger-label="Saldo pendiente"]')).toContainText(/12[.,]75/);
  await button(page,'Actualizar').click();
  await expect(row).toContainText(/Pagado .*7[.,]25/);
  await pending.getByRole('link',{name:'Conciliar facturas'}).click();
  await expect(page).toHaveURL('/app/purchase-invoices');
  await expect(page.getByLabel('Fecha de emisión')).toBeVisible();
});
