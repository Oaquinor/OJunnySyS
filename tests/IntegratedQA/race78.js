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



 const context=await b.newContext({baseURL:'http://127.0.0.1:5378',viewport:{width:1366,height:844},reducedMotion:'reduce'});
 const a=await context.newPage();
 await a.goto('/account/login?returnUrl='+encodeURIComponent(route));
 await a.locator('input[type=email]').fill('cashier@ojunny.test');
 await a.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await a.getByRole('button',{name:/Iniciar sesi/}).click();
 await a.waitForURL('**/app/restaurant');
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

 const tab=await context.newPage();await tab.setViewportSize({width:390,height:844});
 const pages=[a,tab];
 const row=(p,id)=>p.locator('article').filter({hasText:'Mesa '+id});
 for(const [i,p] of pages.entries()){
  await p.goto(route);await p.waitForTimeout(1500);
  const id=83+i,r=row(p,id);
  if(!await r.count()){
   await p.getByLabel('Mesa',{exact:true}).fill(String(id));
   await p.getByLabel('Cantidad',{exact:true}).fill('3');
   await add(p,'CAF-003','Kitchen');await button(p,'Enviar comanda').click();await r.waitFor()
  }
  if(await button(r,'Marcar lista · Cocina').count())await button(r,'Marcar lista · Cocina').click();
  await r.getByLabel('Efectivo recibido').fill('5000');
  await r.getByText(/221\.00/).waitFor()
 }
 await Promise.all(pages.map((p,i)=>button(row(p,83+i),'Cobrar mesa').click()));
 for(const p of pages)await p.getByText(/Venta registrada|Existencias insuficientes/).first().waitFor();
 const failed=await Promise.all(pages.map(p=>p.getByText(/Existencias insuficientes/).count()));
 assert.equal(failed[0]+failed[1],1);
 await shot(pages[failed.indexOf(1)],'shortage');
 await a.reload();await a.waitForTimeout(1800);
 assert.equal(await row(a,83+failed.indexOf(1)).count(),1);
 assert.equal(await row(a,83+failed.indexOf(0)).count(),0);
 console.log('PASS stock race, open',83+failed.indexOf(1))
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
