const {test, expect}=require('@playwright/test');
const {openLocalWorkspace}=require('./local-workspace');
test.use({trace:'off',video:'off',screenshot:'off',serviceWorkers:'block'});
test.describe.configure({timeout:150000});
test('Cabecera móvil reserva el espacio de trabajo y ambos menús conservan el teclado',async({page,baseURL},info)=>{
  const target=new URL(baseURL);
  expect(['127.0.0.1','localhost','[::1]']).toContain(target.hostname);
  await page.context().route(/^https?:/,r=>new URL(r.request().url()).origin===target.origin?r.continue():r.abort());
  await openLocalWorkspace(page,baseURL,'/app');
  const nav=page.locator('#primary-navigation');
  const menu=page.locator('label[for="primary-navigation-toggle"]');
  const input=page.locator('#primary-navigation-toggle');
  const modules=page.getByRole('button',{name:'Módulos',exact:true});
  const switcher=page.locator('#module-switcher');
  const query=switcher.getByRole('searchbox');
  for(const width of [320,375,390,480,600,767,768,1024,1366]){
    await page.setViewportSize({width,height:width<=767?844:900});
    await page.emulateMedia({reducedMotion:width===390?'reduce':'no-preference'});
    await page.evaluate(async()=>{await document.fonts.ready;scrollTo(0,0)});
    const geometry=await page.evaluate(()=>{
      const box=s=>document.querySelector(s).getBoundingClientRect();
      const list=['.workspace-nav-main img','label[for="primary-navigation-toggle"]','.workspace-company-copy strong','.atelier-module-button'].map(box);
      const [brand,menu,company,button]=list;
      return {overflow:document.documentElement.scrollWidth-innerWidth,header:Math.round(box('.workspace-topbar').bottom),
        gaps:[menu.left-brand.right,company.left-menu.right,button.left-company.right],
        company:company.width,buttons:[button.height,menu.height,menu.width,button.width]};
    });
    expect(geometry.overflow).toBeLessThanOrEqual(1);
    if(width<768){
      expect(geometry.header).toBeLessThanOrEqual(66);
      expect(Math.min(...geometry.gaps)).toBeGreaterThanOrEqual(1);
      expect(Math.min(...geometry.buttons)).toBeGreaterThanOrEqual(44);
      expect(geometry.company).toBeGreaterThan(76);
      await expect(nav).toBeHidden();
      await menu.click();
      await expect(nav).toBeVisible();
      await expect(nav.getByRole('link').first()).toBeVisible();
      await input.focus();
      await input.press('Escape');
      await expect(nav).toBeHidden();
      await expect(input).toBeFocused();
    }
    if (width===390 || width===1366 || width===320) {
      await page.evaluate(()=>scrollTo(0,0));
      console.log('Cabecera '+width, JSON.stringify(geometry));
      await page.screenshot({path:info.outputPath('cabecera-'+width+'.png'),animations:'disabled'});
      await page.keyboard.press('Control+k');
      await expect(query).toBeFocused();
      await query.fill('Kardex');
      await expect(switcher.getByRole('link',{name:/Kardex/i}).first()).toBeVisible();
      await expect(switcher.getByRole('status')).toHaveText('1 coincidencia');
      if (width===390) await page.screenshot({path:info.outputPath('menu-kardex-390.png'),animations:'disabled'});
      await query.press('Escape');
      await expect(switcher).toHaveCount(0);
      await expect(modules).toBeFocused();
    }
  }
});
