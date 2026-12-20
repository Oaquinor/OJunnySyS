const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5371',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }

 const path='/app/receivables',aging='/api/v1/reports/receivables-aging?asOf=2026-12-20';
 const who='reader5371', peer='peer5371', ref='V-MAIN-000012',url='/app/reports/customer-statement';
 const admin=await login('e2e-admin','/app/users');
 const button=(p,n)=>p.getByRole('button',{name:n,exact:true});
 async function set(name,from,to,width){
  await admin.setViewportSize({width,height:820});
  await button(admin.getByRole('row').filter({hasText:name+'@ojunny.test'}),'Permisos individuales').press('Enter');
  const type=admin.getByLabel('Permiso de lectura');await type.waitFor();await admin.waitForTimeout(400);
  await admin.keyboard.press("Shift+Tab");assert(await type.evaluate(e=>e===document.activeElement));
  await type.selectOption('receivables.view');
  const select=admin.getByLabel('Consultar cartera');await select.waitFor();
  assert.equal(await select.inputValue(),from);await select.selectOption(to);await admin.waitForTimeout(400);
  assert(await admin.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  await admin.screenshot({path:dir+'/'+name+to+'.png'});
  await button(admin,'Guardar permiso').press('Enter');await type.waitFor({state:'hidden'});
  await admin.getByText(/Permiso de lectura actualizado/).waitFor();await admin.reload();await admin.waitForTimeout(1700);
  console.log(name,to)
 }
 async function status(p,u){return (await p.request.get(u,{maxRedirects:0})).status()}
 async function denied(name){
  const q=await login(name,path);assert.equal(new URL(q.url()).pathname,'/account/denied');
  assert.equal(await status(q,aging),403);return q
 }
 await denied(who);const other=await denied(peer);
 await set(who,'Inherit','Grant',390);
 const p=await login(who,path);
 const invoice=p.getByRole('row').filter({hasText:ref});await invoice.waitFor();
 assert.equal(await status(p,aging),200);
 for(const text of ['Abonar','Revertir cobro'])assert.equal(await button(p,text).count(),0);
 assert.equal(await p.getByRole('region',{name:'Historial de cobros'}).count(),0);
 await p.screenshot({path:dir+'/aging.png'});
 const wait=p.waitForEvent('popup');await invoice.getByText('Estado de cuenta').press('Enter');
 const s=await wait;s.setDefaultTimeout(15000);await s.setViewportSize({width:390,height:820});
 await s.getByText(/Reversión RC-MAIN-000003/).first().waitFor();
 await s.waitForTimeout(1700);
 assert.equal(await s.getByText(/Ver ficha/).count(),0);
 assert.equal(await s.getByRole('link',{name:/Ver asiento/}).count(),0);
 const csv=await s.getByRole('link',{name:/Descargar CSV/}).getAttribute('href');
 const statement=new URL(s.url()).pathname+new URL(s.url()).search;
 const json=csv.replace('statement.csv','statement');
 for(const u of [csv,json]){assert.equal(await status(s,u),200);assert.equal(await status(other,u),403)}
 const dl=s.waitForEvent('download');await s.getByRole('link',{name:/Descargar CSV/}).click();
 await (await dl).saveAs(dir+'/allowed.csv');await s.screenshot({path:dir+'/statement.png',fullPage:true});
 const second=await login('segunda',path);
 assert.equal(await status(second,aging),200);
 assert(!(await second.locator('body').innerText()).includes(ref));
 const cross=await second.request.get(csv);assert(!cross.ok());console.log('foreign customer CSV',cross.status());
 await set(who,'Grant','Deny',1366);
 for(const u of [csv,json,aging])assert([401,403].includes(await status(p,u)));
 await s.goto(statement);await s.waitForURL(/account\/(denied|login)/);
 await denied(who);assert.equal(await status(second,aging),200);
 await set(who,'Deny','Inherit',1366);await denied(who);
 await set('manager5370','Inherit','Deny',390);const mgr=await denied('manager5370');assert.equal(await status(mgr,csv),403);
 await set('manager5370','Deny','Inherit',1366);
 const restored=await login('manager5370',path);assert.equal(await status(restored,aging),200);
 console.log('OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
