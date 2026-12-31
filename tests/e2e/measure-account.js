const {expect} = require('@playwright/test');
const fs = require('node:fs');
const path = require('node:path');

// Do not retain query strings, form values or invitation links.
async function measureAccount(page, state) {
  const route = new URL(page.url());
  expect(route.pathname).toMatch(/^\/account\//);
  const initial = page.viewportSize();
  const row = {state, target:route.pathname, widths:{}, shortTargets:{}};
  await expect(page.locator('main h1')).toHaveCount(1);
  await expect(page.locator('meta[name=referrer]')).toHaveAttribute('content','no-referrer');
  row.heading = await page.locator('main h1').innerText();
  const out = process.env.OJUNNYSYS_ACCOUNT_EVIDENCE;
  const capture = out && route.hostname==='127.0.0.1' && /^P\d{3}$/.test(state);
  if (capture) fs.mkdirSync(out,{recursive:true});
  for (const width of [320,390,768,1440]) {
    await page.setViewportSize({width,height:width<768?844:960});
    await page.evaluate(()=>document.fonts.ready);
    const sizes = await page.evaluate(()=>({
      width: document.documentElement.scrollWidth - innerWidth,
      css: getComputedStyle(document.querySelector('.account-form-stage')).display==='grid',
      short: Array.from(document.querySelectorAll('main a, main button, main input:not([type=hidden]):not([type=checkbox])'))
        .filter(n=>n.getClientRects().length && n.getBoundingClientRect().height < 43.9).length
    }));
    row.widths[width]=sizes.width;
    row.shortTargets[width]=sizes.short;
    row.css=sizes.css;
    if (capture && width===390 && !await page.locator('a[href*="token=" i]').count()) {
      await page.screenshot({path:path.join(out,state+'.png'),animations:'disabled', fullPage:true,
        mask:[page.locator('input:not([type=hidden]):not([type=checkbox])')],maskColor:'#e4ebe8'});
    }
  }
  if (initial) await page.setViewportSize(initial);
  if (capture) fs.writeFileSync(path.join(out,state+'.json'),JSON.stringify(row,null,2));
  expect(row.css).toBe(true);
  expect(Object.values(row.widths)).toEqual([0,0,0,0]);
}
module.exports={measureAccount};
