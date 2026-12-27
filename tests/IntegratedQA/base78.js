const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5378',viewport:{width:1366,height:820},reducedMotion:'reduce'});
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
 const row=p=>p.locator('article').filter({hasText:'Mesa 78'});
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
  await a.getByLabel('Mesa',{exact:true}).fill('78');
  await add(a,'CAF-003','Kitchen');await add(a,'CAF-002','Bar');
  await button(a,'Enviar comanda').click();await row(a).waitFor();
 }
 for(const n of ['Cocina','Barra']){
  const ready=button(row(a),'Marcar lista · '+n);
  if(await ready.count()){await ready.click();await ready.waitFor({state:'hidden'})}
 }
 await button(row(a),'Cobrar mesa').waitFor();
 const b2=await login('e2e-admin',route);
 await b2.setViewportSize({width:390,height:844});

 const other=await login('segunda',route);
 await other.getByText('Nueva comanda').waitFor();
 if(!await row(other).count()){
  await other.getByLabel('Mesa',{exact:true}).fill('78');
  await other.getByLabel('Cantidad',{exact:true}).fill('2');
  await add(other,'CAF-001','Kitchen');
  await button(other,'Enviar comanda').click();await row(other).waitFor()
 }
 assert.match(await row(other).innerText(),/2 × Café segunda QA/);await other.close();
 const pages=[a,b2];
 for(const p of pages){
  await p.getByLabel('Dividir por artículos').check();
  await button(p,'Cobrar selección').waitFor();
  assert(await button(p,'Cobrar selección').isDisabled());
  await p.getByRole('checkbox',{name:/Caja degustación/}).check();
  await p.getByText(/Este recibo.*1,593\.00/).waitFor();
  await p.getByText(/Saldo de la mesa.*265\.50/).waitFor();
  await p.getByLabel('Efectivo recibido').fill('1600');
  await p.getByText(/7\.00/).waitFor();
  await shot(p,p===a?'selection1366':'selection390')
 }
 await Promise.all(pages.map(p=>button(p,'Cobrar selección').click()));
 await Promise.all(pages.map(p=>p.getByText(/Otra sesión modificó|Venta registrada/).first().waitFor()));
 const losers=await Promise.all(pages.map(p=>p.getByText(/Otra sesión modificó/).count()));
 assert.equal(losers[0]+losers[1],1);
 await shot(pages[losers.indexOf(1)],'conflict');
 await a.reload();await row(a).waitFor();
 await row(a).getByText(/Cobrado.*1,593\.00/).waitFor();
 assert.equal(await a.getByLabel('Dividir por artículos').count(),0);
 assert.equal(await button(a,'Marcar lista · Barra').count(),0);
 assert.match(await row(a).innerText(),/265\.50/);
 await shot(a,'partial');
 await a.getByText(/Ver recibo/).click();await a.waitForURL('**/app/receipts/*');
 await a.waitForTimeout(1200);await shot(a,'receipt1');
 const body=await a.locator('body').innerText();assert.match(body,/1,593\.00/);assert.doesNotMatch(body,/Cold brew/);
 assert.equal(await cash()-initialCash,159300);
 console.log('PASS 1',a.url())
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
