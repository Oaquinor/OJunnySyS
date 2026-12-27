const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5394',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const route='/app/sales',btn=(p,name)=>p.getByRole('button',{name,exact:true});
 const a=await login('e2e-admin',route);
 const open=async(p,num)=>{
   const id='V-MAIN-'+String(num).padStart(6,'0');
   const search=p.locator('#sales-search');
   await search.fill(id);
   const row=p.getByRole('row').filter({hasText:id});
   await row.getByRole('link',{name:'Conduce',exact:true}).click();
   await p.waitForURL(/\/delivery$/);
   await p.locator('article').getByText(id,{exact:true}).waitFor();
   await p.waitForTimeout(1200);
 };
 const back=async p=>{await p.getByRole('link',{name:'Volver a ventas'}).click();await p.waitForURL('**/app/sales')};
 await open(a,11);
 await a.getByText(/Esta venta tiene devoluciones/).waitFor();
 assert.equal(await btn(a,'Emitir conduce').count(),0);
 await back(a);
 await open(a,16);
 const rows=await a.locator('article tbody tr').allInnerTexts();
 assert.equal(rows.length,2);
 assert(rows.some(x=>x.includes('CAF-001')&&x.endsWith('2')));
 assert(rows.some(x=>x.includes('CAF-002')&&x.endsWith('1')));
 await back(a);
 await open(a,13);
 const num=process.env.QA_MULTILINE==='1'?16:13; if(num===16){await back(a);await open(a,16);} const url=a.url();
 const doc=a.locator('article');
 if(num===13)await doc.getByText('0.9375',{exact:true}).waitFor();
 const cashier=await login('cashier',route);
 await open(cashier,num);
 assert.equal(await btn(cashier,'Emitir conduce').count(),0);
 const dest='Almacén de ensayo, muelle 4';
 if(await btn(a,'Emitir conduce').count()){
   const m=await login('manager5370',route);
   await open(m,num);
   const pair=[a,m];
   for(const p of pair)await p.getByLabel('Destino de entrega').fill(dest);
   await Promise.all(pair.map(p=>btn(p,'Emitir conduce').click()));
   await Promise.all(pair.map(p=>p.getByText('Pendiente de recepción',{exact:true}).waitFor()));
   assert.equal((await Promise.all(pair.map(p=>p.getByText(/ya tiene un conduce/).count()))).reduce((x,y)=>x+y),1);
   console.log('concurrent issue ok');
 }
 await doc.getByText(dest,{exact:true}).waitFor();
 if(await btn(a,'Confirmar recepción').count()){
   await cashier.reload();await cashier.getByText('Pendiente de recepción',{exact:true}).waitFor();
   assert.equal(await btn(cashier,'Confirmar recepción').count(),0);
   await a.setViewportSize({width:390,height:844});
   await a.getByLabel('Nombre de quien recibe').fill('Responsable QA');
   await btn(a,'Confirmar recepción').click();
   await a.getByText('Recibido',{exact:true}).waitFor();
 }
 await a.reload();await a.waitForTimeout(1800);await doc.getByText('Recibido por Responsable QA').waitFor();
 assert.equal(await btn(a,'Confirmar recepción').count(),0);
 for(const width of [390,1366]){
   await a.setViewportSize({width,height:844});
   await a.screenshot({fullPage:true,path:dir+'/delivery'+num+'-'+width+'.png'});
   assert(await a.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
 }
 await a.waitForTimeout(1300);
 await a.evaluate(()=>window.addEventListener('beforeprint',()=>document.body.dataset.printed='yes',{once:true}));
 await btn(a,'Imprimir conduce').click();
 await a.waitForFunction(()=>document.body.dataset.printed==='yes');
 await a.pdf({path:dir+'/delivery'+num+'.pdf',preferCSSPageSize:true,printBackground:true});
 console.log('receipt, reload, mobile, print ok');
 const second=await login('segunda',route);
 assert.equal(new URL(second.url()).pathname,route);
 await second.goto(url);await second.getByText(/Venta no disponible/).waitFor();
 assert.equal(await second.locator('article').count(),0);
 console.log('cross-tenant denial ok');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})