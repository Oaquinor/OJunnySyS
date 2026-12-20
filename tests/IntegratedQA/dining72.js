const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5372',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }

 const route='/app/restaurant';
 const p=await login('e2e-admin','/app/accounting/periods');
 p.setDefaultTimeout(12000);
 const dec=p.locator('article').filter({hasText:/diciembre/i});
 if(await dec.getByText('Reabrir mes').count()){
  await p.getByLabel(/Motivo requerido/).fill('Pruebas Restaurante QA5372');
  await dec.getByText('Reabrir mes').click();
  await dec.getByText('Reabrir mes').waitFor({state:'hidden'});
 }
 await p.goto(route);await p.waitForTimeout(1800);
 const shot=async name=>{
  await p.screenshot({path:dir+'/'+name+'.png',fullPage:true});
  assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 };
 const btn=name=>p.getByRole('button',{name,exact:true});
 const table=p.getByRole('heading',{name:'Mesa 72',exact:true});
 await shot('inicio');
 const add=async (sku,station)=>{
  const select=p.locator('select').filter({hasText:'Selecciona un producto'});
  const value=await select.locator('option').filter({hasText:sku}).getAttribute('value');
  await select.selectOption(value);
  await p.getByLabel(/^Estación/).selectOption(station);
  await btn('Agregar producto').click();
  await p.getByText('Quitar',{exact:true}).first().waitFor()
 };
 if(!await table.count()){
  await p.getByLabel('Mesa',{exact:true}).fill('72');
  await add('CAF-001','Kitchen');await add('CAF-002','Bar');
  await btn('Enviar comanda').click();await table.waitFor();
  await add('CAF-001','Kitchen');await btn('Enviar comanda').click();
  await p.getByRole('alert').filter({hasText:/mesa/i}).waitFor();
  console.log('Duplicate rejected')
 }
 await p.reload();await table.waitFor();await p.waitForTimeout(1500);await shot('mesa');
 const denied=await login('reader5371',route);
 assert.equal(new URL(denied.url()).pathname,'/account/denied');
 const other=await login('segunda',route);
 assert.equal(await other.getByText('Mesa 72',{exact:true}).count(),0);
 console.log('Other tenant',new URL(other.url()).pathname,(await other.locator('main').innerText()).slice(-120));
 await p.setViewportSize({width:390,height:844});
 if(await btn('Marcar lista · Cocina').count()){
  await btn('Marcar lista · Cocina').press('Enter');
  await btn('Marcar lista · Cocina').waitFor({state:'hidden'});
  assert.equal(await btn('Cobrar mesa').count(),0)
 }
 await shot('barra');
 if(await btn('Marcar lista · Barra').count())await btn('Marcar lista · Barra').click();
 const cash=p.getByLabel('Efectivo recibido');
 await cash.fill('1');assert(await btn('Cobrar mesa').isDisabled());
 await cash.fill('1000');await p.waitForTimeout(600);await shot('cobrar');
 console.log(await p.locator('article').filter({has:table}).innerText());
 await btn('Cobrar mesa').dblclick();
 const link=p.getByText(/Venta registrada · Abrir recibo/);
 await link.waitFor();await table.waitFor({state:'hidden'});
 await link.click();await p.waitForURL('**/app/receipts/*');await p.waitForTimeout(1500);
 await shot('recibo');console.log(p.url(),(await p.locator('main').innerText()).slice(-300));
 await p.goto(route);await p.getByText('Todas las mesas están libres.').waitFor();
 console.log('PASS')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
