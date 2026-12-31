const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

// Solo en la empresa desechable de Playwright. Cada caso filtra por su propia serie de ensayo.
const button = (scope,name) => scope.getByRole('button',{name,exact:true});
const series = () => 'QA55-' + randomUUID().slice(0,8).toUpperCase();
const api = async (page,path,data,status=data?201:200) => {
  const result = await page.request.fetch('/api/v1/' + path, {method:data?'POST':'GET',data,maxRedirects:0});
  expect(result.status(),path).toBe(status);
  return result.json();
};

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

const choose = (root,name) => root.getByRole('combobox',{name,exact:true});
const region = (root,name) => root.getByRole('region',{name,exact:true});
async function products(page) {
  const key = series();
  const registers = await api(page,'pos/registers?includeInactive=false');
  const warehouseId = registers.find(x=>x.code==='MAIN').warehouseId;
  const create = (name,sku,initialUnitCost) => api(page,'products',{
    name:name+' '+key,sku:sku+'-'+key,category:'Ensayo',unitPrice:50,
    stockOnHand:10,taxRateOverride:0,initialUnitCost,initialWarehouseId:warehouseId
  });
  const first = await create('Base','B',5);
  const second = await create('Porción','P',10);
  const stock = async () => {
    const list = await api(page,'products?search='+key);
    return [first,second].map(item=>list.find(x=>x.id===item.id).stockOnHand);
  };
  return {key,warehouseId,first,second,stock};
}

test('Producción · del borrador al costo conciliado y sus dos movimientos',async ({page,baseURL},testInfo)=>{
  test.setTimeout(120000);
  const path='/app/inventory/production';
  await open(page,baseURL,path);
  const {warehouseId,first,second,stock} = await products(page);
  await visit(page,path);
  await button(page,'Nueva orden').click();
  const form = page.locator('fieldset').filter({hasText:'Orden de fabricación'});
  const output = choose(form,'Producto terminado');
  const input = choose(form,'Insumo');
  await choose(form,'Almacén de fabricación').selectOption(warehouseId);
  await output.selectOption(second.id);
  await expect(input.locator('option[value="'+second.id+'"]')).toHaveCount(0);
  await form.getByLabel('Cantidad a fabricar').fill('2');
  const save = button(form,'Guardar borrador');
  const preview = region(form,'Consumo previsto por unidad');
  const add = async amount=>{
    await input.selectOption(first.id);
    await form.getByLabel('Cantidad a consumir').fill(amount);
    await expect(save).toBeDisabled();
    await button(form,'Añadir insumo').click();
    await expect(preview).toContainText(first.name);
    await expect(input.locator('option[value="'+first.id+'"]')).toHaveCount(0);
  };
  await add('6');
  await expect(preview).toContainText('3 por unidad terminada');
  await button(form,'Quitar').click();
  await expect(preview).toHaveCount(0);
  await expect(save).toBeDisabled();
  await add('4');
  await button(page,'Ocultar formulario').click();
  await expect(form).toHaveCount(0);
  await button(page,'Nueva orden').click();
  await expect(preview).toContainText('2 por unidad terminada');
  await save.click();
  await expect(page.getByText('Borrador guardado sin mover existencias.')).toBeVisible();
  const order = page.getByRole('article').filter({hasText:second.name});
  await expect(order).toContainText('Borrador');
  await expect(order).toContainText(first.name);
  expect(await stock()).toEqual([10,10]);
  const execute = order.getByRole('button',{name:/^Ejecutar orden de /});
  await execute.click();
  await expect(order).toContainText('Ejecutada');
  await expect(execute).toHaveCount(0);
  expect(await stock()).toEqual([6,12]);
  await button(page,'Actualizar').click();
  await expect(page.getByText(/Orden ejecutada\. Se consumieron/)).toHaveCount(0);
  await expect(order).toContainText(/Costo del lote · .*20[.,]00/);
  await expect(order).toContainText('Costo unitario · 10');
  const reference = order.locator('details').filter({hasText:'Referencia de inventario'});
  await reference.locator('summary').click();
  await expect(reference.locator('p')).toBeVisible();
  await expect(reference.locator('p')).toHaveText(/^OF-[a-f0-9]{32}$/i);
  await button(order,'Conciliar costo').click();
  const report = region(order,'Conciliación de fabricación');
  await expect(report.getByRole('status')).toHaveText('Costo conciliado');
  await expect(report.locator('dd')).toHaveText([/20[.,]00/,/20[.,]00/,/[^0-9]0[.,]00/]);
  await expect(report).toContainText('Movimiento -4');
  await expect(report).toContainText('Movimiento 2');
  const moves = report.locator('details');
  await expect(moves).toHaveCount(2);
  const ids = [];
  for (let i=0;i<2;i++) {
    await moves.nth(i).locator('summary').click();
    const id = moves.nth(i).locator('p');
    await expect(id).toBeVisible();
    await expect(id).toHaveText(/^[0-9a-f-]{36} · .* UTC$/i);
    ids.push((await id.textContent()).split(' ')[0]);
  }
  expect(new Set(ids).size).toBe(2);
  await size(page,390);
  await report.scrollIntoViewIfNeeded();
  await page.screenshot({path:testInfo.outputPath('produccion-390.png'),animations:'disabled'});
  await size(page,1366);
  await button(order,'Actualizar conciliación').click();
  await expect(report.getByRole('status')).toHaveText('Costo conciliado');
  for (const id of ids) await expect(report).toContainText(id);
  await button(order,'Ocultar detalle').click();
  await expect(report).toHaveCount(0);
  await expect(button(order,'Conciliar costo')).toHaveAttribute('aria-expanded','false');
  expect(await stock()).toEqual([6,12]);
});

test('Recetas · conservar la conversión por porción y desactivar sin descontar inventario',async ({page,baseURL})=>{
  test.setTimeout(90000);
  const path = '/app/restaurant/recipes';
  await open(page,baseURL,path);
  const {first,second,stock} = await products(page);
  await visit(page,path);
  const dish = choose(page,'Plato o producto vendido');
  const ingredient = choose(page,'Insumo');
  await dish.selectOption(second.id);
  await expect(ingredient.locator('option[value="'+second.id+'"]')).toHaveCount(0);
  await ingredient.selectOption(first.id);
  await page.getByLabel('Cantidad por porción').fill('4');
  await page.getByLabel('Factor de conversión').fill('0.5');
  const save = button(page,'Guardar receta');
  await expect(save).toBeDisabled();
  await button(page,'Añadir insumo').click();
  const remove = button(page,'Quitar '+first.name);
  await expect(remove).toBeVisible();
  await expect(page.locator('fieldset')).toContainText(/4 × 0[.,]5 = 2(?:[.,]0+)? unidades/);
  await save.click();
  await expect(page.getByText('Receta guardada para nuevas comandas.')).toBeVisible();
  await visit(page,path);
  await size(page,390);
  const catalog = region(page,'Recetario');
  await catalog.getByLabel('Buscar receta por nombre o código').fill(second.sku);
  const recipe = catalog.getByRole('button').filter({hasText:second.name});
  await expect(recipe).toContainText(/1 insumo/);
  await recipe.click();
  await expect(dish).toHaveValue(second.id);
  await expect(page.locator('fieldset')).toContainText(/4 × 0[.,]5 = 2(?:[.,]0+)? unidades/);
  await remove.click();
  await expect(save).toBeDisabled();
  await button(page,'Desactivar receta para nuevas comandas').click();
  await expect(page.getByText('Receta desactivada.')).toBeVisible();
  await expect(recipe).toHaveCount(0);
  await visit(page,path);
  await dish.selectOption(second.id);
  await expect(remove).toHaveCount(0);
  await expect(save).toBeDisabled();
  await expect(button(page,'Desactivar receta para nuevas comandas')).toHaveCount(0);
  expect(await stock()).toEqual([10,10]);
});

const dining = '/app/restaurant';
async function view(page,name) {
  const tab = button(page.getByRole('navigation',{name:'Vistas de restaurante'}),name);
  await tab.click();
  await expect(tab).toHaveAttribute('aria-pressed','true');
}
async function service(page) {
  const catalog = await products(page);
  const names = await page.locator('article h3').allTextContents();
  const free = Array.from({length:999},(_,i)=>999-i).filter(n=>!names.includes('Mesa '+n));
  expect(free.length).toBeGreaterThanOrEqual(2);
  const [from,to] = free;
  const ticket = n=>page.getByRole('article').filter({has:page.getByRole('heading',{name:'Mesa '+n,exact:true})});
  const draft = page.locator('fieldset').filter({hasText:'Nombre o código'});
  const table = draft.getByLabel('Mesa',{exact:true});
  await table.fill(String(from));
  async function add(product,station='Kitchen') {
    await draft.getByLabel('Nombre o código').fill(product.sku);
    await button(draft,'Buscar').click();
    const menu=choose(draft,'Producto');
    await expect(menu.locator('option')).toHaveCount(2);
    await menu.selectOption(product.id);
    await choose(draft,'Estación').selectOption(station);
    await button(draft,'Agregar producto').click();
    await expect(button(draft,'Quitar '+product.name)).toBeVisible();
  }
  return {...catalog,from,to,ticket,table,draft,add};
}

test('Restaurante · corregir consumos, trasladar y cancelar sin mover inventario',async ({page,baseURL},testInfo)=>{
  test.setTimeout(110000);
  await open(page,baseURL,dining);
  const {first,second,stock,from,to,ticket,table,draft,add} = await service(page);
  await size(page,390);
  await add(second);
  await button(draft,'Quitar '+second.name).click();
  const send = button(draft,'Enviar comanda');
  await expect(send).toBeDisabled();
  await add(first);
  await send.click();
  const current = ticket(from);
  await expect(current).toContainText(first.name);
  await expect(current).not.toContainText(second.name);
  const extras = button(current,'Agregar consumos');
  await extras.click();
  await expect(table).not.toBeEditable();
  await add(second,'Bar');
  await button(draft,'Salir y descartar borrador').click();
  await expect(table).toBeEditable();
  await expect(send).toBeDisabled();
  await expect(current).not.toContainText(second.name);
  await extras.click();
  await add(second,'Bar');
  await button(draft,'Enviar consumos nuevos').click();
  await expect(current).toContainText(second.name);
  await expect(current).toContainText('Barra');
  const total = await current.locator('header span').innerText();
  await current.locator('summary').filter({hasText:'Trasladar mesa'}).click();
  const next = current.getByLabel('Mesa de destino');
  const move = button(current,'Confirmar traslado');
  await next.fill(String(from));
  await expect(current.getByRole('alert')).toContainText('Mesa ocupada');
  await expect(move).toBeDisabled();
  await next.fill(String(to));
  await expect(move).toBeEnabled();
  await move.click();
  await expect(current).toHaveCount(0);
  const target = ticket(to);
  await expect(target).toContainText(first.name);
  await expect(target).toContainText(second.name);
  await expect(target.locator('header span')).toHaveText(total);
  await target.scrollIntoViewIfNeeded();
  await page.screenshot({path:testInfo.outputPath('mesa-390.png'),animations:'disabled'});
  await size(page,1366);
  await target.locator('summary').filter({hasText:'Cancelar comanda'}).click();
  const cancel = button(target,'Confirmar cancelación');
  await expect(cancel).toBeDisabled();
  await target.getByLabel('Motivo').fill('Ensayo de traslado sin cobro');
  await cancel.click();
  await expect(target).toHaveCount(0);
  await button(page,'Actualizar mesas').click();
  await expect(button(page,'Actualizar mesas')).toBeEnabled();
  await expect(target).toHaveCount(0);
  await visit(page,dining);
  await expect(ticket(from)).toHaveCount(0);
  await expect(ticket(to)).toHaveCount(0);
  await expect(page.getByRole('link',{name:/Venta registrada/})).toHaveCount(0);
  expect(await stock()).toEqual([10,10]);
});

const shiftLabel='Abrir turno para cobrar en MAIN';
test('Restaurante · ir desde caja cerrada a la apertura de turno MAIN',async ({page,baseURL})=>{
  await open(page,baseURL,dining);
  await view(page,'Caja');
  const link=page.getByRole('link',{name:shiftLabel});
  // No se cierra un turno ya existente para fabricar una condición de la prueba.
  const response=await page.request.get('/api/v1/cash/session?registerCode=MAIN',{maxRedirects:0});
  expect(response.status()).toBe(200);
  const existing=JSON.parse((await response.text()).trim() || 'null');
  test.skip(!!existing,'MAIN ya tiene turno abierto. Requiere la semilla local inicial.');
  await expect(link).toBeVisible();
  await link.click();
  await expect(page).toHaveURL('/app/cash');
  await expect(choose(page,'Terminal')).toHaveValue('MAIN');
  await expect(page.getByLabel('Fondo inicial')).toBeVisible();
  await expect(button(page,'Abrir caja')).toBeVisible();
});

test('Restaurante · dividir la cuenta por artículo y comprobar los dos recibos',async ({page,baseURL})=>{
  test.setTimeout(140000);
  await open(page,baseURL,'/app/cash');
  const register = page.locator('select').filter({has:page.locator('option[value="MAIN"]')});
  await register.selectOption('MAIN');
  const openShift = button(page,'Abrir caja');
  const counted = page.getByLabel('Efectivo contado');
  await expect(openShift.or(counted)).toBeVisible();
  if (await openShift.isVisible()) {
    await page.getByLabel('Fondo inicial').fill('100');
    await openShift.click();
  }
  await expect(counted).toBeVisible();
  await visit(page,dining);
  const {first,second,stock,from,ticket,draft,add} = await service(page);
  await add(first);
  await add(second,'Bar');
  await button(draft,'Enviar comanda').click();
  const current = ticket(from);
  await expect(current).toContainText(second.name);
  await view(page,'Caja');
  await expect(current).toContainText('Falta completar la preparación');
  await expect(button(current,'Cobrar mesa')).toHaveCount(0);
  for (const [station,product] of [['Cocina',first],['Barra',second]]) {
    await view(page,station);
    await expect(current).toContainText('0 de 1 listos');
    await button(current,'Marcar listo · '+product.name).click();
    await expect(current).toHaveCount(0);
  }
  await view(page,'Caja');
  await current.getByLabel('Dividir por artículos').check();
  const partial=button(current,'Cobrar selección');
  await expect(partial).toBeDisabled();
  await current.getByRole('checkbox',{name:new RegExp(first.name)}).check();
  await expect(current.getByText(/^Este recibo/)).toContainText(/50[.,]00/);
  await expect(current.getByText(/^Saldo de la mesa/)).toContainText(/50[.,]00/);
  // Efectivo simulado en la empresa de pruebas, sin terminales ni integraciones externas.
  await current.getByLabel('Efectivo recibido').fill('50');
  await partial.click();
  const receipt=current.getByRole('link',{name:/Cobrado .*Ver recibo/});
  await expect(receipt).toContainText(/50[.,]00/);
  const firstUrl=await receipt.getAttribute('href');
  await expect(page.getByRole('link',{name:/Venta registrada · Abrir recibo/})).toHaveAttribute('href',firstUrl);
  expect(await stock()).toEqual([9,10]);
  await receipt.click();
  await expect(page).toHaveURL(firstUrl);
  const paper=page.locator('article.receipt-paper');
  await expect(paper).toContainText(first.name);
  await expect(paper).not.toContainText(second.name);
  await visit(page,dining);
  await expect(current.locator('summary').filter({hasText:'Cancelar comanda'})).toHaveCount(0);
  await view(page,'Caja');
  await expect(receipt).toHaveAttribute('href',firstUrl);
  await expect(current.locator('header span')).toContainText(/50[.,]00/);
  await current.getByLabel('Efectivo recibido').fill('50');
  await button(current,'Cobrar mesa').click();
  await expect(current).toHaveCount(0);
  const finalLink=page.getByRole('link',{name:/Venta registrada · Abrir recibo/});
  await expect(finalLink).toBeVisible();
  const secondUrl=await finalLink.getAttribute('href');
  expect(secondUrl).not.toBe(firstUrl);
  await finalLink.click();
  await expect(page).toHaveURL(secondUrl);
  await expect(paper).toContainText(second.name);
  await expect(paper).not.toContainText(first.name);
  expect(await stock()).toEqual([9,9]);
});

const coopPath='/app/cooperative';
const coopApi=(page,path,data)=>api(page,'cooperative/'+path,data,200);
const coopTab=(page,name)=>button(page.getByRole('navigation',{name:'Apartados de cooperativa'}),name);
async function member(page) {
  const key=series();
  const customer=await api(page,'customers',{firstName:'Socio',lastName:key,
    email:key.toLowerCase()+'@example.test',phone:''});
  const {id}=await coopApi(page,'members',{customerId:customer.id,code:'AF-'+key});
  return {key,memberId:id};
}
async function findCoop(page,key) {
  const form=region(page,'Buscar en cooperativa');
  await form.getByRole('searchbox').fill(key);
  await button(form,'Buscar registros').click();
}

test('Cooperativa · paginar cuentas y comprobar que el estado excluye los borradores',async ({page,baseURL})=>{
  test.setTimeout(200000);
  await open(page,baseURL,coopPath);
  const {key,memberId}=await member(page);
  // El tablero pagina de 100 en 100 y el selector de cuentas de 25 en 25.
  const code=i=>'AH-'+key+'-'+String(i).padStart(3,'0');
  const accounts=[];
  for(let i=1;i<=101;i++) accounts.push(await coopApi(page,'accounts',{memberId,code:code(i),currency:'DOP'}));
  const accountId=accounts[100].id;
  const reference='Borrador '+key;
  await coopApi(page,'movements',{accountId,requestId:randomUUID(),amount:42,reference,kind:0,
    occurredOn:new Date(Date.now()-86400000).toISOString().slice(0,10)});
  const statement=()=>coopApi(page,'accounts/'+accountId+'/statement');
  const original=await statement();
  expect(original).toMatchObject({account:{id:accountId,code:code(101),currency:'DOP',balance:0},entries:[]});
  await coopTab(page,'Cuentas').click();
  await expect(page.getByRole('heading',{name:'Saldos por cuenta'})).toBeVisible();
  await findCoop(page,key);
  const pager=page.getByRole('navigation',{name:'Páginas de cooperativa'});
  const prev=button(pager,'Página anterior');
  const next=button(pager,'Página siguiente');
  const openStatement=i=>button(page,'Estado de cuenta de '+code(i));
  await expect(openStatement(1)).toBeVisible();
  await expect(openStatement(100)).toBeVisible();
  await expect(openStatement(101)).toHaveCount(0);
  await expect(prev).toBeDisabled();
  await next.click();
  await expect(pager).toContainText('Página 2');
  await expect(next).toBeDisabled();
  await expect(openStatement(1)).toHaveCount(0);
  await size(page,390);
  await openStatement(101).click();
  const panel=region(page,'Estado de cuenta');
  await expect(panel.getByRole('heading')).toContainText(code(101));
  await expect(panel).toContainText('0 movimientos confirmados');
  await expect(panel).toContainText(/DOP 0[.,]00/);
  await expect(panel).not.toContainText(reference);
  await button(panel,'Cerrar estado').click();
  await expect(panel).toHaveCount(0);
  await expect(openStatement(101)).toBeVisible();
  await prev.click();
  await expect(pager).toContainText('Página 1');
  await expect(openStatement(1)).toBeVisible();
  await expect(openStatement(101)).toHaveCount(0);
  await size(page,1366);
  await coopTab(page,'Movimientos').click();
  await expect(page.getByRole('row').filter({hasText:reference})).toContainText('Borrador');
  const account=choose(page,'Cuenta');
  await page.getByLabel('Buscar Cuenta',{exact:true}).fill(key);
  await button(page,'Buscar Cuenta').click();
  await expect(page.getByText('101 resultados · página 1',{exact:true})).toBeVisible();
  const lookupPrev=button(page,'Anterior Cuenta');
  const lookupNext=button(page,'Siguiente Cuenta');
  await expect(lookupPrev).toBeDisabled();
  await account.selectOption(accounts[0].id);
  const option=i=>account.locator('option[value="'+accounts[i-1].id+'"]');
  await expect(option(26)).toHaveCount(0);
  await lookupNext.click();
  await expect(option(26)).toHaveCount(1);
  await expect(option(25)).toHaveCount(0);
  await expect(account).toHaveValue(accounts[0].id);
  await lookupPrev.click();
  await expect(option(25)).toHaveCount(1);
  await expect(option(26)).toHaveCount(0);
  await expect(account).toHaveValue(accounts[0].id);
  expect(await statement()).toEqual(original);
});

test('Cooperativa · enviar a revisión y cancelar sin dictaminar la propia solicitud',async ({page,baseURL})=>{
  test.setTimeout(90000);
  await open(page,baseURL,coopPath);
  const {key,memberId}=await member(page);
  const purpose='Solicitud de ensayo '+key;
  const {id}=await coopApi(page,'loans',{memberId,requestId:randomUUID(),principal:500,currency:'DOP',purpose});
  await coopTab(page,'Préstamos').click();
  await expect(page.getByRole('heading',{name:'Solicitudes recientes'})).toBeVisible();
  await findCoop(page,key);
  const loan=page.getByRole('article').filter({hasText:purpose});
  await expect(loan).toContainText('Borrador');
  await button(loan,'Enviar a revisión').click();
  await expect(loan).toContainText('En revisión');
  await expect(button(loan,'Registrar dictamen')).toHaveCount(0);
  const read=async()=>await coopApi(page,'?search='+key);
  const submitted=await read();
  expect(submitted.loans).toHaveLength(1);
  expect(submitted.loans[0]).toMatchObject({id,createdBy:submitted.currentActorId,principal:500,purpose});
  await size(page,390);
  await button(loan,'Cancelar solicitud').click();
  await expect(loan).toContainText('Cancelada');
  await expect(button(loan,'Cancelar solicitud')).toHaveCount(0);
  await expect(button(loan,'Enviar a revisión')).toHaveCount(0);
  const result=await read();
  expect(result.loans).toHaveLength(1);
  expect(result.loans[0].id).toBe(id);
  expect(result.loans[0].revision).toBeGreaterThan(submitted.loans[0].revision);
  expect(result.loans[0].reviewedBy??null).toBeNull();
  expect(result.accounts).toEqual([]);
  expect(result.movements).toEqual([]);
});
