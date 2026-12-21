const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5379',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }


 const route='/app/hr/recruitment';
 const panel=p=>p.locator('section[aria-label="Solicitudes de personal"]');
 const row=(p,title)=>panel(p).locator('details').filter({has:p.locator('summary').filter({hasText:title})});
 async function expand(p,title){
 const r=row(p,title);if(!await r.evaluate(e=>e.open))await r.locator('summary').click();return r
 }
 async function shot(p,n){
 await p.screenshot({path:dir+'/'+n+'.png',fullPage:true});
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 }
 const a=await login('e2e-admin',route);
 const qa=panel(a);
 await qa.waitFor();

 async function create(p,title,owner,date=''){
 const f=panel(p),newBtn=f.getByText('Nueva solicitud',{exact:true});
 if(await row(p,title).count())return;
 if(!await f.getByLabel('Posición solicitada').isVisible())await newBtn.click();
 const select=f.getByLabel(/^Responsable de selección/);
 const options=await select.locator('option').allTextContents();console.log(title,options);
 await select.selectOption({label:owner});
 await f.getByLabel(/^Fecha objetivo/).fill(date);
 await f.getByLabel('Justificación de personal').fill('Vacante sintética de validación');
 await f.getByLabel('Posición solicitada').fill(title);
 await f.getByText('Solicitar aprobación',{exact:true}).click();
 await row(p,title).waitFor()
 }
 await create(a,'QA79 Turno','E2E Administrator','2030-03-05');
 await create(a,'QA79 Reserva','E2E Administrator');
 await create(a,'QA79 Supervisión','E2E Administrator','2030-03-05');
 const r=await expand(a,'QA79 Supervisión');
 if(await r.getByText('Aprobar y abrir vacante').count()){
 await r.getByLabel('Motivo de la decisión').fill('Autorización ficticia QA79');
 await r.getByText('Aprobar y abrir vacante').click()
 }
 await r.getByText('Ver expediente de vacante').press('Enter');
 await a.waitForFunction(()=>document.activeElement.textContent.trim()==='QA79 Supervisión');
 const other=await login('segunda',route);
 await create(other,'QA79 Segunda','QA Manager','2030-04-01');
 assert.equal(await row(other,'QA79 Turno').count(),0);
 assert.equal(await row(a,'QA79 Segunda').count(),0);
 assert.equal(await panel(other).getByLabel(/^Responsable de selección/).locator('option').filter({hasText:'E2E Administrator'}).count(),0);
 const managerRow=await expand(other,'QA79 Segunda');
 assert.equal(await managerRow.getByText('Aprobar y abrir vacante').count(),0);
 const cashier=await login('cashier',route);
 assert.equal(new URL(cashier.url()).pathname,'/account/denied');
 console.log('PASS setup and access')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
