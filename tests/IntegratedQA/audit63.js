const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
const b=await chromium.launch();
try{
async function open(email){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5363',reducedMotion:"reduce",viewport:{width:1366,height:768}});
 p.setDefaultTimeout(12000);
 await p.goto('/account/login?returnUrl=%2Fapp%2Faudit');
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(email==='cashier'?/denied/i:/\/app\/audit/);
 await p.waitForTimeout(1700);return p
}
const p=await open('e2e-admin');
for(const width of [1366,390]){
 await p.setViewportSize({width,height:820});await p.goto('/app/users');await p.waitForTimeout(1500);
 const link=p.getByRole('row').filter({hasText:'cashier@ojunny.test'}).getByRole('link',{name:/Actividad/});
 await link.focus();await link.press('Enter');await p.waitForURL(/audit\?actor/);
 await p.getByText('59 eventos encontrados',{exact:true}).waitFor();await p.waitForTimeout(1400);
 await p.getByRole('button',{name:'Siguiente'}).click();await p.getByText('Página 2 de 2').waitFor();
 await p.getByPlaceholder(/Product, Sale/).fill('WarehouseStock');await p.getByRole('button',{name:'Aplicar filtros'}).click();
 await p.getByText('2 eventos encontrados',{exact:true}).waitFor();
 assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
 await p.screenshot({path:dir+'/audit'+width+'.png',fullPage:true});
 await p.getByText('Quitar filtro de usuario').click();await p.waitForURL(/\/audit$/);console.log(width,'OK')
}
const second=await open('segunda');
await second.getByText(/^[1-9]\d* eventos encontrados$/).waitFor();console.log(await second.getByText(/eventos encontrados/).innerText());
for(const [page,id] of [[p,'de39dec5-e9d9-4016-a6a1-14ce66d3f7c1'],[second,'ac394068-2703-4f87-bc85-5e9c68e4337b']]){
 await page.goto('/app/audit?actor='+id);await page.getByText('No hay eventos para mostrar').waitFor();assert.equal(await page.locator('tbody tr').count(),0)
}
console.log('two tenants OK');
async function deny(){const c=await open('cashier');assert.equal(await c.locator('tbody tr').count(),0);await c.close()}

await p.goto('/app/users');await p.waitForTimeout(1700);
async function assign(read){
 await p.getByRole('row').filter({hasText:'cashier@ojunny.test'}).getByRole('button',{name:'Asignar roles'}).click();
 await p.getByRole('checkbox',{name:/Cartera lectura QA53/}).setChecked(read);
 await p.getByRole('checkbox',{name:/Cajero/}).setChecked(!read);
 await p.getByRole('button',{name:'Guardar roles'}).click();await p.getByRole('checkbox',{name:/Cartera lectura QA53/}).waitFor({state:'hidden'});
}
await assign(true);try{await deny();console.log('consulta OK')}finally{await assign(false)}
}finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
