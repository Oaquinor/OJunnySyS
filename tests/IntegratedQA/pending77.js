const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5377',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(15000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }

 const route='/app/restaurant';


 const a=await login('cashier',route);
 const row=p=>p.locator('article').filter({hasText:'Mesa 77'});
 const button=(p,name)=>p.getByRole('button',{name,exact:true});
 const add=async(p,sku,station)=>{
  const select=p.locator('select').filter({hasText:'Selecciona un producto'});
  await select.selectOption(await select.locator('option').filter({hasText:sku}).getAttribute('value'));
  await p.getByLabel(/^Estación/).selectOption(station);
  await button(p,'Agregar producto').click();
  await p.getByText('Quitar',{exact:true}).first().waitFor()
 };
 const shot=async(p,n)=>{
  await p.screenshot({path:dir+'/'+n+'.png',fullPage:true});
  assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1))
 };

 await a.setViewportSize({width:390,height:844});
 const pending=a.locator('article').filter({hasText:'Pendiente'});
 const before=await pending.getByRole('heading').innerText();
 const move=async dest=>{
  if(!await pending.getByLabel('Mesa de destino').isVisible())await pending.getByText('Trasladar mesa').click();
  await pending.getByLabel('Mesa de destino').fill(dest);
  await button(pending,'Confirmar traslado').click();
  await pending.getByRole('heading',{name:'Mesa '+dest,exact:true}).waitFor();
  await a.reload();await pending.waitFor();await a.waitForTimeout(1400);
  assert.match(await pending.innerText(),/566\.40/);
  assert.equal(await button(pending,'Marcar lista · Cocina').count(),1);
  assert.equal(await button(pending,'Cobrar mesa').count(),0)
 };
 await move('81');await shot(a,'pending81');await move(before.split(' ')[1]);
 console.log('PASS pending')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
