const { test, expect } = require('@playwright/test');
const { newReceipt, loadReceipt } = require('./local-receipt');
const button = (scope,name) => scope.getByRole('button',{name,exact:true});
const panel = page => page.getByRole('region',{name:'Resumen de la venta'});
const paper = page => page.locator('article.receipt-paper:not(.receipt-preview-paper)');

test.beforeEach(async ({page,baseURL}) => {
  test.setTimeout(120000);
  const {origin,hostname} = new URL(baseURL);
  expect(['localhost','127.0.0.1','[::1]']).toContain(hostname);
  await page.context().route('**/*',route => new URL(route.request().url()).origin === origin
    ? route.continue() : route.abort());
  await page.setViewportSize({width:1366,height:900});
});

async function read(page,sale) {
  const res = await page.request.get('/api/v1/sales/' + sale.id + '/receipt',{maxRedirects:0});
  expect(res.status()).toBe(200);
  return res.json();
}

// Verificar ausencia de opciones DGII en documentos internos no acredita su activación.
async function noFiscalActions(page,path) {
  const res = await page.request.get('/api/v1/' + path + '/electronic-fiscal',{maxRedirects:0});
  expect(res.status()).toBe(404);
  await expect(page.getByRole('link',{name:/Verificar (comprobante|nota) en DGII/})).toHaveCount(0);
  await expect(page.getByRole('button',{name:/^(Imprimir (representación|nota) fiscal|Consultar (estado )?DGII|Verificar TrackId|Buscar TrackId en DGII|Enviar e-CF(34)? a DGII|Preparar e-CF34)$/})).toHaveCount(0);
  await expect(page.locator('.electronic-fiscal-sheet')).toHaveCount(0);
}

async function capture(page,info,width) {
  await page.setViewportSize({width,height:width<768 ? 844 : 900});
  await page.evaluate(async () => { await document.fonts.ready; scrollTo(0,0); });
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(1);
  for (const scope of [paper(page),panel(page),page.locator('#receipt-fiscal'),page.locator('#sale-returns')]) {
    await expect.poll(() => scope.evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
  }
  const options = page.locator('.receipt-column > nav .button, .receipt-settings > div:first-child .button');
  await expect(options).toHaveCount(4);
  const actionSizes = await options.evaluateAll(items => items.map(el => {
    const {width,height} = el.getBoundingClientRect();
    return {width,height,overflow:el.scrollWidth-el.clientWidth};
  }));
  for (const s of actionSizes) {
    expect(s.height).toBeGreaterThanOrEqual(44);
    expect(Math.abs(s.width-actionSizes[0].width)).toBeLessThanOrEqual(1);
    expect(s.overflow).toBeLessThanOrEqual(1);
  }
  await expect(paper(page)).toContainText(/2 uds\.\s+×/);
  await expect(paper(page)).not.toContainText(/2[.,]0000 uds/);
  await expect(paper(page).locator('.receipt-meta')).toContainText(/\d{2}\/\d{2}\/\d{4}/);
  const copy = await paper(page).boundingBox();
  const fiscal = await page.locator('#receipt-fiscal').boundingBox();
  if (width === 1366) expect(copy.x + copy.width).toBeLessThanOrEqual(fiscal.x);
  if (width === 390) expect(copy.y + copy.height).toBeLessThanOrEqual(fiscal.y);
  if (width === 390 || width === 1366)
    await page.screenshot({path:info.outputPath('recibo-' + width + '.png'),animations:'disabled',fullPage:true});
}

test('Recibo · rollo temporal de 58 mm y salida A4 sin cambiar la venta',async ({page,baseURL},info) => {
  const sale = await newReceipt(page,baseURL,2,true);
  await loadReceipt(page,sale);
  const original = await read(page,sale);
  const receipt = paper(page);
  const width = () => receipt.evaluate(el => getComputedStyle(el).getPropertyValue('--receipt-width').trim());
  const initialWidth = await width();
  const summary = page.locator('summary').filter({hasText:/Configurar página/});
  const format = page.getByRole('combobox',{name:'Tamaño de papel',exact:true});
  await test.step('A0490 A0491 · Cambiar únicamente la vista del recibo', async () => {
    await summary.press('Enter');
    await button(page,'Cambiar solo esta impresión').click();
    await format.selectOption('Térmico 58 mm');
    await expect.poll(width).toBe('58mm');
    await expect(summary).toContainText('58 mm');
    await summary.press('Enter');
    await expect(format).toBeHidden();
    for (const size of [320,390,768,1366]) await capture(page,info,size);
  });
  await test.step('A0489 · Comprobar ancho y privacidad de los dos PDF',async () => {
    // Interceptar solo el diálogo local. Se conserva la regla @page del ERP hasta afterprint.
    await page.evaluate(() => {
      window.paperEvents = [];
      window.print = () => window.paperEvents.push(document.querySelector('#ojunnysy-receipt-page-size')?.textContent);
    });
    for (const [index,mm] of [58,210].entries()) {
      if (index === 1) {
        await summary.click();
        await format.selectOption('A4');
        await expect.poll(width).toBe('210mm');
      }
      await button(page,'Imprimir recibo').click();
      await expect.poll(() => page.evaluate(i => window.paperEvents[i],index)).toContain('size: ' + mm + 'mm');
      await page.emulateMedia({media:'print'});
      await expect(receipt).toBeVisible();
      await expect(receipt).toContainText(sale.number);
      await expect(page.locator('.receipt-brief')).toBeHidden();
      await expect(page.locator('#sale-returns')).toBeHidden();
      await expect(page.locator('#receipt-fiscal')).toBeHidden();
      const pdf = await page.pdf({path:info.outputPath('recibo-' + mm + 'mm.pdf'),preferCSSPageSize:true});
      const box = pdf.toString('latin1').match(/\/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]/);
      expect(box).toBeTruthy();
      expect(Math.abs(Number(box[1]) * 25.4 / 72 - mm)).toBeLessThan(0.5);
      if (mm===210) expect(Math.abs(Number(box[2]) * 25.4 / 72 - 297)).toBeLessThan(0.5);
      await page.evaluate(() => dispatchEvent(new Event('afterprint')));
      await page.emulateMedia({media:'screen'});
    }
  });
  await test.step('A0492 · Restaurar el ancho inicial y comprobar la operación', async () => {
    await button(page,'Restaurar formato').click();
    await expect(button(page,'Cambiar solo esta impresión')).toBeVisible();
    await expect.poll(width).toBe(initialWidth);
    await expect(page.locator('#ojunnysy-receipt-page-size')).toHaveCount(0);
    expect(await read(page,sale)).toEqual(original);
  });
});

test('Recibo · saltar entre secciones y devolver sin documento electrónico',async ({page,baseURL}) => {
  const sale = await newReceipt(page,baseURL,2,true);
  await loadReceipt(page,sale);
  await page.setViewportSize({width:390,height:844});
  const summary = panel(page);
  await expect(summary).toContainText(sale.number);
  await expect(summary).toContainText('RD$70.00');
  await noFiscalActions(page,'sales/' + sale.id);
  const returns = page.locator('#sale-returns');
  const qty = returns.getByLabel(/^Cantidad a devolver de Cafetera/);
  await button(summary,'Ir a devoluciones').press('Enter');
  await expect(returns).toBeFocused();
  await qty.fill('1');
  await button(summary,'Ir a e-CF').press('Enter');
  await expect(page.locator('#receipt-fiscal')).toBeFocused();
  await button(summary,'Ir a devoluciones').press('Space');
  await expect(returns).toBeFocused();
  await expect(qty).toHaveValue('1');
  await expect(returns).toContainText(/Crédito estimado.*30[.,]00/);
  await test.step('A0502 · La nota interna no habilita una transmisión electrónica', async () => {
    await button(returns,'Registrar devolución').click();
    await expect(summary).toContainText(/Notas de crédito\s*1/);
    const result = await read(page,sale);
    expect(result).toMatchObject({total:70,balanceDue:40,returns:[{total:30,receivableCredit:30,refundAmount:0}]});
    await expect(summary).toContainText('RD$70.00');
    await expect(summary).not.toContainText(/Saldo pendiente|RD\$40\.00/);
    await expect(paper(page)).not.toContainText(/Saldo pendiente/);
    const [note] = result.returns;
    await expect(returns.getByRole('group',{name:'Nota de crédito ' + note.number})).toBeVisible();
    await noFiscalActions(page,'returns/' + note.id);
    await noFiscalActions(page,'sales/' + sale.id);
  });
});
