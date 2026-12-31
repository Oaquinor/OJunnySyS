const { test, expect } = require('@playwright/test');
const { openLocalWorkspace } = require('./local-workspace');

test('diseñador mantiene los mandos de edición al cambiar el zoom del papel', async ({page,baseURL}) => {
  await openLocalWorkspace(page, baseURL, '/app/reports/designer');
  const paper = page.locator('.report-designer-page');
  const zoom = page.getByRole('slider', { name: /Zoom/i });
  const handles = paper.locator('[data-designer-drag-handle],[data-designer-resize-handle]');
  await expect(handles.first()).toBeVisible();
  for (const name of ['Reportes operativos', 'Cuentas por cobrar']) {
    const link = page.getByRole('main').first().getByRole('link', {name,exact:true}).first();
    await expect(link.locator('svg[aria-hidden="true"]')).toBeVisible();
  }
  for (const width of [320,390,768,1366]) {
    await page.setViewportSize({width,height:850});
    for (const [key,expected] of [['Home',0.5], ['End',1.1]]) {
      await zoom.press(key);
      await zoom.press('Tab');
      await expect.poll(() => paper.evaluate(el => Number(getComputedStyle(el).zoom))).toBe(expected);
      const result = await handles.evaluateAll(nodes => ({
        count:nodes.length,
        min:Math.min(...nodes.map(e=>{const {width,height}=e.getBoundingClientRect();return Math.min(width,height)})),
        overflow:document.documentElement.scrollWidth-innerWidth
      }));
      expect(result.count).toBeGreaterThanOrEqual(2);
      expect(result.min).toBeGreaterThanOrEqual((width<1024?44:32)-0.5);
      expect(result.overflow).toBeLessThanOrEqual(1);
    }
  }
  await page.getByRole('button',{name:'Centro de reportes',exact:true}).click();
  await expect(page.getByRole('button',{name:'Volver al editor',exact:true}).first()).toBeVisible();
  await page.getByRole('button',{name:'Volver al editor',exact:true}).first().click();
  await expect(handles.first()).toBeVisible();
});

test('el acceso móvil al lienzo preserva los cambios y permite volver a la paleta', async ({page,baseURL}) => {
  await page.setViewportSize({width:390,height:844});
  await openLocalWorkspace(page,baseURL,'/app/reports/designer');
  const elements = page.locator('.report-designer-element');
  await expect(elements.first()).toBeVisible();
  const before = await elements.count();
  await page.locator('[data-report-component]').filter({hasText:'Texto'}).click();
  await expect(elements).toHaveCount(before+1);
  const nav = page.getByRole('navigation',{name:'Ir a una sección del diseñador'});
  for (const [name,target] of [['Lienzo','#designer-paper'],['Ajustes','#designer-options'],['Elementos','#designer-tools']]) {
    await nav.getByRole('link',{name,exact:true}).click();
    await expect(page.locator(target)).toBeFocused();
    await expect(page.locator(target)).toBeInViewport();
    await expect(nav).toBeInViewport();
    await expect(elements).toHaveCount(before+1);
  }
  await expect(page.locator('[data-report-component] svg')).toHaveCount(await page.locator('[data-report-component]').count());
  await expect(page.getByRole('button',{name:'Componentes',exact:true})).toHaveAttribute('aria-pressed','true');
});
