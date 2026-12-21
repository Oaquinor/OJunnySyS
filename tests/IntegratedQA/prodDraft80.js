const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5380',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const route='/app/inventory/production';
 const btn=(p,name)=>p.getByRole('button',{name,exact:true});
 const shot=async(p,n)=>{
 await p.screenshot({path:dir+'/'+n+'.png',fullPage:true});
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 };
 const a=await login('e2e-admin',route);
 await btn(a,'Nueva orden').waitFor();
 const draft=async(qty,first,second)=>{
 await btn(a,'Nueva orden').press('Enter');
 async function choose(label,sku){
 const select=a.getByLabel(label);
 await select.selectOption(await select.locator('option').filter({hasText:sku}).getAttribute('value'))
 }
 await choose(/^Almacén de fabricación/,'MAIN');
 await choose(/^Producto terminado/,'CAF-003');
 await a.getByLabel('Cantidad a fabricar').fill(qty);
 for(const [sku,amount] of [['CAF-001',first],['CAF-002',second]]){
 await choose(/^Insumo/ ,sku);
 await a.getByLabel('Cantidad a consumir').fill(amount);
 await btn(a,'Añadir insumo').click();
 await btn(a,'Quitar').last().waitFor()
 }
 await shot(a,'draft'+qty);
 await btn(a,'Guardar borrador').click();
 await a.getByText('Borrador guardado sin mover existencias.').waitFor();
 await a.reload();await a.waitForTimeout(1600)
 };

 const denied=await login('cashier',route);
 assert.equal(new URL(denied.url()).pathname,'/account/denied');await denied.close();
 if(await a.locator('article').count()===0)await draft('1.5','0.75','1.25');
 assert.equal(await a.locator('article').count(),1);await shot(a,'before');
 const other=await login('segunda',route);await other.getByText(/No hay órdenes/).waitFor();
 assert.equal(await other.locator('article').count(),0);
 await btn(other,'Nueva orden').click();
 assert.equal(await other.getByLabel(/^Producto terminado/).locator('option').filter({hasText:'CAF-003'}).count(),0);
 console.log('PASS draft, tenant, denied cashier')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
