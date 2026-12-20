const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path,width=1366){
  const p=await b.newPage({baseURL:'http://127.0.0.1:5368',viewport:{width,height:820},reducedMotion:'reduce'});
  p.setDefaultTimeout(16000);
  await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
  await p.locator('input[type=email]').fill(email+'@ojunny.test');
  await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
  await p.getByRole('button',{name:/Iniciar sesi/}).click();
  await p.waitForURL('**'+path);await p.waitForTimeout(1700);return p
 }
 const users='/app/users',pos='/app/pos',fields='/app/settings/custom-fields';
 const p=await login('e2e-admin',users);
 const member=p.getByRole('row').filter({hasText:'cashier@ojunny.test'});
 const button=(root,name)=>root.getByRole('button',{name,exact:true});
 assert.equal(await p.getByRole('row').filter({hasText:'segunda@ojunny.test'}).count(),0);
 assert.equal(await button(p.getByRole('row').filter({hasText:'e2e-admin@ojunny.test'}),'Cerrar sesiones').count(),0);
 const s=await login('segunda',fields,390);
 const c=await login('cashier',pos);
 const m=await login('cashier',pos,390);
 await c.goto(users);await c.waitForURL(/denied/);await c.goto(pos);await c.waitForTimeout(1400);
 await button(member,'Cerrar sesiones').press('Enter');
 await button(member,'Cancelar').press('Escape');
 await button(member,'Cerrar sesiones').waitFor();
 for(const width of [1366,390]){
  await p.setViewportSize({width,height:820});
  await button(member,'Cerrar sesiones').press('Enter');
  await button(member,'Confirmar cierre').waitFor();
  await button(member,'Confirmar cierre').scrollIntoViewIfNeeded();
  assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  await p.screenshot({path:dir+'/confirm'+width+'.png'});
  if(width===1366)await button(member,'Cancelar').click();
 }
 await button(member,'Confirmar cierre').press('Enter');
 await p.getByRole('status').filter({hasText:'Sesiones revocadas'}).waitFor();
 console.log('revoked');
 const end=Date.now()+68000;
 await p.reload();await member.waitFor();await button(member,'Desactivar').waitFor();
 await p.goto(fields);await p.waitForTimeout(1600);
 const name='Referencia QA 5368',attr=p.locator('article').filter({hasText:name});
 if(!await attr.count()){
  await p.getByLabel('Nombre del campo').fill(name);
  await button(p,'Crear atributo').click();await attr.waitFor()
 }
 await p.reload();await attr.waitFor();await p.waitForTimeout(1400);
 await button(attr,'Desactivar').click();await button(attr,'Reactivar').waitFor();
 await button(attr,'Reactivar').click();await button(attr,'Desactivar').waitFor();
 await s.reload();await s.getByLabel('Nombre del campo').waitFor();
 assert.equal(await s.locator('article').filter({hasText:name}).count(),0);
 console.log('fields OK');
 await p.waitForTimeout(Math.max(0,end-Date.now()));
 for(const client of [c,m]){
  await client.goto(pos);await client.waitForURL(/account\/login/);
 }
 await s.reload();await s.getByLabel('Nombre del campo').waitFor();
 const fresh=await login('cashier',pos);await fresh.goto(fields);await fresh.waitForURL(/denied/);
 console.log('sessions invalidated, other company active, new login OK');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
