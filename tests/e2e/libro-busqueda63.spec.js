const {expect,test}=require('@playwright/test');
const {randomUUID}=require('node:crypto');
const {openLocalWorkspace,waitForInteractiveRender}=require('./local-workspace');

test.use({trace:'off',screenshot:'off',video:'off',serviceWorkers:'block'});
test('Cotización conserva el artículo elegido al consultar la página siguiente y volver',async({page,baseURL},info)=>{
  test.setTimeout(170000);
  const local=new URL(baseURL);
  expect(['localhost','127.0.0.1','[::1]']).toContain(local.hostname);
  await page.context().route(/^https?:/,r=>new URL(r.request().url()).origin===local.origin?r.continue():r.abort());
  const path='/app/sales/quotes';
  await openLocalWorkspace(page,baseURL,path);
  const key='QP-'+randomUUID().slice(0,8);
  const ids=new Set();
  // Usar un lote único con dos páginas, sin existencias ni facturas.
  for (let i=1;i<=26;i++){
    const sku=key+'-'+String(i).padStart(2,'0');
    const response=await page.request.post('/api/v1/products',{maxRedirects:0,data:{
      sku,name:'Muestra '+sku,category:'Ensayo',unitPrice:i+10,stockOnHand:0,initialUnitCost:1,taxRateOverride:0
    }});
    expect(response.status()).toBe(201);
    ids.add((await response.json()).id);
  }
  expect(ids.size).toBe(26);
  await Promise.all([waitForInteractiveRender(page),page.goto(path)]);
  const editor=page.getByRole('group',{name:'Buscar productos',exact:true});
  await editor.locator('#quote-product-search').fill(key);
  const status=editor.locator('span[role=status]');
  const chosen=editor.getByRole('combobox');
  const prev=editor.getByRole('button',{name:'Anterior',exact:true});
  const next=editor.getByRole('button',{name:'Siguiente',exact:true});
  const visibleIds=()=>chosen.locator('option').evaluateAll(all=>all.map(o=>o.value).filter(Boolean));
  await expect(status).toHaveText('26 productos · página 1 de 2');
  await expect(prev).toBeDisabled();
  const first=await visibleIds();
  expect(first.length).toBe(25);
  expect(first.every(id=>ids.has(id))).toBe(true);
  const picked=first[7];
  await chosen.selectOption(picked);
  await page.getByLabel('Cantidad',{exact:true}).first().fill('3');
  await page.setViewportSize({width:390,height:844});
  await next.press('Enter');
  await expect(status).toHaveText('26 productos · página 2 de 2');
  await expect(next).toBeDisabled();
  await expect(chosen).toHaveValue(picked);
  const second=await visibleIds();
  expect(second.length).toBe(2);
  expect(new Set([...first,...second])).toEqual(ids);
  expect(await editor.evaluate(e=>e.scrollWidth-e.clientWidth)).toBeLessThanOrEqual(1);
  await editor.screenshot({path:info.outputPath('consulta-cotizar-390.png'),animations:'disabled'});
  await prev.press('Space');
  await expect(status).toHaveText('26 productos · página 1 de 2');
  await expect(chosen).toHaveValue(picked);
  await expect(prev).toBeDisabled();
  expect(await visibleIds()).toEqual(first);
  await expect(page.getByLabel('Cantidad',{exact:true}).first()).toHaveValue('3');
});
