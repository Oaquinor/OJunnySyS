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

 if(!await select(a).locator('option').filter({hasText:'Resultados acumulados'}).count()){
 await a.getByText(/Falta una cuenta activa/).waitFor();
 await shot(a,'missing');
 await a.getByText('Consultar catálogo de cuentas').click();
 const f=a.locator('#catalogo');
 await f.getByLabel('Código',{exact:true}).fill('3201');
 await f.getByLabel('Nombre',{exact:true}).fill('Resultados acumulados');
 await f.getByLabel(/^Tipo/).selectOption('Equity');
 await f.getByRole('button',{name:'Agregar cuenta'}).click();
 await f.locator('tbody').getByText('Resultados acumulados',{exact:true}).waitFor()
 }
 console.log('PASS catalog')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
