const { test, expect } = require('@playwright/test');
const path = require('node:path');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

const routes = [
  ['P003', '/app/accounting'],
  ['P004', '/app/accounting/periods'],
  ['P005', '/app/document-retention'],
  ['P006', '/app/audit'],
  ['P008', '/app/banking'],
  ['P009', '/app/accounting/budgets'],
  ['P010', '/app/cash'],
  ['P011', '/app/reports/cash-flow'],
  ['P012', '/app/cooperative'],
  ['P013', '/app/reports/cost-centers'],
  ['P014', '/app/accounting/cost-centers'],
  ['P015', '/app/crm'],
  ['P016', '/app/settings/custom-fields'],
  ['P017', '/app/customer-advances'],
  ['P019', '/app/crm/segments'],
  ['P020', '/app/reports/customer-statement'],
  ['P021', '/app/customers'],
  ['P023', '/app/settings/electronic-certification'],
  ['P024', '/app/settings/electronic-sequences'],
  ['P025', '/app/settings/electronic-invoicing'],
  ['P027', '/app/expenses'],
  ['P028', '/app/reports/financial-statements'],
  ['P029', '/app/settings/fiscal-sequences'],
  ['P030', '/app/accounting/fixed-assets'],
  ['P031', '/app'],
  ['P032', '/app/fiscal/incoming'],
  ['P033', '/app/inventory/adjustments'],
  ['P034', '/app/inventory/kardex'],
  ['P035', '/app/inventory/production'],
  ['P037', '/app/payables'],
  ['P038', '/app/settings/payments'],
  ['P039', '/app/hr/payroll'],
  ['P041', '/app/pos/registers'],
  ['P042', '/app/products/prices'],
  ['P043', '/app/products/import'],
  ['P044', '/app/reports/product-profitability'],
  ['P045', '/app/products'],
  ['P046', '/app/properties'],
  ['P048', '/app/purchase-requests'],
  ['P049', '/app/purchases'],
  ['P051', '/app/receivables'],
  ['P052', '/app/restaurant/recipes'],
  ['P053', '/app/hr/recruitment'],
  ['P054', '/app/expenses/recurring'],
  ['P055', '/app/reports/designer'],
  ['P056', '/app/reports/history'],
  ['P057', '/app/reports'],
  ['P058', '/app/restaurant'],
  ['P059', '/app/sales'],
  ['P060', '/app/sales/invoices/new'],
  ['P063', '/app/sales/quotes'],
  ['P064', '/app/settings'],
  ['P065', '/app/supplier-advances'],
  ['P066', '/app/purchase-credit-notes'],
  ['P067', '/app/purchase-invoices'],
  ['P068', '/app/reports/supplier-statement'],
  ['P069', '/app/suppliers'],
  ['P070', '/app/settings/taxes'],
  ['P071', '/app/training'],
  ['P072', '/app/users'],
  ['P074', '/app/inventory/warehouses'],
  ['P075', '/app/workshop'],
  ['P076', '/app/workspace'],
  ['P077', '/app/accounting/annual-close'],
  ['P078', '/account/change-password'],
  ['P080', '/account/forgot-password'],
  ['P081', '/account/login'],
  ['P085', '/account/register'],
  ['P087', '/account/resend-confirmation'],
  ['P089', '/account/tenant-unavailable'],
  ['P090', '/'],
  ['P091', '/platform/billing'],
  ['P092', '/platform/tenants'],
  ['P093', '/app/workspace/billing'],
  ['P096', '/account/denied'],
  ['P097', '/offline.html'],
  ['N001', '/app/crm/agenda'],
];

test.use({ serviceWorkers: 'block', trace: 'off', screenshot: 'off', video: 'off', reducedMotion: 'reduce' });
test('Inspección SVG por familia y ancho · lecturas de la empresa local', async ({ page, context, baseURL }) => {
  test.skip(!process.env.OJ66_SHOTS || !/^http:\/\/127\.0\.0\.1:\d+$/.test(baseURL), 'Solo en la instancia local.');
  test.setTimeout(640000);
  await context.route(/^https?:/, r => new URL(r.request().url()).origin === baseURL ? r.continue() : r.abort());
  for (const signedIn of [false, true]) {
    if (signedIn) await openLocalWorkspace(page, baseURL, '/app');
    for (const [id, url] of routes) {
      if ((url.startsWith('/app') || url.startsWith('/platform') || id === 'P078') !== signedIn) continue;
      const hydration = ['P003','P010','P039','P045','P049','P053','P055','P058','P060','P069','N001'].includes(id);
      const [, response] = await Promise.all([
        hydration ? waitForInteractiveRender(page) : Promise.resolve(),
        page.goto(url, { waitUntil: 'load' }),
      ]);
      const landed = new URL(page.url()).pathname === url;
      if (!landed || !response.ok()) {
        console.log('OMITIDA', id, response.status(), landed ? 'http' : 'redirección');
        continue;
      }
      if (id === 'P055') await expect(page.locator('#designer-tools nav button').first()).toBeVisible();
      for (const width of [1366, 390, 320]) {
        await page.setViewportSize({ width, height: width === 1366 ? 820 : 844 });
        await page.evaluate(async () => {
          await document.fonts.ready;
          await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
        });
        const row = await page.evaluate(() => {
          const shown = e => e.getClientRects().length !== 0 && getComputedStyle(e).visibility !== 'hidden';
          const icons = [...document.querySelectorAll('svg[data-oj-icon]')].filter(shown);
          const invalid = [];
          for (const icon of icons) {
            const rect = icon.getBoundingClientRect();
            const named = icon.getAttribute('role') === 'img' && icon.getAttribute('aria-label')?.trim();
            if (!icon.dataset.ojIcon || icon.querySelector('[data-unknown-icon]') ||
                (!named && icon.getAttribute('aria-hidden') !== 'true') || icon.tabIndex >= 0 ||
                icon.getAttribute('focusable') !== 'false' || Math.min(rect.width,rect.height)<8 ||
                Math.abs(rect.width - rect.height)>1 || Math.max(rect.width,rect.height)>64) {
              invalid.push([icon.dataset.ojIcon,rect.width,rect.height]);
            }
          }
          return { total: icons.length, keys: [...new Set(icons.map(x=>x.dataset.ojIcon))].sort(),
            invalid, overflow: document.documentElement.scrollWidth - innerWidth,
            alerts: [...document.querySelectorAll('[role="alert"]')].filter(shown).length };
        });
        console.log('ICONOS', id, width, JSON.stringify(row));
        expect.soft(row.invalid, id + ' ' + width).toEqual([]);
        expect.soft(row.overflow, id + ' ' + width).toBeLessThanOrEqual(1);
        if ((width !== 320 || id === 'P055') && ['P003','P039','P045','P049','P053','P055','P058','P060','P069','P092','N001'].includes(id))
          await page.screenshot({ path: path.join(process.env.OJ66_SHOTS, id+'-'+width+'.png'), animations: 'disabled', caret: 'hide' });
      }
    }
  }
});
