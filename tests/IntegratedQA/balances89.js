const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5389',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const p=await login('e2e-admin','/app/receivables');
 const fs=require('node:fs');
 const bad=await login('reader5371','/app/receivables');
 assert.equal(new URL(bad.url()).pathname,'/account/denied');
 const cashier=await login('cashier','/app/receivables');
 assert.equal(new URL(cashier.url()).pathname,'/app/receivables');
 for(const side of ['receivables','payables']){
   if(side==='payables'){
     await p.setViewportSize({width:390,height:844});
     await p.goto('/app/payables');await p.waitForTimeout(1800);
   }
   const link=p.locator('a[download][href*="-aging.csv"]');
   await link.waitFor();
   const url=await link.getAttribute('href');
   const forbidden=await (side==='payables'?cashier:bad).request.get(url,{maxRedirects:0});
   console.log(side,forbidden.status(),url);
   assert([302,401,403].includes(forbidden.status()));
   const date=p.locator('input[type=date]').first();
   await date.fill('2020-01-01');await date.press('Tab');
   assert.equal(await link.getAttribute('href'),url);
   async function verify(tag){
     const [file]=await Promise.all([p.waitForEvent('download'),link.click()]);
     const path=dir+'/'+side+tag+'.csv';
     await file.saveAs(path);
     const rows=fs.readFileSync(path,'utf8').trim().split(/\r?\n/);
     const data=rows.slice(1,-2),summary=rows.at(-1).split(',');
     assert.equal(summary.length,15);
     const amount=x=>Number(x).toLocaleString('en-US',{minimumFractionDigits:2,maximumFractionDigits:2});
     const ui=await p.locator('body').innerText();
     assert(ui.includes(amount(summary[13])),summary[13]);
     assert.equal(data.length,Number(summary[12]));
     console.log(side,tag,summary.join('|'));
     if(tag==='before')assert.equal(data.length,0);
     await p.screenshot({path:path+'.png',fullPage:true});
   }
   await verify('today');
   if(side==='receivables'){
     const invoice=fs.readFileSync(dir+'/receivablestoday.csv','utf8').split('\n').find(x=>x.includes('V-MAIN-000012'));
     assert(invoice.includes(',177.00,51.50,0.00,0.00,125.50,'));
     assert((await p.locator('tr').filter({hasText:'V-MAIN-000012'}).first().innerText()).includes('125.50'));
   }
   await p.getByRole('button',{name:'Consultar corte'}).click();
   await p.locator('a[download][href*="2020-01-01"]').waitFor();
   await verify('before');
 }
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})