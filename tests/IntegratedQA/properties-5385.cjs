const {chromium}=require('playwright');const a=require('node:assert/strict');
const proof=process.env.REPORT_PROOF||'result5385';
(async()=>{const b=await chromium.launch();try{
 const route='/app/properties';
 async function login(user,width){
  const p=await b.newPage({baseURL:'http://127.0.0.1:5385',viewport:{width,height:830},reducedMotion:'reduce'});
  p.setDefaultTimeout(38000);
  await p.goto('/account/login?returnUrl='+encodeURIComponent(route));await p.locator('input[type=email]').fill(user+'@ojunny.test');
  await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);await p.getByRole('button',{name:/Iniciar sesi/}).click();
  await p.waitForURL(x=>[route,'/account/denied'].includes(x.pathname));await p.waitForTimeout(1600);return p;
 }
 const denied=await login('cashier',390);a.equal(new URL(denied.url()).pathname,'/account/denied');await denied.close();
 const p=await login('e2e-admin',1366);const tag='QA-BR-'+Date.now();const title='Apartamento '+tag;
 await p.getByLabel('Código',{exact:true}).fill(tag);
 await p.getByLabel('Nombre del inmueble',{exact:true}).fill(title);
 await p.getByLabel('Ubicación',{exact:true}).fill('Zona ficticia de pruebas');
 await p.getByLabel(/^Operación/).selectOption({label:'Alquiler'});
 await p.getByLabel(/Importe de referencia/).fill('19500.50');
 await p.getByRole('button',{name:'Guardar inmueble',exact:true}).click();
 await p.getByText('Inmueble guardado.',{exact:true}).waitFor();
 const card=page=>page.getByRole('article').filter({has:page.getByRole('heading',{name:title,exact:true})});
 await card(p).getByRole('button',{name:'Agendar visita para '+tag,exact:true}).click();
 await card(p).locator('select').first().selectOption({index:1});
 await card(p).getByRole('button',{name:'Guardar visita',exact:true}).click();
 await p.getByText('Visita interna agendada.',{exact:true}).waitFor();
 await p.screenshot({path:proof+'/property1366.png',fullPage:true});await p.close();
 const m=await login('e2e-admin',390);await card(m).getByText(/Visita pendiente/).waitFor();
 a(await m.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
 await m.screenshot({path:proof+'/property390.png',fullPage:true});
 await card(m).getByRole('button',{name:'Cerrar visita de '+tag,exact:true}).click();
 await m.getByText('Visita interna cerrada.',{exact:true}).waitFor();
 await card(m).getByRole('button',{name:'Retirar '+tag,exact:true}).click();
 await m.getByText('Disponibilidad actualizada.',{exact:true}).waitFor();
 await card(m).getByText('No disponible',{exact:true}).waitFor();
 a.equal(await card(m).getByRole('button',{name:'Agendar visita para '+tag,exact:true}).count(),0);
 const other=await login('segunda',390); a.equal(new URL(other.url()).pathname,route); await other.getByText('No hay inmuebles para mostrar.',{exact:true}).waitFor(); a.equal(await card(other).count(),0);
 console.log('PASS: second tenant isolated, cashier denied, property registered, visit persisted across sessions, availability toggled; desktop 1366 and mobile 390.');
}finally{await b.close()}})().catch(e=>{console.error(e);process.exitCode=1});
