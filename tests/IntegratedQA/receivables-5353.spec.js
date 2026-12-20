const {test,expect}=require('@playwright/test');
const fs=require('fs'),dir=process.env.REPORT_PROOF+'/';
test.skip(process.env.QA_RECEIVABLES_5353 !== '1','Solo esquema de prueba desechable con el usuario Cashier sintético.');
test.describe.configure({mode:'serial'});
test.use({baseURL:'http://127.0.0.1:5353'});
test.beforeEach(async({page})=>{
 await page.addInitScript(()=>{window.print=()=>window.calls=(window.calls||0)+1});
 await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
 await page.locator('input[type=email]').fill('e2e-admin@ojunny.test');
 await page.locator('input[type=password]').fill(process.env.QA_PASSWORD_E2E_ADMIN);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 await expect(page.getByRole('button',{name:/Cinta QA45/}).first()).toBeVisible();
 await page.waitForTimeout(1600);
});


test('baseline',async({page})=>{
 await page.goto('/app/receivables');await page.waitForTimeout(2000);
 for(const width of [1366,390]){
 await page.setViewportSize({width,height:780});
 await page.screenshot({path:dir+'before'+width+'.png'});
 }
});
test('credit',async({page})=>{
 await page.getByRole('button',{name:/Cinta QA45/}).first().click();
 await page.locator('#pos-customer-selection').selectOption({label:'Carlos Méndez'},{timeout:6000});
 await page.locator('#sale-mode').selectOption('True');
 await page.getByLabel('Vencimiento').fill('2027-01-15');
 await page.locator('#pos-checkout').click();
 const dlg=page.getByRole('dialog',{name:/Abre el turno/});
 if(await dlg.waitFor({timeout:3500}).then(()=>true).catch(()=>false)){
 await dlg.getByLabel('Efectivo inicial').fill('500');
 await dlg.getByRole('button',{name:'Abrir turno y cobrar'}).click();
 }
 await page.waitForURL('**/app/receipts/**',{timeout:12000});
 fs.writeFileSync(dir+'saleid.txt',new URL(page.url()).pathname.split('/').pop());
 await expect(page.locator('article.receipt-paper')).toContainText('177.00');
});
test('partial',async({page})=>{
 await page.goto('/app/cash');await page.waitForTimeout(1500);
 await page.getByLabel('Fondo inicial').fill('500',{timeout:5500});
 await page.getByRole('button',{name:'Abrir caja',exact:true}).click();
 await expect(page.getByLabel('Efectivo contado')).toBeVisible({timeout:7000});
 await page.goto('/app/receivables');await page.waitForTimeout(1500);
 const row=page.getByRole('row').filter({hasText:'V-MAIN-000012'});
 await expect(row).toContainText('177.00');
 await row.getByLabel('Medio de cobro').selectOption({label:'Efectivo'});
 await row.getByLabel('Importe del abono').fill('50.25');
 await row.getByRole('button',{name:'Abonar'}).click();
 await expect(page.getByText(/Abono registrado para V-MAIN-000012/)).toBeVisible({timeout:7500});
 await expect(row).toContainText('126.75');
});
test('statement',async({page})=>{
 await page.goto('/app/receivables');await page.waitForTimeout(1500);
 const row=page.getByRole('row').filter({hasText:'V-MAIN-000012'});
 await expect(row).toContainText('126.75',{timeout:6000});
 for(const width of [1366,390]){
 await page.setViewportSize({width,height:780});
 await page.screenshot({path:dir+'after'+width+'.png'});
 expect(await page.evaluate(()=>document.documentElement.scrollWidth)).toBe(width);
 }
 const toggle=page.locator('[aria-controls=module-switcher]');
 await toggle.focus();await page.keyboard.press('Enter');
 await expect(page.locator('#module-switcher')).toBeVisible();
 await page.keyboard.press('Tab');await page.keyboard.press('Escape');
 await expect(toggle).toBeFocused({timeout:4000});
 await row.getByText('Estado de cuenta').click();
 await expect(page).toHaveURL(/customer-statement.*customerId/);
 await expect(page.locator('body')).toContainText('50.25',{timeout:6000});
 await page.screenshot({path:dir+'statement.png',fullPage:true});
 await page.goto('/app/cash');await page.waitForTimeout(1500);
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
 await other.goto('http://127.0.0.1:5353/account/login?returnUrl=%2Fapp%2Freceivables');
 await other.locator('input[type=email]').fill('cashier@ojunny.test');
 await other.locator('input[type=password]').fill(process.env.QA_PASSWORD_CASHIER);
 await other.getByRole('button',{name:/Iniciar sesi/}).click();
 await expect(other.getByRole('row').filter({hasText:'V-MAIN-000012'})).toContainText('126.75',{timeout:9000});
 await expect(other.getByRole('button',{name:'Abonar'})).toHaveCount(0);
 await expect(other.getByLabel('Importe del abono')).toHaveCount(0);
 await other.screenshot({path:dir+'readonly.png'});
 await other.close();
 }finally{await assign(false)}
});
