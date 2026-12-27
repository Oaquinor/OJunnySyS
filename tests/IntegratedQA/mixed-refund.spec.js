const {test,expect}=require('@playwright/test');
test.describe.configure({mode:'serial'});
test.skip(!process.env.QA_MIXED_SALE, 'Requiere una copia sintética exclusiva con caja cerrada.');
test.use({baseURL:'http://127.0.0.1:5350'});
const path='/app/pos';
const out=process.env.REPORT_PROOF+'/';
async function login(page,user){
 await page.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await page.locator('input[type=email]').fill(user+'@ojunny.test');
 await page.locator('input[type=password]').fill(process.env.QA_PASSWORD_E2E_ADMIN);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 if(user==='cashier'){await expect(page).toHaveURL(/denied/);return;}
 await expect(page).toHaveURL(/pos/);

 await expect(page.getByRole('button',{name:/Cinta QA45/}).first()).toBeVisible();
 await page.waitForTimeout(1600);
}
const fs=require('fs');
test('venta decimal',async({page})=>{
 await page.addInitScript(()=>{window.print=()=>{}});
 await login(page,'e2e-admin');
 expect(fs.existsSync(out+'receipt.txt')).toBe(false);
 const btn=page.getByRole('button',{name:/Cinta QA45/}).first();
 await btn.click();
 const qty=page.getByLabel('Cantidad de Cinta QA45');
 await qty.fill('1.25');await qty.blur();
 await page.getByRole('button',{name:/Dividir pago/}).click();
 const amt=page.getByLabel('Importe del medio de pago');
 await amt.first().fill('150');await amt.first().blur();
 await expect.poll(async()=>Number(await amt.last().inputValue())).toBe(71.25);
 await page.getByLabel('Efectivo entregado').fill('200');
 await expect(page.locator('output').filter({hasText:'Cambio'})).toContainText(/50[.,]00/,{timeout:7000});
 await page.screenshot({path:out+'checkout.png'});
 await page.locator('#pos-checkout').click();
 const dialog=page.getByRole('dialog',{name:/Abre el turno/});
 if(await dialog.isVisible()||await dialog.waitFor({timeout:4000}).then(()=>true).catch(()=>false)){
  await dialog.getByLabel('Efectivo inicial').fill('1000');
  await dialog.getByRole('button',{name:'Abrir turno y cobrar'}).click();
 }
 await page.waitForURL('**/app/receipts/**',{timeout:18000});
 fs.writeFileSync(out+'receipt.txt',new URL(page.url()).pathname);
 
 await page.waitForTimeout(1800);
 await expect(page.locator('article.receipt-paper')).toContainText(/221[.,]25/);
 await page.locator('article.receipt-paper').screenshot({path:out+'ticket.png'});
});
for(const [qty,damaged,amount] of [['0.375',false,'66.38'],['0.125',true,'22.12']]){
 test('retorno '+qty,async({page})=>{
 await login(page,'e2e-admin');
 await page.goto(fs.readFileSync(out+'receipt.txt','utf8'));
 await page.waitForTimeout(1600);
 await page.getByLabel('Cantidad a devolver de Cinta QA45').fill(qty);
 await expect(page.getByText('Crédito estimado:').locator('..')).toContainText(new RegExp(amount.replace('.','[.,]')),{timeout:5000});
 if(damaged)await page.getByLabel('Dañado sin reingreso de Cinta QA45').check();
 await page.getByLabel('Medio de reembolso (solo si el valor ya fue pagado)').selectOption({label:'Efectivo'});
 await page.getByRole('button',{name:'Registrar devolución'}).click();
 await expect(page.getByText('Devolución registrada con su nota de crédito y movimiento contable.')).toBeVisible({timeout:12000});
 await page.reload();
 await expect(page.getByText(damaged?/Dañado · sin reingreso/:/Vendible · reintegrado/).first()).toBeVisible();
 await page.screenshot({path:out+'return'+qty+'.png',fullPage:true});
 });
}
test('informe y CSV',async({page})=>{
 await login(page,'e2e-admin');
 await page.goto('/app/reports/product-profitability');
 await page.waitForTimeout(1400);
 const dates=page.locator('input[type=date]');
 await dates.first().fill(await dates.last().inputValue());await dates.first().blur();
 await page.getByRole('button',{name:'Generar reporte'}).click();
 const row=page.getByRole('row').filter({hasText:'QA-C11-45'});
 await expect(row).toBeVisible();
 await expect(row).toContainText("112.50");await expect(row).toContainText("32.50");console.log(await row.innerText());
 const link=page.getByRole('link',{name:/Descargar CSV/});
 const url=await link.getAttribute('href');
 await page.locator('input[type=date]').first().fill('2020-01-01');
 await page.locator('input[type=date]').first().blur();
 await page.waitForTimeout(500);
 expect(await link.getAttribute('href')).toEqual(url);
 const pending=page.waitForEvent('download',{timeout:12000});await link.click();
 const download=await pending;await download.saveAs(out+'profit.csv');
 const line=fs.readFileSync(out+'profit.csv','utf8').split('\n').find(x=>x.includes('QA-C11-45'));
 console.log(line);
 for(const expected of ['1.25','0.5','0.75','112.50','80.00'])expect(line).toContain(expected);
 await row.screenshot({path:out+'profit.png'});
});

test('arqueo de venta fraccionaria',async({page})=>{
 await login(page,'e2e-admin');
 await page.goto('/app/cash');await page.waitForTimeout(1800);
 const counted=page.getByLabel('Efectivo contado');
 expect(Number(await counted.inputValue())).toBe(1061.50);
 await page.getByRole('button',{name:'Cerrar caja y guardar arqueo'}).click();
 await expect(page.getByText(/Caja cerrada.*0[.,]00/)).toBeVisible();
 await page.screenshot({path:out+'close.png'});
});
