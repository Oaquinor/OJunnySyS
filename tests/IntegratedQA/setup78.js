const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5378',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }

 const route='/app/restaurant';



 const path='/app/restaurant/recipes';
 const p=await login('e2e-admin',path);
 const choose=async(label,sku)=>{
 const s=p.getByLabel(label);
 await s.selectOption(await s.locator('option').filter({hasText:sku}).getAttribute('value'))
 };
 await choose(/^Plato o producto/,'CAF-003');
 const add=async(sku,amount,factor)=>{
 await choose(/^Insumo/ ,sku);
 await p.getByLabel('Cantidad por porción').fill(amount);
 await p.getByLabel('Factor de conversión').fill(factor);
 await p.getByText('Añadir insumo',{exact:true}).click()
 };
 await add('CAF-001','2.5','0.5');
 await add('CAF-002','0.5','4');
 await p.getByText('Guardar receta',{exact:true}).click();
 await p.getByText('Receta guardada para nuevas comandas.').waitFor();
 await p.reload();await p.waitForTimeout(1500);
 await p.getByText(/Caja degustación · 2 insumos/).click();
 assert.equal(await p.getByText('Quitar',{exact:true}).count(),2);
 for(const width of [1366,390]){
 await p.setViewportSize({width,height:844});
 await p.screenshot({path:dir+'/recipe'+width+'.png',fullPage:true});
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 }
 const cashier=await login('cashier',path);
 assert.equal(new URL(cashier.url()).pathname,'/account/denied');
 const other=await login('segunda',path);
 if(new URL(other.url()).pathname===path)await other.getByText('Recetas activas · 0').waitFor();
 console.log('PASS setup',other.url())
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
