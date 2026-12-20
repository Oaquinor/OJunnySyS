const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF,mode=process.argv[2];
(async()=>{
const b=await chromium.launch();
try{
async function login(email,port,path){
 const p=await b.newPage({baseURL:'http://127.0.0.1:'+port,viewport:{width:mode==='reopen'?390:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(16000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 console.log(email,new URL(p.url()).pathname);await p.waitForURL(email==='cashier'?/denied/i:'**'+path);await p.waitForTimeout(1700);return p
}
const periods='/app/accounting/periods',admin='e2e-admin';
async function calendar(email){
 const p=await login(email,email==='segunda'?5366:5365,periods);
 await p.getByLabel(/Año contable/).selectOption('2026');
 const dec=p.locator('article').filter({hasText:/diciembre/i});await dec.waitFor();return [p,dec]
}
if(mode==='close'||mode==='reopen'){
 const [p,dec]=await calendar(admin),closing=mode==='close';
 const btn=dec.getByRole('button',{name:closing?'Cerrar mes':'Reabrir mes'});
 await btn.press('Enter');await p.getByRole('alert').filter({hasText:/motivo/i}).waitFor();
 await p.getByLabel(/Motivo requerido/).fill(closing?'Cierre mensual de prueba QA5365':'Revisión documentada QA5365');
 await btn.press('Enter');await dec.getByRole('button',{name:closing?'Reabrir mes':'Cerrar mes'}).waitFor();
 if(!closing)await dec.getByText(/Revisión documentada QA5365/).waitFor();
 await dec.screenshot({path:dir+'/'+mode+'.png'});assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
 console.log(mode,'OK')
}
if(mode==='roles'){
 const c=await login('cashier',5365,periods);assert.equal(await c.locator('article').count(),0);
 const [s,dec]=await calendar('segunda');await dec.getByText('Abierto',{exact:true}).waitFor();console.log('roles and company OK')
}
if(mode==='blocked'){
 const p=await login(admin,5366,'/app/receivables');
 const row=p.getByRole('row').filter({hasText:'V-MAIN-000012'});
 await row.getByLabel('Medio de cobro').selectOption({label:'Efectivo'});await row.getByRole('button',{name:'Abonar'}).click();
 await p.getByText(/diciembre 2026 está cerrado/i).first().waitFor();await p.screenshot({path:dir+'/blocked-payment.png'});console.log('payment OK');
 await p.goto('/app/pos');await p.waitForTimeout(1900);
 await p.getByRole('button',{name:/Cinta QA45/}).first().click();
 await p.locator('#pos-customer-selection').selectOption({label:'Carlos Méndez'});
 await p.locator('#sale-mode').selectOption('True');await p.getByLabel('Vencimiento').fill('2027-01-15');
 await p.locator('#pos-checkout').click();
 await p.getByText(/diciembre 2026 está cerrado/i).first().waitFor();await p.screenshot({path:dir+'/blocked-pos.png'});console.log('pos OK');
}
if(['other','tenant','adjust'].includes(mode)){
 const p=await login(mode==='tenant'?'segunda':admin,5366,'/app/accounting');
 const f=p.locator('#asiento');
 await f.locator('input[type=date]').fill(mode==='other'?'2026-11-28':'2026-12-18');
 await f.getByLabel('Descripción').fill('QA5365 '+mode+' ajuste sintético');
 for(const i of [0,1]){
 const row=f.locator('tbody tr').nth(i);
 await row.locator('select').selectOption({index:i+1});
 await row.locator('td').nth(i+2).locator('input').fill('1.25');
 }
 await f.getByText('Publicar asiento').click();
 await p.getByText(/quedó publicado y balanceado/).waitFor();console.log(mode,'OK')
}
if(mode==='balance'){
 const p=await login(admin,5366,periods);await p.setViewportSize({width:390,height:820});
 await p.getByText(/Revisión documentada QA5365/).waitFor();
 await p.goto('/app/accounting#balance');await p.waitForTimeout(1600);
 const section=p.locator('#balance');console.log((await section.innerText()).slice(-230));
 await section.screenshot({path:dir+'/balance.png'});
}
}finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
