const {test,expect}=require('@playwright/test');
const fs=require('fs'),dir=process.env.REPORT_PROOF+'/';
test.skip(process.env.QA_REVERSAL_5360 !== '1','Solo copia sintética posterior al primer abono.');
test.describe.configure({mode:'serial'});
test.use({baseURL:'http://127.0.0.1:5360'});
test.beforeEach(async({page})=>{
 await page.addInitScript(()=>{window.print=()=>window.calls=(window.calls||0)+1});
 await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
 await page.locator('input[type=email]').fill('e2e-admin@ojunny.test');
 await page.locator('input[type=password]').fill(process.env.QA_PASSWORD_E2E_ADMIN);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 await expect(page.getByRole('button',{name:/Cinta QA45/}).first()).toBeVisible();
 await page.waitForTimeout(1600);
});



const invoice='V-MAIN-000012';
const row=p=>p.getByRole('row').filter({hasText:invoice});
const history=p=>p.getByRole('region',{name:'Historial de cobros'});
const receipt=p=>history(p).locator('article').filter({hasText:'RC-MAIN-000002'}).filter({hasNotText:'Reversión de'});
async function open(page){
 await page.goto('/app/receivables');await page.waitForTimeout(1800);
 await expect(history(page)).toContainText('RC-MAIN-000001',{timeout:8500});
}
test('settle',async({page})=>{
 await open(page);
 await expect(row(page)).toContainText('126.75');
 await row(page).getByLabel('Medio de cobro').selectOption({label:'Efectivo'});
 await row(page).getByRole('button',{name:'Abonar'}).dblclick({timeout:4500});
 await expect(row(page)).toHaveCount(0,{timeout:7500});
 await expect(receipt(page)).toContainText('126.75');
 await page.reload();await expect(receipt(page)).toHaveCount(1);
 await page.screenshot({path:dir+'paid.png',fullPage:true});
 await page.goto('/app/cash');await page.waitForTimeout(1300);
 expect(Number(await page.getByLabel('Efectivo contado').inputValue())).toBe(677);
});
test('reverse',async({page})=>{
 await open(page);
 await page.setViewportSize({width:390,height:820});
 await receipt(page).getByRole('button',{name:'Revertir cobro'}).click({timeout:6000});
 const confirm=page.getByRole('button',{name:'Confirmar reversión'});
 await expect(confirm).toBeDisabled();
 await page.getByLabel('Motivo de la reversión').fill('Corrección de cobro sintético');
 await confirm.dblclick({timeout:5000});
 await expect(page.getByText('Reversión de RC-MAIN-000002')).toBeVisible({timeout:7000});
});
test('checkhistory',async({page})=>{
 await open(page);
 await expect(row(page)).toContainText('126.75',{timeout:5000});
 const rev=history(page).locator('article').filter({hasText:'Reversión de RC-MAIN-000002'});
 await expect(rev).toHaveCount(1);
 await expect(receipt(page).getByRole('button',{name:'Revertir cobro'})).toHaveCount(0);
 for(const width of [390,1366]){
 await page.setViewportSize({width,height:810});
 expect(await page.evaluate(()=>document.documentElement.scrollWidth)).toBe(width);
 await rev.screenshot({path:dir+'reverse'+width+'.png'});
 }
 await rev.getByRole('link',{name:/Ver asiento REV/}).click();
 await expect(page.locator('details[open][id^=journal-]')).toContainText('126.75',{timeout:7500});
 await open(page);
 const popup=page.waitForEvent('popup');
 await row(page).getByText('Estado de cuenta').click();
 const statement=await popup;
 await expect(statement.locator('body')).toContainText('Reversión RC-MAIN-000003',{timeout:6000});
 const dl=statement.waitForEvent('download',{timeout:9000});
 await statement.getByRole('link',{name:/Descargar CSV/}).click();
 await (await dl).saveAs(dir+'statement.csv');
 const csv=fs.readFileSync(dir+'statement.csv','utf8');
 for(const term of ['RC-MAIN-000003','126.75','50.25'])expect(csv).toContain(term);
 await page.goto('/app/cash');await page.waitForTimeout(1300);
 expect(Number(await page.getByLabel('Efectivo contado').inputValue())).toBe(550.25);
});
test('readonly',async({page,browser})=>{
 await page.goto('/app/users');await page.waitForTimeout(1500);
 const name='Cartera lectura QA53';
 const role=page.getByRole('listitem').filter({hasText:name});
 if(!await role.count()){
 await page.getByRole('button',{name:'Crear rol'}).click();
 await page.getByLabel('Nombre del rol').fill(name);
 await page.getByRole('checkbox',{name:/Consultar cartera/}).check({timeout:5000});
 await page.getByRole('button',{name:'Guardar rol'}).click();
 await expect(role).toBeVisible({timeout:6000});
 }
 const user=page.getByRole('row').filter({hasText:'cashier@ojunny.test'});
 async function assign(read){
 await user.getByRole('button',{name:'Asignar roles'}).click({timeout:6000});
 const view=page.getByRole('checkbox',{name:/Cartera lectura QA53/});
 const cashier=page.getByRole('checkbox',{name:/Cajero/});
 await expect(cashier).toBeVisible({timeout:4000});
 await view.setChecked(read);await cashier.setChecked(!read);
 await page.getByRole('button',{name:'Guardar roles'}).click();
 await expect(view).toHaveCount(0,{timeout:6000});
 }
 await assign(true);
 try {
 const other=await browser.newPage({viewport:{width:390,height:820}});
 await other.goto('http://127.0.0.1:5360/account/login?returnUrl=%2Fapp%2Freceivables');
 await other.locator('input[type=email]').fill('cashier@ojunny.test');
 await other.locator('input[type=password]').fill(process.env.QA_PASSWORD_CASHIER);
 await other.getByRole('button',{name:/Iniciar sesi/}).click();
 await expect(other.getByRole('row').filter({hasText:'V-MAIN-000012'})).toContainText('126.75',{timeout:9000});
 await expect(other.getByRole('button',{name:'Abonar'})).toHaveCount(0);
 await expect(other.getByLabel('Importe del abono')).toHaveCount(0);
 await expect(other.getByRole('button',{name:'Revertir cobro'})).toHaveCount(0);
 await expect(other.getByRole('region',{name:'Historial de cobros'})).toHaveCount(0);
 await other.screenshot({path:dir+'readonly.png'});
 await other.close();
 }finally{await assign(false)}
});
