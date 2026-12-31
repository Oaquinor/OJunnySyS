const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { newReceipt, loadReceipt } = require('./local-receipt');

const button = (page, name) => page.getByRole('button',{name,exact:true});
const link = (page, name) => page.getByRole('link',{name,exact:true});
async function navigate(page,name) {
  const href = await link(page,name).getAttribute('href');
  await link(page,name).click();
  await expect(page).toHaveURL(href);
}

async function nativePrint(page, name) {
  await page.evaluate(() => {
    window.printSeen = false;
    addEventListener('beforeprint', () => { window.printSeen = true; }, {once:true});
  });
  await button(page,name).click();
  await expect.poll(()=>page.evaluate(()=>window.printSeen)).toBe(true);
}

// El diálogo del SO no produce un archivo en modo headless. Solo durante esta segunda impresión,
// deja los estilos del helper activos para poder exportarlos con el motor PDF de Chromium.
async function savePdf(page, path) {
  await page.evaluate(() => {
    const print = window.print;
    window.print = () => { window.print = print; window.pdfReady = true; };
    window.pdfReady = false;
  });
  await button(page,'Imprimir o guardar PDF').click();
  await expect.poll(()=>page.evaluate(()=>window.pdfReady)).toBe(true);
  await page.emulateMedia({media:'print'});
  await expect(page.locator('.after-sale-draft')).toBeHidden();
  await expect(page.locator('#after-sale-document h2')).toBeVisible();
  await expect(page.locator('form:visible')).toHaveCount(0);
  await page.pdf({path,preferCSSPageSize:true,printBackground:true});
  await page.evaluate(()=>dispatchEvent(new Event('afterprint')));
  await expect(page.locator('.after-sale-draft')).toBeVisible();
  await expect(page.locator('#after-sale-document h2')).toBeHidden();
  await page.emulateMedia({media:'screen'});
}

async function layouts(page,info,stem) {
  await page.evaluate(()=>document.fonts.ready);
  for (const [width,height] of [[1366,840],[768,1024],[390,844],[320,760]]) {
    await page.setViewportSize({width,height});
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    const paper = page.locator('#after-sale-document');
    await expect.poll(()=>paper.evaluate(el=>el.scrollWidth-el.clientWidth)).toBe(0);
    if ([1366,390].includes(width)) {
      await page.evaluate(()=>scrollTo(0,0));
      await page.screenshot({path: info.outputPath(stem + '-' + width + '.png'),animations:'disabled',fullPage:true});
    }
  }
  await page.setViewportSize({width:1366,height:840});
}

test('Posventa · recibo, garantía por serie y verificación tras devolución parcial', async ({page,baseURL},info)=>{
  test.setTimeout(125000);
  const sale = await newReceipt(page,baseURL,2);
  await loadReceipt(page,sale);
  const quantity = page.getByLabel(/^Cantidad a devolver de Cafetera/);
  await quantity.fill('1');
  await page.getByText('Comparar con otro artículo',{exact:true}).click();
  const replacement = page.getByLabel('Total del reemplazo con impuestos');
  for (const [value,expected] of [['40','más caro'],['30','Mismo precio'],['10','más económico']]) {
    await replacement.fill(value);
    await expect(page.locator('#exchange-preview')).toContainText(expected);
  }
  await quantity.fill('0');
  await expect(page.locator('#exchange-preview')).toHaveCount(0);
  await page.getByText(/^Configurar página ·/).click();
  await button(page,'Cambiar solo esta impresión').click();
  await expect(button(page,'Restaurar formato')).toBeVisible();
  await button(page,'Restaurar formato').click();
  await expect(button(page,'Cambiar solo esta impresión')).toBeVisible();
  await nativePrint(page,'Imprimir recibo');
  await navigate(page,'Certificado de garantía');
  const article = page.locator('#after-sale-document');
  await expect(article).toContainText(sale.number);
  await expect(article).not.toContainText('Muestra');
  await page.getByLabel('Cantidad',{exact:true}).fill('2');
  await page.getByLabel('Serie opcional').fill('DEMO-0542');
  await page.getByLabel('Válida hasta').fill('2029-12-31');
  await page.getByLabel('Cobertura y condiciones').fill('Ejemplo de prueba · Reparación por defectos de fabricación. Presenta el equipo y este certificado en la tienda para solicitar una revisión.');
  await button(page,'Imprimir o guardar PDF').click();
  await expect(page.getByRole('alert').filter({hasText:'una unidad por número de serie'})).toBeVisible();
  await page.getByLabel('Cantidad',{exact:true}).fill('1');
  await page.getByLabel('Cantidad',{exact:true}).press('Tab');
  await expect(article).toContainText('Cantidad 1');
  await nativePrint(page,'Imprimir o guardar PDF');
  await layouts(page,info,'garantia');
  await savePdf(page,info.outputPath('garantia.pdf'));
  const receipt = await (await page.request.get('/api/v1/sales/'+sale.id+'/receipt')).json();
  const response = await page.request.post('/api/v1/sales/'+sale.id+'/returns',{data:{
    idempotencyKey:randomUUID(),registerCode:receipt.registerCode,
    lines:[{saleLineId:receipt.lines[0].saleLineId,quantity:1}]}});
  expect(response.status()).toBe(200);
  await button(page,'Imprimir o guardar PDF').click();
  await expect(page.getByText(/^La venta o su configuración cambió/)).toBeVisible();
  await expect(article).toHaveCount(0);
  await button(page,'Volver a comprobar').click();
  await expect(page.getByLabel('Artículo vendido')).toContainText('1 disp.');
  await link(page,'Volver al recibo').click();
  await expect(page.locator('article.receipt-paper')).toContainText(sale.number);
});

test('Posventa · ticket de regalo desde la factura, sin importes ni comprador', async ({page,baseURL},info)=>{
  test.setTimeout(110000);
  const sale = await newReceipt(page,baseURL,2,true);
  await page.goto('/app/sales/invoices/'+sale.id+'/print');
  await navigate(page,'Ticket de regalo');
  const article = page.locator('#after-sale-document');
  const rows = page.getByRole('spinbutton');
  await expect(rows).toHaveCount(2);
  await button(page,'Imprimir o guardar PDF').click();
  await expect(page.getByText('Elige al menos un artículo para el regalo.')).toBeVisible();
  const first = page.getByRole('spinbutton',{name:/Cafetera/});
  await first.fill('1');
  await first.press('Tab');
  await expect(article).toContainText('Cafetera');
  await expect(article).toContainText(sale.number);
  await expect(article).not.toContainText(/Muestra|IMPORTE|Total|RD\$|DOP|Crédito|Filtro de acero|@example|8095550132/i);
  await expect(page.getByLabel('Incluir nombre del cliente')).toHaveCount(0);
  await nativePrint(page,'Imprimir o guardar PDF');
  await layouts(page,info,'regalo');
  await savePdf(page,info.outputPath('regalo.pdf'));
  await page.getByLabel('Formato de impresión').selectOption('80');
  await expect(article).toHaveClass(/thermal-gift/);
  await expect(article).toContainText('Cafetera');
  await expect(article).not.toContainText(/Muestra|RD\$|DOP|Filtro de acero/);
  await page.screenshot({path:info.outputPath('regalo-termico.png'),animations:'disabled',fullPage:true});
  await savePdf(page,info.outputPath('regalo-termico.pdf'));
  await link(page,'Volver a la factura').click();
  await expect(page).toHaveURL('/app/sales/invoices/'+sale.id+'/print');
  const receipt = await (await page.request.get('/api/v1/sales/'+sale.id+'/receipt')).json();
  expect(receipt.returns ?? []).toHaveLength(0);
  expect(receipt.total).toBe(sale.total);
});
