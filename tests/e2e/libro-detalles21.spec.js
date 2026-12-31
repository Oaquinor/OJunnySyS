const { openLocalWorkspace } = require('./local-workspace');
const { test, expect } = require('@playwright/test');

test('impresión financiera usa la moneda activa y excluye el menú y los filtros', async ({page,baseURL}) => {
  await openLocalWorkspace(page,baseURL,'/app/reports/financial-statements');
  const print=page.getByRole('button',{name:'Imprimir',exact:true});
  await expect(print).toBeVisible();
  await expect(page.locator('#resultados')).not.toContainText('_currencyCode');
  await expect(page.locator('#resultados')).toContainText('RD$');
  for (const width of [1366,390,320]) {
    await page.setViewportSize({ width, height: 840 });
    const issues = await page.locator('.report-heading .button:visible').evaluateAll(buttons =>
      buttons.filter(el => !el.querySelector('svg') || el.offsetHeight < 44 || el.scrollWidth > el.clientWidth + 2)
        .map(el => el.textContent.trim()));
    expect(issues).toEqual([]);
    await expect(print).toBeVisible();
  }
  await page.evaluate(()=>{window.printCount=0;window.print=()=>{window.printCount++};});
  await print.click();
  await expect.poll(()=>page.evaluate(()=>window.printCount)).toBe(1);
  await page.emulateMedia({media:'print'});
  await expect(page.locator('.report-imprint')).toBeVisible();
  await expect(page.locator('.report-heading h1')).toBeVisible();
  await expect(page.locator('.workspace-topbar')).toBeHidden();
  await expect(page.locator('.workspace-page-actions')).toBeHidden();
  await expect(page.getByRole('button',{name:'Actualizar estados'})).toHaveCount(0);
});
