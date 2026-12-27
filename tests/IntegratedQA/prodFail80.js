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

 await a.setViewportSize({width:390,height:844});
 if(await a.locator('article').count()===1)await draft('2','0.25','50');
 await btn(a,'Ejecutar orden').click();
 await a.getByRole('alert').filter({hasText:/insuficientes.*CAF-002/}).waitFor();
 await shot(a,'rejected');
 await a.reload();await a.getByText('Borrador',{exact:true}).waitFor();
 assert.equal(await btn(a,'Ejecutar orden').count(),1);
 const other=await login('segunda',route);await other.getByText(/No hay órdenes/).waitFor();
 console.log('PASS rejected')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
