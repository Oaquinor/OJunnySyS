const { test, expect } = require('@playwright/test');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');
const path = require('node:path');

test.use({ video: 'off', trace: 'off', screenshot: 'off', serviceWorkers: 'block', reducedMotion:'reduce' });
test('Terminales · volver a entrar tras cambiar de apartado durante la carga', async ({ page, context, baseURL }) => {
  const route = '/app/pos/registers';
  await context.route(/^https?:/, r => new URL(r.request().url()).origin === new URL(baseURL).origin ? r.continue() : r.abort());
  await openLocalWorkspace(page, baseURL, '/app/sales');
  for (const width of [390,1366]) {
    await page.setViewportSize({width,height:844});
    // La siguiente navegación puede adelantarse a las lecturas del primer circuito.
    await page.goto(route, {waitUntil:'domcontentloaded'});
    await page.goto('/app/sales', {waitUntil:'domcontentloaded'});
    await Promise.all([waitForInteractiveRender(page),page.goto(route)]);
    await expect(page.getByRole('heading',{name:'Terminales configurados',exact:true})).toBeVisible();
    await expect(page.locator('.inline-error')).toHaveCount(0);
    await expect(page.getByText('Cargando terminales…',{exact:true})).toHaveCount(0);
    await expect.poll(() => page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    if (process.env.OJ66_SHOTS) await page.screenshot({path:path.join(process.env.OJ66_SHOTS,'terminales-'+width+'.png'), animations:'disabled',caret:'hide'});
  }
});
