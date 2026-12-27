const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5391',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const repeat=process.env.SECOND_PASS==='1';
 const sku=repeat?'CAF-002':'CAF-001', level=repeat?'4.375':'6.375';
 const route='/app/purchase-requests';
 const btn=(p,name)=>p.getByRole('button',{name,exact:true});
 const section=p=>p.locator('[aria-labelledby="replenishment-heading"]');
 const input=p=>p.getByLabel('Mínimo en unidad base');
 const pick=async p=>{
   await p.getByText('Configurar mínimo por producto').click();
   const sel=section(p).locator('details select');
   const opt=sel.locator('option').filter({hasText:p===a?sku:'CAF-001'});
   await sel.selectOption(await opt.getAttribute('value'));
   await input(p).waitFor();
 };
 const shot=async p=>{
   await p.screenshot({path:dir+(repeat?'/final':'/minimum')+p.viewportSize().width+'.png',fullPage:true});
   assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
 };
 const save=async(p,val)=>{
   await input(p).fill(val);
   await btn(p,'Guardar mínimo').click();
   await section(p).getByText('Mínimo propio: '+val,{exact:true}).waitFor();
 };
 const suggestion=p=>section(p).locator('small').filter({hasText:(p===a?sku:'CAF-001')+' · Saldo'});
 const denied=await login('cashier',route);
 assert.equal(new URL(denied.url()).pathname,'/account/denied');
 const a=await login('e2e-admin',route);
 await pick(a);
 await input(a).fill('1.23456');
 await btn(a,'Guardar mínimo').click();
 await section(a).getByRole('alert').waitFor();
 await save(a,level);
 await suggestion(a).waitFor();
 assert.match(await suggestion(a).innerText(),repeat?/2\.75 .*1\.625 .*Sugerido 2/:/5\.25 .*1\.125 .*Sugerido 2/);
 await shot(a);
 console.log('principal, decimal, 1366 ok');
 const wh=a.locator('form select').filter({has:a.locator('option').filter({hasText:'Destino C11'})}).first();
 const main=await wh.inputValue();
 await wh.selectOption({label:'Destino C11'});
 await section(a).getByText(/Sin configurar/).waitFor();
 await save(a,'0');
 await section(a).getByText(/QA-C11-45 · Saldo/).waitFor();
 assert.equal(await suggestion(a).count(),0);
 await btn(a,'Usar general').click();
 await suggestion(a).waitFor();
 assert.match(await suggestion(a).innerText(),/Sugerido 5/);
 await save(a,'0');
 await wh.selectOption(main);
 await section(a).getByText('Mínimo propio: '+level).waitFor();
 console.log('zero, reset and warehouse separation ok');
 const m=await login('segunda',route);
 await m.setViewportSize({width:390,height:844});
 await pick(m);
 await section(m).getByText(repeat?/Mínimo propio: 9\.8125/:/Sin configurar/).waitFor();
 if(repeat) await save(m,'0');
 await save(m,'9.8125');
 await suggestion(m).waitFor();
 assert.match(await suggestion(m).innerText(),/0.8125 .*Sugerido 1/);
 await shot(m);
 console.log('tenant B 390 ok');
 await a.reload();await a.waitForTimeout(1600);await pick(a);
 await section(a).getByText('Mínimo propio: '+level).waitFor();
 await btn(a,'Calcular reposición').click();
 await suggestion(a).locator('../..').getByRole('button').click();
 const marker='Mínimo QA '+Date.now();
 await a.getByLabel(/Justificación/).fill(marker);
 await btn(a,'Guardar borrador').click();
 await a.getByText(/Borrador de solicitud guardado/).waitFor();
 const row=a.getByRole('row').filter({hasText:marker});
 await row.waitFor();
 assert.match(await row.innerText(),/× 2/);
 await btn(a,'Calcular reposición').click();
 await section(a).getByText(/QA-C11-45 · Saldo/).waitFor();
 assert.equal(await suggestion(a).count(),0);
 console.log('draft and suppression ok');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})