const { test, expect } = require('@playwright/test');

test('POS muestra cinco artículos y el cobro a la vez en portátil, sin desplazar la orden', async ({ page, baseURL }, info) => {
  test.setTimeout(100000);
  expect(['localhost','127.0.0.1','[::1]']).toContain(new URL(baseURL).hostname);
  await page.setViewportSize({width:1366,height:768});
  await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña', {exact:true}).fill('E2e-local-2026!');
  await page.getByRole('button', {name:'Iniciar sesión'}).click();
  const articles = page.locator('.pos-product-action');
  await expect(articles.first()).toBeVisible({timeout:60000});
  for (const name of ['Café de origen', 'Caja degustación', 'Cold brew clásico', 'Filtro reutilizable', 'Vaso térmico']) {
    await articles.filter({hasText:name}).first().click();
  }
  const rows = page.locator('.pos-order-line');
  await expect(rows).toHaveCount(5);
  for (const [width,height] of [[1366,768],[1280,720],[1440,900]]) {
    await page.setViewportSize({width,height});
    await expect.poll(() => rows.evaluateAll(items => {
      const region = document.querySelector('#pos-order-panel [role="region"]');
      const rect = region.getBoundingClientRect();
      const checkout = document.querySelector('#pos-checkout').getBoundingClientRect();
      return {screen:document.documentElement.scrollWidth <= innerWidth,
        full:items.filter(el => el.getBoundingClientRect().top >= rect.top-1 && el.getBoundingClientRect().bottom <= rect.bottom+1).length,
        checkout:checkout.bottom <= innerHeight && checkout.top >= rect.bottom-1,
        scrolled:region.scrollTop > 0 || scrollY > 0, overflow:region.scrollWidth>region.clientWidth+1};
    }), 'Orden a '+width+' × '+height).toEqual({screen:true,full:5,checkout:true,scrolled:false,overflow:false});
    if(width===1366) await page.screenshot({path:info.outputPath('pos-1366.png'),animations:'disabled'});
  }
  const first=rows.first();
  await first.getByRole('button',{name:/Agregar uno/}).click();
  await expect(first.getByRole('spinbutton',{name:/Cantidad/})).toHaveValue('2');
  await first.getByRole('button',{name:/Quitar uno/}).click();
  await expect(first.getByRole('spinbutton',{name:/Cantidad/})).toHaveValue('1');
  await page.keyboard.press('F3');
  await expect(page.locator('#pos-customer-search')).toBeFocused();
  await page.locator('#pos-customer-selection').selectOption({index:1});
  await expect(rows).toHaveCount(5);
  await page.getByLabel('Forma de venta').scrollIntoViewIfNeeded();
  await expect(page.locator('#pos-checkout')).toBeInViewport();
});
