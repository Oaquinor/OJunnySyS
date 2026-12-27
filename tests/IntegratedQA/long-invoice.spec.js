const {test,expect}=require('@playwright/test');
const fs=require('fs'),dir=process.env.REPORT_PROOF+'/';
test.skip(process.env.QA_LONG_INVOICE !== '1', 'Requiere una factura ficticia de 75 renglones con marcadores ITEM y FIN.');
test.use({baseURL:'http://127.0.0.1:5352'});
test.beforeEach(async({page})=>{
 await page.addInitScript(()=>{window.print=()=>window.calls=(window.calls||0)+1});
 await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
 await page.locator('input[type=email]').fill('e2e-admin@ojunny.test');
 await page.locator('input[type=password]').fill(process.env.QA_PASSWORD_E2E_ADMIN);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 await expect(page.getByRole('button',{name:/Cinta QA45/}).first()).toBeVisible();
 await page.waitForTimeout(1600);
});

test('invoice',async({page})=>{
 await page.goto('/app/sales/invoices/'+fs.readFileSync(dir+'id.txt','utf8').trim()+'/print');
 const doc=page.locator('#invoice-print-document');
 await expect(doc.locator('tbody tr')).toHaveCount(75);
 await page.waitForTimeout(1300);
 await page.locator('summary').filter({hasText:/Configurar página/}).first().click();
 await page.getByLabel('Tamaño de papel').selectOption('A4');
 await page.waitForTimeout(500);
 await doc.screenshot({path:dir+'invoice.png'});
 await page.getByRole('button',{name:/Imprimir .*guardar PDF/}).click();
 await expect.poll(()=>page.evaluate(()=>window.calls)).toBe(1);
 await page.pdf({path:dir+'invoice.pdf',preferCSSPageSize:true,printBackground:true});
});
