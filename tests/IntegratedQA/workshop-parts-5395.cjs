const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const root = process.env.WORKSHOP_QA_URL || 'http://127.0.0.1:5395';
const proof = process.env.REPORT_PROOF;
const tag = 'Equipo repuestos QA ' + Date.now();
const route = '/app/workshop';
(async () => {
 const browser = await chromium.launch();
 try {
  const btn = (p,n) => p.getByRole('button',{name:n,exact:true});
  async function login(user,width){
   const p=await browser.newPage({viewport:{width,height:850},reducedMotion:'reduce'});
   p.setDefaultTimeout(30000);
   await p.goto(root+'/account/login?returnUrl='+encodeURIComponent(route));
   await p.locator('input[type=email]').fill(user+'@ojunny.test');
   await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
   await p.getByRole('button',{name:/Iniciar sesi/}).click();
   await p.waitForURL(x=>[route,'/account/denied'].includes(x.pathname));
   return p;
  }
  const p=await login('e2e-admin',1366);
  const q=await login('cashier',390);
  assert.equal(new URL(q.url()).pathname,'/account/denied');
  const open=p=>p.getByRole('button',{name:new RegExp(tag)}).click();
  const msg=n=>p.getByText(n,{exact:true}).waitFor();
  await btn(p,'Nueva recepción').click();
  await p.getByLabel(/^Cliente/).selectOption({index:1});
  await p.getByLabel(/^Equipo o vehículo/).fill(tag);
  await p.getByLabel(/^Falla reportada/).fill('Falla ficticia en banco de pruebas.');
  await btn(p,'Registrar recepción').click();await msg('Recepción registrada.');
  await open(p);
  await p.getByLabel('Diagnóstico técnico').fill('Revisar dos repuestos de ensayo.');
  await btn(p,'Guardar diagnóstico').click();await msg('Diagnóstico guardado.');
  await p.getByLabel('Trabajo propuesto').fill('Comparar piezas estimadas y utilizadas.');
  await p.getByLabel('Mano de obra').fill('25.50');
  for(let i=1;i<=2;i++){
   await p.locator('select').filter({hasText:'Selecciona un repuesto'}).selectOption({index:1});
   await p.getByLabel('Cantidad',{exact:true}).fill(i===1?'1.25':'0.5');
   await btn(p,'Añadir repuesto').click(); await p.getByRole('button',{name:'Quitar',exact:true}).nth(i-1).waitFor();
  }
  await btn(p,'Guardar presupuesto').click();try {await p.getByText('Presupuesto guardado.',{exact:true}).waitFor({timeout:12000});} catch(e){console.log((await p.locator('main').innerText()).split('\n').slice(-30).join('\n'));throw e;}
  await p.getByLabel('Motivo de autorización interna').fill('Presupuesto ficticio de QA.');
  await btn(p,'Autorizar presupuesto').click();await msg('Presupuesto autorizado.');
  const m=await login('e2e-admin',390);await open(m);
  const inputs=x=>x.getByLabel(/^Cantidad utilizada/);
  assert.equal(await inputs(p).count(),2);
  await btn(p,'Confirmar uso de repuestos').click();
  await p.getByRole('alert').filter({hasText:'Indica cantidades válidas'}).waitFor();
  async function fill(x,first,reason){
   await inputs(x).nth(0).fill(first);
   await inputs(x).nth(1).fill('0');
   await x.getByLabel('Motivo de la revisión').fill(reason);
  }
  const note='Medición interna de QA 5395';
  await fill(p,'0.875',note); await fill(m,'0.875',note);
  await Promise.all([btn(p,'Confirmar uso de repuestos').click(),btn(m,'Confirmar uso de repuestos').click()]);
  const good = x=>x.getByText('Motivo · '+note,{exact:true}).waitFor({timeout:15000});
  const dupe = x=>x.getByRole('alert').filter({hasText:'Revisa la orden'}).waitFor({timeout:15000});
  const outcome=await Promise.all([p,m].map(x=>Promise.race([good(x).then(()=>1),dupe(x).then(()=>0)])));
  assert.equal(outcome.reduce((s,n)=>s+n,0),1);
  await m.reload(); await open(m); await good(m);
  await m.getByText('Utilizado 0.875 · Diferencia -0.375',{exact:true}).waitFor();
  await m.getByText('Utilizado 0 · Diferencia -0.5',{exact:true}).waitFor();
  assert.equal(await btn(m,'Confirmar uso de repuestos').count(),0);
  const other=await login('segunda',1366);
  if(new URL(other.url()).pathname===route) {
   await other.getByRole('heading',{name:/Taller/i}).first().waitFor();
   assert.equal(await other.getByRole('button',{name:new RegExp(tag)}).count(),0);
  } else assert.equal(new URL(other.url()).pathname,'/account/denied');
  for(const width of [390,1366]){
   await m.setViewportSize({width,height:850});
   assert(await m.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
   await m.getByRole('region',{name:'Uso de repuestos'}).screenshot({path:proof+'/parts-'+width+'.png'});
  }
  await m.getByLabel('Constancia de entrega').fill('Entrega ficticia de QA.');
  await btn(m,'Registrar entrega').click();
  await m.getByText(/Entrega · Entrega ficticia/).waitFor();await good(m);
  console.log('PASS: fractional estimates 1.25 / 0.5 and actual 0.875 / 0; one winning confirmation, reloaded and delivered; cashier denied, second company separated, 390 / 1366.');
 } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
