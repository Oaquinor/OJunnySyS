const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5375',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }

 const route='/app/restaurant';


 const cash=async()=>{
 const c=await login('e2e-admin','/app/cash');
 const text=await c.locator('article').filter({hasText:'EFECTIVO ESPERADO'}).locator('strong').first().innerText();
 await c.close();console.log('Cash',text);return Math.round(Number(text.replace(/[^0-9.]/g,''))*100)
 };
 const initialCash=await cash();
 const a=await login('cashier',route);
 const row=p=>p.locator('article').filter({hasText:'Mesa 75'});
 const button=(p,name)=>p.getByRole('button',{name,exact:true});
 const add=async(p,sku,station)=>{
  const select=p.locator('select').filter({hasText:'Selecciona un producto'});
  await select.selectOption(await select.locator('option').filter({hasText:sku}).getAttribute('value'));
  await p.getByLabel(/^Estación/).selectOption(station);
  await button(p,'Agregar producto').click();
  await p.getByText('Quitar',{exact:true}).first().waitFor()
 };
 const shot=async(p,n)=>{
  await p.screenshot({path:dir+'/'+n+'.png',fullPage:true});
  assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 };
 await a.getByText('Nueva comanda').waitFor();
 if(!await row(a).count()){
  await a.getByLabel('Mesa',{exact:true}).fill('75');
  await add(a,'CAF-001','Kitchen');await add(a,'CAF-002','Bar');
  await button(a,'Enviar comanda').click();await row(a).waitFor();
 }
 for(const n of ['Cocina','Barra']){
  const ready=button(a,'Marcar lista · '+n);
  if(await ready.count()){await ready.click();await ready.waitFor({state:'hidden'})}
 }
 await button(a,'Cobrar mesa').waitFor();
 const b2=await login('e2e-admin',route);
 await b2.setViewportSize({width:390,height:844});
 const other=await login('segunda',route);
 await other.getByText('Nueva comanda').waitFor();assert.equal(await row(other).count(),0);
 const reader=await login('reader5371',route);assert.equal(new URL(reader.url()).pathname,'/account/denied');
 await reader.close();await other.close();const stalePay=await login('cashier',route);
 await stalePay.getByLabel('Efectivo recibido').fill('1500');
 const both=[a,b2];
 await Promise.all(both.map(async p=>{
  await button(p,'Agregar consumos').click();
  await p.getByText('Agregar a mesa 75').waitFor();
  await add(p,'CAF-001','Kitchen')
 }));
 await Promise.all(both.map(p=>button(p,'Enviar consumos nuevos').click()));
 await Promise.all(both.map(p=>p.getByText(/Otra sesión modificó|Nueva comanda/).first().waitFor()));
 const losers=await Promise.all(both.map(p=>p.getByText(/Otra sesión modificó/).count()));
 assert.equal(losers[0]+losers[1],1);
 await shot(both[losers.indexOf(1)],'conflict');
 await button(stalePay,'Cobrar mesa').click();
 await stalePay.getByText(/Otra sesión modificó/).waitFor();
 console.log('Concurrent update and stale payment rejected');
 for(const p of both){
  await p.reload();await row(p).waitFor();await p.waitForTimeout(1300);
  assert.equal(await row(p).getByText('Listo',{exact:true}).count(),2);
  assert.equal(await row(p).getByText('Pendiente',{exact:true}).count(),1);
  assert.equal(await button(p,'Marcar lista · Barra').count(),0);
  assert.equal(await button(p,'Cobrar mesa').count(),0);
  assert.match(await row(p).innerText(),/1,398\.30/);
  await shot(p,p===a?'desktop':'mobile')
 }
 console.log(await row(a).innerText());
 await button(b2,'Marcar lista · Cocina').click();
 await b2.getByLabel('Efectivo recibido').fill('1500');
 await b2.getByText(/101\.70/).waitFor();
 await button(b2,'Cobrar mesa').dblclick();
 await b2.getByText(/Abrir recibo/).click();await b2.waitForURL('**/app/receipts/*');await b2.waitForTimeout(1500);
 await shot(b2,'receipt');assert.match(await b2.locator('body').innerText(),/1,398\.30/);
 await a.reload();await a.getByText('Todas las mesas están libres.').waitFor();
 assert.equal(await cash()-initialCash,139830);console.log('PASS')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
