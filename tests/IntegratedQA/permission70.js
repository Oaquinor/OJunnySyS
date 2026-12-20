const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5370',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }
 const api=async p=>(await p.request.get('/api/v1/audit-log/?pageSize=10',{maxRedirects:0})).status();
 const admin=await login('e2e-admin','/app/users');
 const row=name=>admin.getByRole('row').filter({hasText:name+'@ojunny.test'});
 const button=(r,n)=>r.getByRole('button',{name:n,exact:true});
 assert.equal(await button(row('e2e-admin'),'Permisos individuales').count(),0);
 assert.equal(await row('segunda').count(),0);
 async function set(name,from,to,width){
  await admin.setViewportSize({width,height:820});
  await button(row(name),'Permisos individuales').press('Enter');
  const select=admin.getByLabel('Consultar auditoría',{exact:false});
  await select.waitFor();await admin.waitForTimeout(400);
  assert.equal(await select.inputValue(),from);assert(await select.evaluate(e=>e===document.activeElement));
  await select.selectOption(to);
  assert(await admin.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  await admin.screenshot({path:dir+'/'+name+to+'.png'});
  await button(admin,'Guardar permiso').press('Enter');
  await select.waitFor({state:'hidden'});await admin.getByText(/Permiso de auditoría actualizado/).waitFor();
  await admin.reload();await admin.waitForTimeout(1600);console.log(name,to)
 }
 async function check(name,allowed){
 const p=await login(name);assert.equal(new URL(p.url()).pathname,allowed?'/app/audit':'/account/denied');
 assert.equal(await api(p),allowed?200:403);
 if(allowed)await p.getByText('Cambios registrados',{exact:true}).waitFor();
 console.log(name,allowed);return p
 }
 await check('cashier',false);await check('peer5370',false);
 await set('peer5370','Inherit','Grant',390);
 const peer=await check('peer5370',true);await check('cashier',false);
 await peer.goto('/app/users');await peer.waitForURL(/denied/);
 await set('peer5370','Grant','Inherit',1366);
 assert([401,403].includes(await api(peer)));await check('peer5370',false);
 const manager=await check('manager5370',true);
 await set('manager5370','Inherit','Deny',1366);
 assert([401,403].includes(await api(manager)));
 await check('manager5370',false);await check('segunda',true);
 await set('manager5370','Deny','Inherit',390);
 await check('manager5370',true);console.log('OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
