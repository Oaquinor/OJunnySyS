const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

const action = (root, name) => root.getByRole('button',{name,exact:true});
const stamp = () => randomUUID().slice(0,8).toUpperCase();
async function list(page,key,all=false) {
  const response=await page.request.get('/api/v1/products?search='+key+'&includeInactive='+all);
  expect(response.status()).toBe(200);
  return response.json();
}

async function widths(page,dialog,info) {
  for (const [width,height] of [[1366,880],[768,1024],[320,760],[390,844]]) {
    await page.setViewportSize({width,height});
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    await expect.poll(()=>dialog.evaluate(el=>el.scrollWidth-el.clientWidth)).toBe(0);
    if ([1366,390].includes(width)) {
      await dialog.evaluate(el=>el.scrollTop=0);
      if(width===1366){
        const cost=await dialog.getByLabel('Costo unitario inicial').boundingBox();
        const bar=await dialog.locator('.workspace-editor-actions').boundingBox();
        expect(cost.y+cost.height).toBeLessThanOrEqual(bar.y);
      }
      await page.screenshot({path:info.outputPath('alta-'+width+'.png'),animations:'disabled'});
    }
  }
}

// Semilla local exclusiva. Cada ejecución crea sus propios productos y clasificaciones.
test('Catálogo · dos productos seguidos conservan solo la clasificación y el almacén',async({page,baseURL},info)=>{
  test.setTimeout(130000);
  await openLocalWorkspace(page,baseURL,'/app/products');
  const key=stamp(), group='Cocina '+key, sub='Preparación '+key, sku='MOL-'+key;
  const create=action(page,'Nuevo producto');
  const modal=page.getByRole('dialog',{name:'Editor de producto'});
  const field=name=>['Subgrupo','Grupo de artículos','Almacén inicial'].includes(name)
    ? modal.getByRole('combobox',{name,exact:true}) : modal.getByLabel(name,{exact:name==='SKU'});
  const product=modal.getByLabel('Nombre',{exact:true});
  await create.click();
  await page.mouse.click(3,3);
  await expect(modal).toBeVisible();
  await action(modal,'Cerrar').click();
  await expect(modal).toHaveCount(0);
  await create.click();
  await product.fill('Molino de café · manual');
  await field('SKU').fill(sku);
  await field('Grupo de artículos').selectOption('__new_group__');
  await field('Nombre del grupo nuevo').fill(group);
  await action(modal,'Guardar grupo').click();
  await expect(field('Grupo de artículos')).toHaveValue(group);
  await field('Subgrupo').selectOption('__new_subgroup__');
  await field('Nombre del subgrupo').fill(sub);
  await action(modal,'Guardar subgrupo').click();
  await expect(field('Subgrupo')).toHaveValue(sub);
  const warehouse=await field('Almacén inicial').inputValue();
  await field('Código de barras').fill('BC-'+key);
  await field('Precio de venta').fill('930');
  await field('Existencias iniciales').fill('3');
  await field('Costo unitario inicial').fill('410');
  await modal.getByText('Variantes · color, talla u otros atributos').click();
  await field('Familia de variantes').fill('Molinos '+key);
  await field('Variante / atributos').fill('Azul');
  const file=await page.request.get('/images/branding/ojunnysy-icon.png');
  expect(file.ok()).toBe(true);
  await field('Seleccionar imagen del producto').setInputFiles({name:'ensayo.png',mimeType:'image/png',buffer:await file.body()});
  await expect(modal.locator('img[alt^="Vista previa"]')).toHaveAttribute('src',/media\/products\//);
  await field('Seguir en este grupo y almacén').check();
  await action(modal,'Guardar y seguir').click();
  await expect(modal.getByRole('status').filter({hasText:sku})).toBeVisible();
  await expect(product).toBeFocused();
  await expect(product).toHaveValue('');
  for(const label of ['SKU','Código de barras','Variante / atributos','Familia de variantes','Enlace de la imagen']){
    await expect(field(label)).toHaveValue('');
  }
  await expect(modal.locator('img[alt^="Vista previa"]')).toHaveCount(0);
  await expect(field('Seleccionar imagen del producto')).toHaveValue('');
  await expect(field('Grupo de artículos')).toHaveValue(group);
  await expect(field('Subgrupo')).toHaveValue(sub);
  await expect(field('Almacén inicial')).toHaveValue(warehouse);
  await expect(field('Existencias iniciales')).toHaveValue('0');
  await expect(field('Precio de venta')).toHaveValue(/^0([.,]0+)?$/);
  await expect(field('Costo unitario inicial')).toHaveValue('');
  const first=await list(page,sku);
  expect(first).toHaveLength(1);
  expect(first[0]).toMatchObject({sku,stockOnHand:3,unitPrice:930,barcode:'BC-'+key});
  expect(first[0].imageUrl).toMatch(/^\/media\/products\//);
  const afterUpload=await page.request.get(first[0].imageUrl);
  expect(afterUpload.status()).toBe(200);
  expect((await afterUpload.body()).equals(await file.body())).toBe(true);
  await product.fill('Prensa francesa · 600 ml');
  await field('SKU').fill('PRE-'+key);
  await field('Precio de venta').fill('850');
  await field('Precio de venta').press('Tab');
  await widths(page,modal,info);
  await field('Seguir en este grupo y almacén').uncheck();
  await action(modal,'Guardar producto').click();
  await expect(modal).toHaveCount(0);
  const next=await list(page,'PRE-'+key);
  expect(next).toHaveLength(1);
  expect(next[0]).toMatchObject({sku:'PRE-'+key,stockOnHand:0,unitPrice:850,category:first[0].category});
  expect(next[0].imageUrl ?? '').toBe('');
  expect(next[0].barcode ?? '').toBe('');
  expect((await list(page,sku))[0]).toMatchObject({stockOnHand:3,unitPrice:930});
});

async function seed(page,sku,name) {
  const count=(await (await page.request.get('/api/v1/products/catalog?page=1&pageSize=25')).json()).totalCount;
  for(let i=0;i<Math.max(1,26-count);i++){
    const response=await page.request.post('/api/v1/products',{data:{
      sku:i?'OTR-'+i+sku.slice(-7):sku,name:i?name+' '+i:name,category:'Ensayo',
      unitPrice:100,stockOnHand:0,initialUnitCost:20,taxRateOverride:0
    }});
    expect(response.status()).toBe(201);
  }
}

async function pages(section) {
  await action(section,'Siguiente').click();
  await expect(section.getByText(/Página 2 de /)).toBeVisible();
  await action(section,'Anterior').click();
  await expect(section.getByText(/Página 1 de /)).toBeVisible();
}

test('Catálogo · paginar, cancelar y confirmar el cambio de estado sin perder el producto',async({page,baseURL})=>{
  test.setTimeout(120000);
  await openLocalWorkspace(page,baseURL,'/app/products');
  const key=stamp(), sku='TAZ-'+key;
  await seed(page,sku,'Taza '+key);
  const search=page.getByPlaceholder('Buscar producto, SKU, barras o variante…');
  const row=page.getByRole('row').filter({has:page.getByRole('cell',{name:sku,exact:true})});
  await search.fill(sku);
  await expect(row).toHaveCount(1);
  await search.fill('');
  await pages(page.getByRole('navigation',{name:'Paginación de productos'}));
  await search.fill(sku);
  const dialog=page.getByRole('dialog',{name:'Desactivar producto'});
  for(const method of ['Fondo','Cerrar','Cancelar','Escape']){
    await action(row,'Desactivar').click();
    await expect(action(dialog,'Cancelar')).toBeFocused();
    if(method==='Fondo') await page.mouse.click(3,3);
    else if(method==='Escape') await page.keyboard.press('Escape');
    else await action(dialog,method).click();
    await expect(dialog).toHaveCount(0);
    expect((await list(page,sku)).find(p=>p.sku===sku).isActive).toBe(true);
  }
  await action(row,'Desactivar').click();
  await action(dialog,'Desactivar').click();
  await expect(row).toHaveCount(0);
  expect((await list(page,sku,true)).find(p=>p.sku===sku).isActive).toBe(false);
  await page.getByLabel('Mostrar inactivos').check();
  await action(row,'Activar').click();
  await action(page.getByRole('dialog',{name:'Reactivar producto'}),'Reactivar').click();
  await expect(action(row,'Desactivar')).toBeVisible();
  expect((await list(page,sku)).find(p=>p.sku===sku)).toMatchObject({isActive:true,unitPrice:100,stockOnHand:0});
});

test('Precios · edición, vigencia y redondeo de una excepción sin cambiar otra lista',async({page,baseURL},info)=>{
  test.setTimeout(145000);
  await openLocalWorkspace(page,baseURL,'/app/products/prices');
  const key=stamp(), sku='PRECIOS-'+key, item='Cuchara '+key;
  await seed(page,sku,item);
  const field=page.getByPlaceholder('Ej. Mayorista');
  const article=name=>page.getByRole('article').filter({hasText:name});
  const heading=name=>page.getByRole('heading',{name,exact:true});
  const make=async name=>{
    await field.fill(name);
    await action(page,'Crear lista').click();
    await expect(heading(name)).toBeVisible();
    await expect(field).toHaveValue('');
  };
  const fetchList=async name=>(await (await page.request.get('/api/v1/price-lists/?includeInactive=true')).json()).find(l=>l.name===name);
  const check=async id=>(await (await page.request.get('/api/v1/price-lists/'+id+'/products?search='+sku)).json()).items.find(p=>p.sku===sku);
  const temp='Café '+key, main='Distribución '+key, other='General '+key;
  await make(temp);
  await action(article(temp),'Editar nombre').click();
  await expect(field).toHaveValue(temp);
  await field.fill('Descartar');
  await action(page,'Cancelar edición').click();
  await expect(field).toHaveValue('');
  expect((await fetchList(temp)).name).toBe(temp);
  await action(article(temp),'Editar nombre').click();
  await field.fill(main);
  await action(page,'Guardar cambios').click();
  await expect(heading(main)).toBeVisible();
  const primary=await fetchList(main);
  await make(other);
  const secondary=await fetchList(other);
  const select=article(main).locator('button[aria-pressed]');
  await select.click();
  await expect(heading(main)).toBeVisible();
  await action(article(main),'Desactivar').click();
  await expect(action(article(main),'Activar')).toBeVisible();
  expect((await fetchList(main)).isActive).toBe(false);
  await action(article(main),'Activar').click();
  await expect(action(article(main),'Desactivar')).toBeVisible();
  expect((await fetchList(main)).isActive).toBe(true);
  await pages(page);
  const search=page.getByPlaceholder('Nombre o SKU');
  await search.fill(sku);
  const line=article(sku), amount=line.getByLabel('Precio de '+item,{exact:true});
  await expect(amount).toBeEnabled();
  await amount.fill('86.255');
  await expect(line.getByRole('status')).toContainText(/redondea a .*86[.,]26/);
  await expect(line.getByRole('status')).toContainText(/13[.,]74 menos/);
  await select.click();
  await expect(search).toHaveValue(sku);
  await expect(amount).toHaveValue('86.255');
  for(const [width,height] of [[1366,880],[390,844],[320,760]]){
    await page.setViewportSize({width,height});
    await amount.evaluate(el=>el.scrollIntoView({block:'center',behavior:'instant'}));
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    if(width!==320) await page.screenshot({path:info.outputPath('precio-'+width+'.png'),animations:'disabled'});
  }
  await action(line,'Guardar').click();
  await expect(action(line,'Restablecer')).toBeVisible();
  expect(await check(primary.id)).toMatchObject({effectivePrice:86.26,basePrice:100,overridePrice:86.26});
  expect((await check(secondary.id)).effectivePrice).toBe(100);
  await action(line,'Restablecer').click();
  await expect(action(line,'Restablecer')).toHaveCount(0);
  await expect.poll(async()=>(await check(primary.id)).effectivePrice).toBe(100);
  expect((await check(secondary.id)).effectivePrice).toBe(100);
});
