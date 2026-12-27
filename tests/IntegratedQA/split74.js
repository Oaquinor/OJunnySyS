const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5374',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }

 const route='/app/restaurant';

 const row=p=>p.locator('article').filter({hasText:'Mesa 73'});

 const admin=await login('e2e-admin','/app/cash');
 async function balance(stage){
  await admin.reload();await admin.waitForTimeout(1500);
  const cash=await admin.locator('article').filter({hasText:'EFECTIVO ESPERADO'}).locator('strong').first().innerText();
  console.log(stage,cash);await admin.screenshot({path:dir+'/'+stage+'.png',fullPage:true});
  return Math.round(Number(cash.replace(/[^0-9.]/g,''))*100)
 }
 const before=await balance('before');
 const p=await login('cashier',route);
 const ticket=row(p);
 const button=name=>ticket.getByRole('button',{name,exact:true});
 if(await button('Marcar lista · Cocina').count())await button('Marcar lista · Cocina').click();
 const select=ticket.getByLabel(/^Forma de cobro/);
 await select.selectOption({label:'Efectivo + Otro'});
 const amount=ticket.getByLabel('Importe del segundo medio');
 const pay=button('Cobrar mesa');
 await amount.fill('566.40');await ticket.getByRole('alert').waitFor();assert(await pay.isDisabled());
 await amount.fill('166.15');await ticket.getByText(/400\.25/).waitFor();
 await ticket.getByLabel('Referencia del pago').fill('QA-73');
 await ticket.getByLabel('Efectivo recibido').fill('500');
 await ticket.getByText(/99\.75/).waitFor();
 for(const width of [1366,390]){
 await p.setViewportSize({width,height:844});
 await p.screenshot({path:dir+'/split'+width+'.png',fullPage:true});
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 }
 console.log(await ticket.innerText());
 await pay.dblclick();
 const link=p.getByText(/Venta registrada · Abrir recibo/);
 await Promise.race([link.waitFor(),p.getByRole('alert').waitFor().then(async()=>{throw Error(await p.getByRole('alert').innerText())})]);
 await link.click();await p.waitForURL('**/app/receipts/*');await p.waitForTimeout(1400);
 await p.screenshot({path:dir+'/receipt.png',fullPage:true});
 const body=await p.locator('body').innerText();
 console.log(body.slice(0,950));
 for(const total of ['566.40','400.25','166.15'])assert(body.includes(total));
 await p.reload();await p.waitForTimeout(1300);
 await p.goto(route);await p.getByText('Todas las mesas están libres.').waitFor();
 const other=await login('segunda',route);
 assert.match(await row(other).innerText(),/2 × Café segunda QA/);
 assert.equal(await balance('after')-before,40025);console.log('PASS')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
