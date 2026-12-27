const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5393',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const route='/app/inventory/production',btn=(p,name)=>p.getByRole('button',{name,exact:true});
 const denied=await login('cashier',route);
 assert.equal(new URL(denied.url()).pathname,'/account/denied');
 const a=await login('e2e-admin',route);
 const order=p=>p.locator('article').filter({has:p.getByRole('heading',{name:/CAF-003.*1[.,]25$/})});
 const orders=order(a);
 await btn(a,'Nueva orden').waitFor();
 await a.getByRole('heading',{name:/Órdenes de fabricación/}).waitFor();
 if(await orders.count()===0){
   await btn(a,'Nueva orden').click();
   async function choose(label,sku){
     const sel=a.getByLabel(label);
     await sel.selectOption(await sel.locator('option').filter({hasText:sku}).getAttribute('value'));
   }
   await choose(/^Almacén de fabricación/,'MAIN');
   await choose(/^Producto terminado/,'CAF-003');
   await a.getByLabel('Cantidad a fabricar').fill('1.25');
   for(const [sku,amount] of [['CAF-001','0.625'],['CAF-002','0.875']]){
     await choose(/^Insumo/,sku);
     await a.getByLabel('Cantidad a consumir').fill(amount);
     await btn(a,'Añadir insumo').click();
     await btn(a,'Quitar').last().waitFor();
   }
   await btn(a,'Guardar borrador').click();
   await a.getByText('Borrador guardado sin mover existencias.').waitFor();
 }
 assert.equal(await orders.count(),1);
 if(await btn(orders,'Ejecutar orden').count()){
   assert.equal(await btn(orders,'Conciliar costo').count(),0);
   await btn(orders,'Ejecutar orden').click();
   await a.getByText(/Orden ejecutada\./).waitFor();
 }
 console.log('one executed order');
 const m=await login('manager5370',route);
 await m.setViewportSize({width:390,height:844});
 for(const p of [a,m]){
   await p.reload();await p.waitForTimeout(1600);
   await btn(order(p),'Conciliar costo').focus();
   await p.keyboard.press('Enter');
   const panel=p.getByRole('region',{name:'Conciliación de fabricación'});
   await panel.getByText('Costo conciliado',{exact:true}).waitFor();
   assert.deepEqual((await panel.locator('dd').allTextContents()).map(x=>x.replace(/[^0-9.]/g,'')),['228.75','228.75','0.00']);
   const text=await panel.innerText();
   for(const val of ['Movimiento -0.625','Movimiento -0.875','Movimiento 1.25','Después 4.625','Después 1.875','Después 6.75','Costo unitario 183','150.00','78.75'])assert(text.includes(val),val);
   await panel.getByText('Identificar movimiento').first().click();
   await panel.getByText(/ UTC$/).first().waitFor();
   await panel.screenshot({path:dir+'/cost'+p.viewportSize().width+'.png'});
   assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
   await btn(p,'Actualizar conciliación').click();
   await panel.getByText('Costo conciliado',{exact:true}).waitFor();
   await btn(p,'Ocultar detalle').click();
   await panel.waitFor({state:'detached'});
   console.log('cost, movements, keyboard and refresh ok',p.viewportSize().width);
 }
 const prior=a.locator('article').filter({has:a.getByRole('heading',{name:/CAF-003.*1[.,]5$/})});
 await btn(prior,'Conciliar costo').click();
 const old=prior.getByRole('region',{name:'Conciliación de fabricación'});
 await old.getByText('Costo conciliado',{exact:true}).waitFor();
 assert.deepEqual((await old.locator('dd').allTextContents()).map(x=>x.replace(/[^0-9.]/g,'')),['292.50','292.50','0.00']);
 console.log('prior lot 292.50 ok');
 const other=await login('segunda',route);
 await other.getByText(/No hay órdenes/).waitFor();
 assert.equal(await other.locator('article').count(),0);
 assert.equal(await btn(other,'Conciliar costo').count(),0);
 console.log('tenant isolation and cashier denial ok');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})