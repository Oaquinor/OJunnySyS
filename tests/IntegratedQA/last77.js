const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5377',viewport:{width:1366,height:820},reducedMotion:'reduce'});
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
 const row=p=>p.locator('article').filter({hasText:'Mesa 80'});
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

 await a.setViewportSize({width:390,height:844});
 const previous=await row(a).getByText(/Cobrado.*566\.40/).getAttribute('href');
 await a.getByLabel('Efectivo recibido').fill('300');
 await a.getByText(/34\.50/).waitFor();await shot(a,'remaining');
 await button(a,'Cobrar mesa').dblclick();
 await a.getByText(/Abrir recibo/).click();await a.waitForURL('**/app/receipts/*');
 assert.notEqual(new URL(a.url()).pathname,previous);
 await a.waitForTimeout(1500);await shot(a,'receipt2');
 const body=await a.locator('body').innerText();assert.match(body,/265\.50/);assert.doesNotMatch(body,/Café de origen/);
 await a.goto(route);await a.getByText('Nueva comanda').waitFor();assert.equal(await row(a).count(),0);assert.equal(await a.getByText('Pendiente',{exact:true}).count(),1);
 const other=await login('segunda',route);assert.match(await other.locator('article').filter({hasText:'Mesa 77'}).innerText(),/2 × Café segunda QA/);
 assert.equal(await cash()-initialCash,26550);
 console.log('PASS 2')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
