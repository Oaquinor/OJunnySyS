const {chromium}=require('playwright'), assert=require('node:assert/strict');
const baseURL='http://127.0.0.1:5386';
(async()=>{const b=await chromium.launch();try{
 const p=await b.newPage({baseURL,viewport:{width:1366,height:850}});
 p.setDefaultTimeout(40000);
 await p.goto('/account/login?returnUrl=%2Fapp%2Freceivables');
 await p.locator('input[type=email]').fill('e2e-admin@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL('**/app/receivables');await p.waitForTimeout(1500);
 const cutoff='2026-12-18';
 const date=page=>page.getByLabel('Fecha de corte');
 async function cut(){
   await date(p).fill(cutoff);
   await p.getByRole('button',{name:'Consultar corte',exact:true}).click();
   await p.getByText('Corte histórico de solo consulta.',{exact:true}).waitFor();
 }
 async function report(name){
   const r=await p.request.get('/api/v1/reports/'+name+'-aging?asOf='+cutoff+'&pageSize=100');
   assert.equal(r.status(),200);return r.json();
 }
 await cut();
 const rx=await report('receivables');assert.equal(rx.asOfDate,cutoff);
 assert(rx.items.length>0);
 assert(rx.bands.some(b=>b.bucket==='Sin vencimiento'));
 assert.equal(rx.items.reduce((sum,x)=>sum+Math.round(x.balanceDue*100),0),Math.round(rx.totalBalance*100));
 for(const row of rx.items) {
   const cents=n=>Math.round(n*100);
   assert.equal(cents(row.total)-cents(row.amountPaid)-cents(row.advanceApplied)-cents(row.returnedTotal),cents(row.balanceDue));
   assert(await p.getByText(row.number,{exact:true}).count());
 }
 assert.equal(await p.getByRole('button',{name:'Abonar',exact:true}).count(),0);
 assert.equal(await p.getByRole('button',{name:'Revertir cobro',exact:true}).count(),0);
 await p.screenshot({path:'result5386/receivables1366.png',fullPage:true});
 await p.getByRole('button',{name:'Volver a hoy',exact:true}).click();
 await p.getByText('Corte histórico de solo consulta.',{exact:true}).waitFor({state:'hidden'});
 await p.setViewportSize({width:390,height:830});
 await p.goto('/app/payables');await p.waitForTimeout(1500);await cut();
 const ap=await report('payables');assert.equal(ap.asOfDate,cutoff);
 assert.equal(await p.getByRole('button',{name:'Registrar pago',exact:true}).count(),0);
 await p.screenshot({path:'result5386/payables390.png',fullPage:true});
 console.log('PASS QA CxC historical '+cutoff+': '+rx.items.length+' document(s), total '+rx.totalBalance+' reconciles; CxP cut '+ap.asOfDate+' read-only, '+ap.items.length+' invoices in QA.');
}finally{await b.close()}})().catch(e=>{console.error(e);process.exitCode=1});
