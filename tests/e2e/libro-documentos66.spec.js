const { test, expect } = require('@playwright/test');
const { newReceipt } = require('./local-receipt');
const { waitForInteractiveRender } = require('./local-workspace');
const path = require('node:path');

test.use({ serviceWorkers: 'block', trace: 'off', screenshot: 'off', video: 'off', reducedMotion: 'reduce' });

test('Ventas · recibo y conduce en una línea con iconos íntegros y acceso por teclado', async ({ page, context, baseURL }) => {
  test.setTimeout(90000);
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(new URL(baseURL).hostname);
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === new URL(baseURL).origin
    ? route.continue() : route.abort());
  const sale = await newReceipt(page, baseURL);
  await Promise.all([waitForInteractiveRender(page), page.goto('/app/sales')]);
  const cell = page.locator('.sale-documents').filter({ has: page.locator('a[href="/app/sales/'+sale.id+'/delivery"]') });
  await expect(cell).toHaveCount(1);
  await expect(page.locator('#sales-search')).toHaveAccessibleName('Número, cliente, vendedor o devolución');
  await expect(page.locator('.sales-filter')).not.toContainText(/\b1 ventas\b/);
  for (const width of [1366,1024,390,320]) {
    await page.setViewportSize({width, height:width > 800 ? 820 : 844});
    await page.evaluate(async () => { await document.fonts.ready; await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))); });
    for (const [name,icon] of [['Ver recibo','receipt'],['Conduce','delivery']]) {
      const link = cell.getByRole('link', {name,exact:true});
      const svg = link.locator('svg[data-oj-icon="'+icon+'"]');
      await expect(svg).toBeVisible();
      const result = await svg.evaluate(element => {
        const rect=element.getBoundingClientRect(), parent=element.closest('a'), b=element.getBBox();
        const range = document.createRange();
        range.selectNodeContents(parent.lastChild);
        const parts = [...range.getClientRects()].filter(box => box.width>0);
        return { lines:parts.length, delta:Math.abs((rect.top+rect.bottom-parts[0].top-parts[0].bottom)/2),
          ink:b.x>=0 && b.y>=0 && b.width+b.x<=24 && b.height+b.y<=24, overflow:document.documentElement.scrollWidth-innerWidth };
      });
      expect(result.lines, name+' '+width).toBe(1);
      expect(result.delta, name+' '+width).toBeLessThanOrEqual(3);
      expect(result.ink).toBe(true);
      expect(result.overflow).toBeLessThanOrEqual(1);
      console.log('DOCUMENTOS',width,icon,JSON.stringify(result));
    }
    if (process.env.OJ66_SHOTS)
      await page.screenshot({path:path.join(process.env.OJ66_SHOTS,'historial-'+width+'.png'), animations:'disabled',caret:'hide'});
  }
  const link=cell.getByRole('link', {name:'Conduce',exact:true});
  await link.press('Enter');
  await expect(page).toHaveURL('/app/sales/'+sale.id+'/delivery');
  await expect(page.locator('article.delivery-paper')).toContainText('Vista previa · sin emitir');
});

test('Flujo de efectivo desde estados financieros valida impresión independiente a 390 px', async ({ page, context, baseURL }) => {
  const { openLocalWorkspace } = require('./local-workspace');
  await context.route(/^https?:/, route => new URL(route.request().url()).origin === new URL(baseURL).origin
    ? route.continue() : route.abort());
  await page.setViewportSize({width:390, height:844});
  await openLocalWorkspace(page, baseURL, '/app/reports/financial-statements');
  const links=page.getByRole('navigation',{name:'Reportes relacionados'});
  await links.getByRole('link',{name:'Flujo de efectivo'}).click();
  await expect(page).toHaveURL('/app/reports/cash-flow');
  const control=page.locator('.report-heading').getByRole('button',{name:'Imprimir',exact:true});
  await expect(control.locator('svg[data-oj-icon="print"]')).toBeVisible();
  const balances=page.locator('dl[aria-label="Saldos y movimientos de caja y bancos"] dd');
  await expect(balances).toHaveCount(4);
  await page.evaluate(() => {
    window.addEventListener('beforeprint', () => document.body.dataset.flujoImpreso='sí', {once:true});
  });
  await control.press('Enter');
  await expect(page.locator('body')).toHaveAttribute('data-flujo-impreso','sí',{timeout:12000});
  await page.emulateMedia({media:'print'});
  await expect(control).toBeHidden();
  await expect(balances.first()).toBeVisible();
});
