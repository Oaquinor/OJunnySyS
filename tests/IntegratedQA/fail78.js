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

 const a=await login('cashier',route);
 const row=p=>p.locator('article').filter({hasText:'Mesa 82'});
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
  await a.getByLabel('Mesa',{exact:true}).fill('82');await a.getByLabel('Cantidad',{exact:true}).fill('7');
  await add(a,'CAF-003','Kitchen');
  await button(a,'Enviar comanda').click();await row(a).waitFor();
 }
 for(const n of ['Cocina','Barra']){
  const ready=button(row(a),'Marcar lista · '+n);
  if(await ready.count()){await ready.click();await ready.waitFor({state:'hidden'})}
 }
 await button(row(a),'Cobrar mesa').waitFor();

 await row(a).getByLabel('Efectivo recibido').fill('16000');
 await button(row(a),'Cobrar mesa').click();
 await a.getByRole('alert').filter({hasText:/insuficientes/}).waitFor();
 await shot(a,'rollback');await a.reload();await row(a).waitFor();
 console.log('PASS insufficient')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
