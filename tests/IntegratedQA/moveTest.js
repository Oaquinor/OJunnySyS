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


 const cash=async()=>{
 const c=await login('e2e-admin','/app/cash');
 const text=await c.locator('article').filter({hasText:'EFECTIVO ESPERADO'}).locator('strong').first().innerText();
 await c.close();console.log('Cash',text);return Math.round(Number(text.replace(/[^0-9.]/g,''))*100)
 };
 const initialCash=await cash();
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
 await a.getByText('Nueva comanda').waitFor();

 const at=(p,n)=>p.locator('article').filter({has:p.getByRole('heading',{name:'Mesa '+n,exact:true})});
 const link=await row(a).getByText(/Ver recibo/).getAttribute('href');
 await a.getByLabel('Mesa',{exact:true}).fill('79');
 await add(a,'CAF-001','Kitchen');await button(a,'Enviar comanda').click();await at(a,79).waitFor();
 const stale=await login('cashier',route);
 const admin=await login('e2e-admin',route);await admin.setViewportSize({width:390,height:844});
 async function prep(p,from,to){
  const r=at(p,from);
  if(!await r.getByLabel('Mesa de destino').isVisible())await r.getByText('Trasladar mesa',{exact:true}).click();
  await r.getByLabel('Mesa de destino').fill(String(to));
  return button(r,'Confirmar traslado')
 }
 const disabled=await prep(a,77,79);
 await at(a,77).getByText('Mesa ocupada. Elige otra.').waitFor();assert(await disabled.isDisabled());
 const x=await prep(a,77,78),y=await prep(admin,79,78);
 const old=await prep(stale,77,81);
 await Promise.all([x.click(),y.click()]);
 for(const p of [a,admin])await p.getByText(/Cuenta trasladada|destino está ocupada/).first().waitFor();
 const win=await a.getByText(/Cuenta trasladada/).count();
 const loser=win?admin:a;
 await loser.getByText(/destino está ocupada/).waitFor();await shot(loser,'conflict');
 await a.reload();await at(a,78).waitFor();await a.waitForTimeout(1300);
 assert.equal(await a.locator('article').count(),2);
 const from=win?78:77;
 assert.equal(await at(a,from).getByText(/Ver recibo/).getAttribute('href'),link);
 const move=await prep(a,from,80);await move.click();await at(a,80).waitFor();
 await old.click();await stale.getByText(/Otra sesión modificó/).waitFor();
 await stale.close();
 await admin.reload();await at(admin,80).waitFor();await admin.waitForTimeout(1500);
 for(const p of [a,admin]){
  const paid=at(p,80);
  assert.equal(await paid.getByText(/Ver recibo/).getAttribute('href'),link);
  assert.match(await paid.innerText(),/265\.50/);
  assert.equal(await paid.getByText('Listo',{exact:true}).count(),1);
  assert.equal(await at(p,win?79:78).getByText('Pendiente',{exact:true}).count(),1);
  await shot(p,p===a?'moved1366':'moved390')
 }
 assert.equal(await cash(),initialCash);
 console.log('PASS moved from',from,'to 80, second order at',win?79:78)
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
