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

 const stale=await login('e2e-admin',route);
 await panel(stale).waitFor();
 const old=await expand(stale,'QA79 Turno');
 await old.getByText('Editar asignación').click();
 await old.getByLabel(/^Nueva fecha objetivo/).fill('2030-04-19');
 const filter=qa.getByLabel('Solo vencidas');
 await filter.check();await qa.getByText(/1 de 3 solicitudes/).waitFor();
 assert.equal(await row(a,'QA79 Reserva').count(),0);
 assert.equal(await row(a,'QA79 Supervisión').count(),0);
 const current=await expand(a,'QA79 Turno');
 await current.getByText('Editar asignación').press('Enter');
 await current.getByLabel(/^Nuevo responsable/).selectOption({label:'QA Manager'});
 await current.getByLabel(/^Nueva fecha objetivo/).fill('2030-04-20');
 await shot(a,'desktop');
 await a.setViewportSize({width:390,height:844});await shot(a,'mobile');
 await current.getByText('Guardar asignación').click();
 await qa.getByText('Asignación guardada.').waitFor();
 await qa.getByText(/0 de 3 solicitudes/).waitFor();
 await old.getByText('Guardar asignación').click();
 await panel(stale).getByText(/asignación cambió/).waitFor();
 await a.reload();await qa.waitFor();await a.waitForTimeout(1500);
 await row(a,'QA79 Turno').locator('summary').filter({hasText:/QA Manager.*20.04.2030/}).waitFor();
 await row(a,'QA79 Reserva').locator('summary').filter({hasText:'Sin fecha'}).waitFor();
 const approved=await expand(a,'QA79 Supervisión');
 assert.equal(await approved.getByText('Editar asignación').count(),0);
 await qa.getByLabel(/^Filtrar por responsable/).selectOption({label:'QA Manager'});
 await qa.getByText(/1 de 3 solicitudes/).waitFor();
 await shot(a,'filtered');
 console.log('PASS assignment, overdue, permissions, stale, reload')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
