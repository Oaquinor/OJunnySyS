const { test, expect } = require('@playwright/test');

test('la identidad OJunnySyS conserva acceso claro en escritorio y móvil', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 960 });
  await page.goto('/account/login');

  await expect(page.locator('link[rel="stylesheet"][href*="ojunnysy-brand.css"]')).toHaveCount(1);
  await expect(page.getByText('GESTIÓN COMERCIAL CONECTADA', { exact: true })).toBeVisible();
  await expect(page.getByText('Tu negocio.', { exact: false })).toBeVisible();
  await expect(page.locator('.account-route-mark')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Bienvenido' })).toBeVisible();

  const desktop = await page.evaluate(() => ({
    pageWidth: document.documentElement.scrollWidth,
    viewportWidth: window.innerWidth,
    layoutColumns: getComputedStyle(document.querySelector('.account-experience')).gridTemplateColumns,
    brandBackground: getComputedStyle(document.querySelector('.account-brand-panel')).backgroundImage
  }));
  expect(desktop.pageWidth).toBeLessThanOrEqual(desktop.viewportWidth);
  expect(desktop.layoutColumns.split(' ').length).toBe(2);
  expect(desktop.brandBackground).toContain('gradient');

  await page.setViewportSize({ width: 390, height: 844 });
  await expect(page.getByRole('heading', { name: 'Bienvenido' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Iniciar sesión' })).toBeVisible();
  const mobile = await page.evaluate(() => ({
    pageWidth: document.documentElement.scrollWidth,
    viewportWidth: window.innerWidth,
    brandVisible: getComputedStyle(document.querySelector('.account-brand-panel')).display !== 'none',
    routeArtVisible: getComputedStyle(document.querySelector('.account-route-mark')).display !== 'none'
  }));
  expect(mobile.pageWidth).toBeLessThanOrEqual(mobile.viewportWidth);
  expect(mobile.brandVisible).toBe(true);
  expect(mobile.routeArtVisible).toBe(false);
});
