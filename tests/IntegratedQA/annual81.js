const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5381',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const route='/app/accounting/annual-close';
 const a=await login('e2e-admin',route);
 const shot=async(p,n)=>{
 await p.screenshot({path:dir+'/'+n+'.png',fullPage:true});
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 };
 const select=p=>p.getByLabel(/^Cuenta de resultados acumulados/);
 await a.getByText('Conciliación con el mayor').waitFor();

 const choice=select(a);
 assert.equal(await choice.locator('option').filter({hasText:'Capital'}).count(),0);
 await choice.focus();await choice.press('Space');await a.keyboard.press('ArrowDown');await a.keyboard.press('Enter');await a.waitForTimeout(500);assert(await choice.inputValue());
 await a.getByText(/Diferencia del asiento.*0\.00/).waitFor();
 const body=await a.locator('body').innerText();
 console.log(body.slice(-1000));
 for(const value of ['13,883.13','11,370.08','2,513.05','35,180.70','5,901.67','266.66','5,201.75','10 meses abiertos','Traslado a patrimonio'])assert(body.includes(value),value);
 assert.match(body,/Total cargos.*13,883\.13/);
 assert.match(body,/Total abonos.*13,883\.13/);
 await shot(a,'annual1366');
 await a.setViewportSize({width:390,height:844});
 await shot(a,'annual390');
 await a.getByLabel(/^Ejercicio/).selectOption('2025');
 await a.getByText(/Sin líneas/).waitFor();
 await a.getByText(/12 meses abiertos/).waitFor();
 await a.getByLabel(/^Ejercicio/).selectOption('2026');
 await a.getByText(/10 meses abiertos/).waitFor();
 await a.getByRole('button',{name:'Actualizar vista previa'}).click();
 await a.getByText(/Selecciona la cuenta de resultados/).waitFor();
 const other=await login('segunda',route);
 await other.getByText(/Sin líneas/).waitFor();
 assert.equal(await select(other).locator('option').count(),1);
 assert.match(await other.locator('body').innerText(),/Mayor.*1\.25/is);
 await shot(other,'second');
 const denied=await login('cashier',route);
 assert.equal(new URL(denied.url()).pathname,'/account/denied');
 console.log('PASS annual')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
