const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path,width=1366){
  const p=await b.newPage({baseURL:'http://127.0.0.1:5369',viewport:{width,height:820},reducedMotion:'reduce'});
  p.setDefaultTimeout(16000);
  await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
  await p.locator('input[type=email]').fill(email+'@ojunny.test');
  await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
  await p.getByRole('button',{name:/Iniciar sesi/}).click();
  await p.waitForURL('**'+path);await p.waitForTimeout(1700);return p
 }

 const defs='/app/settings/custom-fields',p=await login('e2e-admin',defs);
 const button=(name)=>p.getByRole('button',{name,exact:true});
 async function go(path){await p.goto(path);await p.waitForTimeout(1400)}
 const cases=[
 ['customers','Carlos Méndez','Referencia QA 5368','Zona norte','Customer','Text'],
 ['products','Cinta QA45','Longitud QA69','2.5','Product','Number'],
 ['suppliers','Proveedor QA45','Clasificación QA69','Preferente','Supplier','Choice']];
 for(const [route,who,name,value,entity,type] of cases){
  if(process.argv[2]&&route!==process.argv[2])continue;
  const attr=p.locator('article').filter({hasText:name});
  async function catalog(){
   await go(defs);await p.locator('select').last().selectOption(entity);await p.waitForTimeout(600);
  }
  await catalog();
  if(!await attr.count()){
   await p.locator('form select').first().selectOption(entity);
   await p.getByLabel('Nombre del campo').fill(name);
   await p.locator('form select').nth(1).selectOption(type);
   if(type==='Choice')await p.locator('textarea').fill('Normal\nPreferente');
   await p.locator('form input[type=checkbox]').check();
   await button('Crear atributo').click();await attr.waitFor()
  }
  if(await attr.getByText('Reactivar').count()){await attr.getByText('Reactivar').click();await attr.getByText('Desactivar').waitFor()}
  const field=p.locator('#custom-fields-form').getByLabel(name);
  async function record(){
   await go('/app/'+route);
   const row=p.getByRole('row').filter({hasText:who}).first();
   await row.getByText(route==='customers'?'Ver ficha':'Editar',{exact:true}).first().click();await p.waitForTimeout(1600)
  }
  await record();await field.waitFor();
  console.log(route,'loaded');
  if(route==='products'){
   await field.fill('3.625');await field.press('Tab');
   const main=p.getByPlaceholder('Nombre del producto');const old=await main.inputValue();
   await main.fill(old+' borrador');await main.press('Tab');await p.waitForTimeout(400);
   assert.equal(await field.inputValue(),'3.625');
  }
  if(type!=='Text'){
   if(type==='Choice')await field.selectOption('');else await field.fill('');
   await button('Guardar atributos').click();assert(await field.evaluate(e=>e.validity.valueMissing));
   console.log(route,'required OK')
  }
  if(type==='Choice')await field.selectOption({label:value});else await field.fill(value);
  await button('Guardar atributos').click();await p.getByText('Los atributos personalizados se guardaron.').waitFor();
  await record();assert.equal(await field.inputValue(),value);
  for(const width of [1366,390]){
   await p.setViewportSize({width,height:820});await field.scrollIntoViewIfNeeded();
   assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
   if(route==='products')assert(await p.locator('input[type=file]').first().evaluate(e=>e.getBoundingClientRect().right<=innerWidth));
   await p.screenshot({path:dir+'/'+route+width+'.png'});
  }
  await p.setViewportSize({width:1366,height:820});
  await catalog();await attr.getByText('Desactivar').click();await attr.getByText('Reactivar').waitFor();
  await record();assert.equal(await field.count(),0);
  await catalog();await attr.getByText('Reactivar').click();await attr.getByText('Desactivar').waitFor();
  await record();assert.equal(await field.inputValue(),value);console.log(route,'restored OK')
 }
 const second=await login('segunda',defs,390);
 for(const [, ,name,,entity] of cases){
   await second.locator('select').last().selectOption(entity);await second.waitForTimeout(800);
   assert.equal(await second.locator('article').filter({hasText:name}).count(),0)
 }
 const cashier=await login('cashier','/app/customers',390);
 await cashier.getByRole('row').filter({hasText:'Carlos Méndez'}).first().getByText('Ver ficha').click();
 await cashier.locator('#custom-fields-form').getByLabel('Referencia QA 5368').waitFor();
 for(const r of [defs,'/app/products','/app/suppliers']){
  await cashier.goto(r);await cashier.waitForURL(/denied/);
 }
 console.log('second tenant and cashier OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
