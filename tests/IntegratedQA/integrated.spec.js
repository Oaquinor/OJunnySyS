const {test,expect}=require('@playwright/test');
const path='/app/purchases';
const run=Date.now().toString().slice(-7);
const job='Coordinación de almacén '+run, name='Persona Ficticia '+run, email='prueba'+run+'@example.test';
const out=process.env.REPORT_PROOF+'/';
async function login(page,user){
 await page.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await page.locator('input[type=email]').fill(user+'@ojunny.test');
 await page.locator('input[type=password]').fill(process.env['QA_PASSWORD_'+user.replaceAll('-','_').toUpperCase()]);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 if(user==='cashier'){await expect(page).toHaveURL(/denied/);return;}
 await expect(page).toHaveURL(/purchases/);
 await expect(page.locator('#purchase-supplier-search')).toBeVisible();
 await page.waitForTimeout(1800);
}


test('cajero sin compras',async({page})=>await login(page,'cashier'));
test('recepciones y exceso',async({page})=>{
 await page.setViewportSize({width:1366,height:768});
 await login(page,'e2e-admin');
 for(const [ref,qty,remaining,width] of [['QA45-A','2.5','0.5',1366],['QA45-B','1.25','0.75',390]]){
  await page.setViewportSize({width,height:800});
  const row=page.getByRole('row').filter({hasText:ref});
  const input=row.getByLabel('Cantidad a recibir');
  const btn=row.getByRole('button',{name:'Recibir'});
  await expect(input).toBeVisible();
  if(Number(await input.inputValue())!==Number(remaining)){
   await input.fill(qty);
   await btn.dblclick();
   await expect(page.getByText(/Recepción guardada/)).toBeVisible({timeout:12000});
  }
  await page.reload();
  await expect(row).toContainText('Parcial');
  await page.waitForTimeout(1300);
  expect(Number(await input.inputValue())).toBe(Number(remaining));
  await input.scrollIntoViewIfNeeded();
  await page.screenshot({path:out+ref+'.png',fullPage:true});
  expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBe(true);
 }
 const row=page.getByRole('row').filter({hasText:'QA45-B'});
 for(const [q,err] of [['0.75001',/cuatro decimales/],['1',/supera lo ordenado/]]){
  await row.getByLabel('Cantidad a recibir').fill(q);
  await row.getByRole('button',{name:'Recibir'}).click();
  await expect(page.getByText(err)).toBeVisible({timeout:5000});
 }
});
test('segunda empresa aislada',async({page})=>{
 await login(page,'segunda');
 await expect(page.getByText('Proveedor QA45')).toHaveCount(0);
 await page.goto('/app/inventory/adjustments');
 await expect(page.getByText('Primero configura un almacén activo.')).toBeVisible();
 await expect(page.getByText('No hay ajustes registrados')).toBeVisible();
 await expect(page.locator('option').filter({hasText:'QA-C11-45'})).toHaveCount(0);
});
test('conteo conciliado',async({page})=>{
 await login(page,'e2e-admin');
 await page.goto('/app/inventory/adjustments');
 await expect(page.getByText('Nuevo ajuste')).toBeVisible();
 if(await page.getByText('QA45 conteo verificado').count()){await expect(page.getByText('QA45 conteo verificado')).toHaveCount(1);return;}
 const form=page.locator('form').filter({hasText:'Cuenta de contrapartida'});
 await expect(form).toBeVisible();
 await page.waitForTimeout(1500);
 const selects=form.locator('select');
 await selects.first().selectOption('0');
 const prod=selects.nth(2).locator('option').filter({hasText:'QA-C11-45'});
 await expect(prod).toBeAttached();
 await selects.nth(2).selectOption(await prod.getAttribute('value'));
 await expect(form).toContainText(/3[.,]75/);
 await form.getByLabel(/Cantidad contada/).fill('3.625');
 const account=selects.last().locator('option').filter({hasText:'6000'});
 await selects.last().selectOption(await account.getAttribute('value'));
 await form.locator('textarea').fill('QA45 conteo verificado');
 await form.getByRole('button',{name:'Conciliar conteo'}).click();
 await expect(page.getByText(/Diferencia: -0[.,]125/)).toBeVisible({timeout:10000});
 await page.reload();
 await expect(page.getByText('QA45 conteo verificado')).toBeVisible();
 await page.screenshot({path:out+'count.png',fullPage:true});
});
test('trasladar tras conteo',async({page})=>{
 await login(page,'e2e-admin');
 await page.goto('/app/inventory/warehouses');await expect(page.getByPlaceholder('NORTE',{exact:true})).toBeVisible();await page.waitForTimeout(1800);
 if(!await page.getByRole('cell',{name:'C11QA'}).count()){
 await page.getByPlaceholder('NORTE',{exact:true}).fill('C11QA');
 await page.getByPlaceholder('Almacén Norte').fill('Destino C11');
 await page.getByRole('button',{name:'Crear almacén'}).click();
 await expect(page.getByRole('cell',{name:'C11QA'})).toBeVisible();
 }
 const f=page.locator('form').filter({hasText:'Confirmar traslado'});
 await f.locator('select').nth(1).selectOption({label:'Destino C11'});
 const prod=f.locator('select').last();
 await expect(prod.locator('option').nth(1)).toBeAttached();
 
 const opt=prod.locator('option').filter({hasText:/QA-C11-45.*3[.,]625/});await expect(opt).toBeAttached();await prod.selectOption(await opt.getAttribute('value'));
 await f.locator('input[type=number]').fill('0.8125');
 await f.getByPlaceholder(/Traspaso/).fill('QA-5347');
 await f.getByRole('button',{name:'Confirmar traslado'}).dblclick();
 await expect(page.getByText(/Traslado QA-5347: origen/)).toBeVisible({timeout:9000});
 await page.screenshot({path:out+'transfer.png',fullPage:true});
 await page.reload();
 await expect(page.getByPlaceholder('NORTE',{exact:true})).toBeVisible();
});

