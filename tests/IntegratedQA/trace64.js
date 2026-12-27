const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
const b=await chromium.launch();
try{
async function open(email){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5364',reducedMotion:"reduce",viewport:{width:1366,height:768}});
 p.setDefaultTimeout(12000);
 await p.goto('/account/login?returnUrl=%2Fapp%2Freceivables');
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(/\/app\/receivables/);
 await p.waitForTimeout(1700);return p
}
const p=await open('e2e-admin'),number='V-MAIN-000012';
const link=p.getByRole('row').filter({hasText:number}).getByText('Estado de cuenta');
async function tab(parent,el){const wait=parent.waitForEvent('popup');await el.focus();await el.press('Enter');const child=await wait;child.setDefaultTimeout(13000);await child.waitForLoadState();return child}
let path;
for(const width of [1366,390]){
 await p.setViewportSize({width,height:820});const s=await tab(p,link);await s.setViewportSize({width,height:820});await s.waitForTimeout(1700);
 path=new URL(s.url()).pathname+new URL(s.url()).search;
 assert(path.includes('cutoff=2026-12-20'));
 const invoice=await tab(s,s.getByRole('link',{name:number}).first());await invoice.getByText(number,{exact:false}).first().waitFor();await invoice.close();
 for(const [id,amount] of [['1','50.25'],['2','126.75'],['3','126.75']]){
 const ref='RC-MAIN-00000'+id;
 await s.locator('summary').filter({hasText:ref}).press('Enter');
 const j=await tab(s,s.getByRole('link',{name:'Ver asiento '+ref}));
 await j.locator('details[open][id^=journal-]').filter({hasText:amount}).waitFor();await j.close();
 }
 assert(await s.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
 await s.screenshot({path:dir+'/trace'+width+'.png',fullPage:true});
 await s.getByLabel('Hasta / corte').fill('2026-12-19');
 const dl=s.waitForEvent('download');await s.getByRole('link',{name:/Descargar CSV/}).click();
 const file=dir+'/trace'+width+'.csv';await (await dl).saveAs(file);
 const csv=require('fs').readFileSync(file,'utf8');for(const term of ['2026-12-01 a 2026-12-20','RC-MAIN-000003','"Saldo al corte","126.75"','50.25','177.00'])assert(csv.includes(term));
 await s.getByRole('button',{name:'Generar estado'}).click();await s.locator('summary').filter({hasText:'RC-MAIN-000003'}).waitFor({state:'detached'});await s.close();console.log(width,'OK');
}
const second=await open('segunda');await second.goto(path);await second.waitForTimeout(1800);assert(!(await second.locator('body').innerText()).includes(number));console.log('second',new URL(second.url()).pathname);
await p.goto('/app/cash');await p.waitForTimeout(1800);assert.equal(Number(await p.getByLabel('Efectivo contado').inputValue()),550.25);console.log('cash OK');
async function deny(){const c=await open('cashier');assert.equal(await c.getByText('Estado de cuenta').count(),0);await c.goto(path);await c.waitForURL(/denied/i);await c.close()}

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
