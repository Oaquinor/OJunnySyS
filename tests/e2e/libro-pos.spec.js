const { test, expect } = require('@playwright/test');

test.use({ hasTouch: true, viewport: { width: 320, height: 690 } });

test('POS táctil mantiene los errores de cantidad, el cobro y el foco dentro de la orden', async ({ page, baseURL }, info) => {
  test.setTimeout(95_000);
  test.skip(!baseURL || !['127.0.0.1', 'localhost', '[::1]'].includes(new URL(baseURL).hostname),
    'Solo se usa la empresa de demostración del servidor local de Playwright.');
  await page.goto('/account/login?returnUrl=%2Fapp%2Fpos');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  await page.getByRole('button', { name: 'Iniciar sesión' }).tap();
  // POS uses WebAssembly. The server socket alone does not signal client readiness.
  await expect(page.getByRole('textbox', { name: 'Buscar productos' })).toBeVisible({ timeout: 60_000 });
  const product = page.getByRole('button', { name: /Café de origen · 250 g/ });
  for (const width of [390, 320]) {
    await page.setViewportSize({ width, height: 690 });
    await expect(product).toBeVisible();
    const fit=await product.evaluate(button=>({
      product:button.scrollHeight <= button.clientHeight + 1,
      width:document.documentElement.scrollWidth <= innerWidth,
      controls:[...document.querySelectorAll('.pos-ui-shell > header :is(label, a.button, button)')]
        .filter(control=>control.getClientRects().length).every(control=>control.getBoundingClientRect().height>=44)
    }));
    expect(fit).toEqual({product:true,width:true,controls:true});
  }
  await product.tap();
  const open = page.getByRole('button', { name: 'Ver venta', exact: true });
  await open.tap();
  const order = page.getByRole('complementary', { name: 'Venta actual' });
  const close = order.getByRole('button', { name: 'Cerrar panel de venta' });
  await expect(close).toBeFocused();
  await page.screenshot({path:info.outputPath('pos-320.png'),animations:'disabled'});

  const quantity = order.getByRole('spinbutton', { name: /Cantidad de Café de origen/ });
  for (const button of [close, order.getByRole('button', { name: /Agregar uno de Café/ }),
    order.getByRole('button', { name: /Quitar uno de Café/ })]) {
    await expect(button).toBeVisible();
    const rect = await button.boundingBox();
    expect(Math.min(rect.width, rect.height)).toBeGreaterThanOrEqual(44);
  }
  await quantity.fill('0');
  await quantity.press('Tab');
  const error = page.getByRole('alert').filter({ hasText: 'Indica una cantidad positiva' });
  await expect(error).toHaveCount(1);
  await expect(order.getByRole('alert').filter({ hasText: 'Indica una cantidad positiva' })).toBeInViewport();
  await expect(quantity).toHaveValue('1');

  for (const [width, height] of [[320, 690], [390, 844], [760, 360]]) {
    await page.setViewportSize({ width, height });
    await expect(order.locator('#pos-checkout')).toBeInViewport({ ratio: 1 });
    expect(await order.evaluate(panel => panel.scrollWidth <= panel.clientWidth)).toBe(true);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  }
  await close.tap();
  await expect(open).toBeFocused();
  await expect(order).toBeHidden();
  // No se pulsa Cobrar ni se abre turno. La orden solo vive en el contexto aislado de la prueba.
});
