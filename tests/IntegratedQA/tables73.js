const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5373',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }

 const route='/app/restaurant';

 const row=p=>p.locator('article').filter({hasText:'Mesa 73'});
 async function open(p,qty){
 const btn=name=>p.getByRole('button',{name,exact:true});


 const add=async (sku,station)=>{
  const select=p.locator('select').filter({hasText:'Selecciona un producto'});
  const value=await select.locator('option').filter({hasText:sku}).getAttribute('value');
  await select.selectOption(value);
  await p.getByLabel(/^Estación/).selectOption(station);
  await btn('Agregar producto').click();
  await p.getByText('Quitar',{exact:true}).first().waitFor()
 };

 await p.getByText('Nueva comanda').waitFor();
 if(!await row(p).count()){
 await p.getByLabel('Mesa',{exact:true}).fill('73');
 await p.getByLabel('Cantidad',{exact:true}).fill(qty);
 await add('CAF-001','Kitchen');
 await btn('Enviar comanda').click();
 await row(p).waitFor();
 }
 }
 const a=await login('cashier',route);
 console.log('cashier',a.url(),(await a.locator('body').innerText()).slice(-200));
 await open(a,'1');
 const other=await login('segunda',route);
 await other.setViewportSize({width:390,height:844});
 await open(other,'2');
 await a.reload();
 assert.match(await row(a).innerText(),/1 × Café de origen/);
 assert.match(await row(other).innerText(),/2 × Café segunda QA/);
 assert.equal(await row(a).count(),1);assert.equal(await row(other).count(),1);
 const denied=await login('reader5371',route);
 assert.equal(new URL(denied.url()).pathname,'/account/denied');
 for(const [p,n] of [[a,'cashier'],[other,'other']]){
 await p.screenshot({path:dir+'/'+n+'.png',fullPage:true});
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 }
 console.log('PASS two companies, same table, cashier and denied reader')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
