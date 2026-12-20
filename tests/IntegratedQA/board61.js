const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
const b=await chromium.launch();
try{
async function open(email){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5362',viewport:{width:1366,height:768}});
 p.setDefaultTimeout(12000);
 await p.goto('/account/login?returnUrl=%2Fapp%2Fhr%2Fpayroll');
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(email==='cashier'?/denied/i:/hr\/payroll/);
 await p.waitForTimeout(1700);return p
}
const p=await open('e2e-admin'),label=t=>p.getByLabel(t,{exact:['Desde','Hasta'].includes(t)}),click=t=>p.getByRole('button',{name:t,exact:true}).click();
if(!await p.locator('article').filter({hasText:'QA Segundo'}).count()){
 if(!await p.locator('option').filter({hasText:'QA Segundo'}).count()){
 await p.getByText('Nuevo empleado',{exact:true}).click();
 await label('Código').fill('QA5361');await label('Nombre completo').fill('QA Segundo');await label('Tarifa diaria').fill('120.25');await click('Guardar empleado');
 await p.getByText('Empleado registrado.').waitFor();
 }
 await p.locator('select').first().selectOption({label:'QA5361 · QA Segundo'});
 await label('Desde').fill('2026-12-16');await label('Hasta').fill('2026-12-17');await label('Días trabajados').fill('2');
 await click('Calcular período');await p.locator('article').filter({hasText:'QA Segundo'}).waitFor();
}
for(const width of [1366,390]){
 await p.setViewportSize({width,height:820});await p.reload();await p.waitForTimeout(1700);
 const status=p.getByRole('region',{name:'Resumen de nómina'}).getByRole('status');
 async function totals(...amounts){for(const t of amounts)await status.filter({hasText:t}).waitFor()}
 await totals('Resultados 2','5,442.25','300.25','5,142.00');
 await label('Cierre desde').fill('2026-12-20');await totals('Resultados 1','4,901.50');
 await label('Cierre hasta').fill('2026-12-17');await p.getByText('La fecha inicial supera la final.').waitFor();await totals('Resultados 0');
 await label('Cierre desde').fill('2026-12-17');await totals('Resultados 1','240.50');
 await click('Limpiar filtros');await totals('Resultados 2','5,142.00');
 await label('Estado del cálculo').selectOption('Calculated');await totals('Resultados 1','240.50');
 await label('Filtrar por empleado').selectOption({label:'QA5360 · Empleado Sintético QA'});await totals('Resultados 0');
 await label('Estado del cálculo').selectOption('Posted');await totals('Resultados 1','5,201.75','4,901.50');
 await p.getByText('Recibo interno de devengo',{exact:true}).click();
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
 await p.screenshot({path:dir+'/board'+width+'.png',fullPage:true});
 await p.evaluate(()=>window.print=()=>window.printed=true);await click('Imprimir recibo');await p.waitForFunction(()=>window.printed);
 await p.emulateMedia({media:'print'});
 const text=await p.locator('body').innerText();assert.match(text,/Pendiente de pago/);assert.match(text,/4,901.50/);assert.doesNotMatch(text,/Nuevo empleado|QA Segundo|Calcular período/);
 await p.pdf({path:dir+'/slip'+width+'.pdf',format:'A4'});await p.emulateMedia({media:'screen'});console.log(width,'OK');
}
async function deny(){const c=await open('cashier');assert.equal(await c.locator('article').count(),0);await c.close()}
await deny();console.log('cashier OK');
await p.goto('/app/users');await p.waitForTimeout(1700);
async function assign(read){
 await p.getByRole('row').filter({hasText:'cashier@ojunny.test'}).getByRole('button',{name:'Asignar roles'}).click();
 await p.getByRole('checkbox',{name:/Cartera lectura QA53/}).setChecked(read);
 await p.getByRole('checkbox',{name:/Cajero/}).setChecked(!read);
 await click('Guardar roles');await p.getByRole('checkbox',{name:/Cartera lectura QA53/}).waitFor({state:'hidden'});
}
await assign(true);try{await deny();console.log('consulta OK')}finally{await assign(false)}
}finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
