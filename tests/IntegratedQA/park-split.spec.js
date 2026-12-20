const {test,expect}=require('@playwright/test');
const fs=require('fs'),dir=process.env.REPORT_PROOF+'/';
test.skip(process.env.QA_PARK_SPLIT !== '1', 'Necesita base sintética desechable, sin ventas en espera ni turno abierto.');
test.describe.configure({mode:'serial'});
test.use({baseURL:'http://127.0.0.1:5351'});
test.beforeEach(async({page})=>{
 await page.addInitScript(()=>{window.print=()=>window.calls=(window.calls||0)+1});
 await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
 await page.locator('input[type=email]').fill('e2e-admin@ojunny.test');
 await page.locator('input[type=password]').fill(process.env.QA_PASSWORD_E2E_ADMIN);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 await expect(page.getByRole('button',{name:/Cinta QA45/}).first()).toBeVisible();
 await page.waitForTimeout(1600);
});
test('park',async({page})=>{
 await page.getByRole('button',{name:/Cinta QA45/}).first().click();
 const qty=page.getByLabel('Cantidad de Cinta QA45'),discount=page.getByLabel('Descuento (%)');
 await qty.fill('1.25');await qty.blur();
 await discount.fill('20');await discount.blur();
 await expect(page.locator('body')).toContainText(/177[.,]00/);
 await page.getByRole('button',{name:'En espera',exact:true}).click();
 await expect(page.getByText(/Venta guardada en espera/)).toBeVisible();
});
test('resume',async({page})=>{
 const list=page.locator('details').filter({hasText:'Ventas en espera'});
 await list.locator('summary').click();
 await list.getByRole('button',{name:'Retomar',exact:true}).first().click();
 await expect(page.getByText('Venta retomada',{exact:true})).toBeVisible();
 await expect(page.getByLabel('Descuento (%)')).toHaveValue(/^20(\.0+)?$/);
 await expect(page.locator('body')).toContainText(/1\.250* × (?:RD\$|DOP)\s*150[.,]00/);
 await expect(page.locator('body')).toContainText(/177[.,]00/);
 await expect(page.getByRole('button',{name:/Dividir pago/})).toBeDisabled();
 await page.getByRole('button',{name:'Confirmo las condiciones de la venta'}).click();
 await page.getByRole('button',{name:/Dividir pago/}).click();
 const amt=page.getByLabel('Importe del medio de pago');
 await amt.first().fill('100');await amt.first().blur();
 await expect.poll(async()=>Number(await amt.last().inputValue())).toBe(77);
 await page.getByLabel('Efectivo entregado').fill('120');
 await page.locator('#pos-checkout').click();
 const dlg=page.getByRole('dialog',{name:/Abre el turno/});
 await dlg.getByLabel('Efectivo inicial').fill('500');
 await dlg.getByRole('button',{name:'Abrir turno y cobrar'}).click();
 await page.waitForURL('**/app/receipts/**');
 fs.writeFileSync(dir+'receipt.txt',new URL(page.url()).pathname);
 await expect(page.locator('article.receipt-paper')).toContainText(/177[.,]00/);
 await page.goto('/app/cash');
 await expect.poll(async()=>Number(await page.getByLabel('Efectivo contado').inputValue())).toBe(600);
});
test('paper',async({page})=>{
 await page.goto(fs.readFileSync(dir+'receipt.txt','utf8'));await page.waitForTimeout(1600);
 await page.locator('summary').filter({hasText:/Configurar página/}).first().click();
 await page.getByText('Cambiar solo esta impresión').click();
 const doc=page.locator('article.receipt-paper');
 for(const [name,format] of [['80','Térmico 80 mm'],['78','Térmico 78 mm'],['roll','Rollo personalizado'],['sheet','Hoja personalizada'],['A4','A4'],['Carta','Carta'],['Legal','Legal']]){
 await page.getByLabel('Tamaño de papel').selectOption(format);
 if(name==='roll'||name==='sheet'){await page.getByLabel('Ancho (mm)').fill(name==='roll'?'76':'130');await page.getByLabel('Ancho (mm)').blur()}
 if(name==='sheet'){await page.getByLabel('Alto (mm)').fill('240');await page.getByLabel('Alto (mm)').blur()}
 if(name==='Legal')await page.getByLabel('Orientación').selectOption('Horizontal');
 await page.getByLabel('Márgenes').selectOption('Normal');
 await page.waitForTimeout(400);
 await expect(page.getByLabel('Márgenes')).toHaveValue('Normal');
 await expect(doc).toContainText(/177[.,]00/);
 expect(await doc.evaluate(el=>el.scrollWidth-el.clientWidth)).toBeLessThanOrEqual(1);
 if(['80','78'].includes(name))await doc.screenshot({path:dir+name+'.png'});
 const c=await page.evaluate(()=>window.calls||0);
 await page.getByRole('button',{name:'Imprimir recibo'}).click();
 await expect.poll(()=>page.evaluate(()=>window.calls)).toBe(c+1);
 console.log(name,await page.locator('#ojunnysy-receipt-page-size').textContent(),await doc.evaluate(el=>[el.clientWidth,el.scrollWidth]));
 await page.pdf({path:dir+name+'.pdf',preferCSSPageSize:true,printBackground:true});
 }
});
