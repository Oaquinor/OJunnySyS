const { test, expect } = require('@playwright/test');

test('identidad autenticada mantiene shell, módulos y submenús usables a 390 y 1440 px', async ({ page }, testInfo) => {
  test.setTimeout(90_000);

  for (const viewport of [
    { name: 'mobile', width: 390, height: 844 },
    { name: 'desktop', width: 1440, height: 900 }
  ]) {
    await page.setViewportSize({ width: viewport.width, height: viewport.height });
    await page.goto('/account/login?returnUrl=%2Fapp');
    await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
    await page.getByLabel('Contraseña').fill('E2e-local-2026!');
    await page.getByRole('button', { name: 'Iniciar sesión' }).click();
    await page.waitForURL(/\/app(?:\?.*)?$/);
    await waitForInteractiveShell(page);
    await expect(page.getByRole('heading', { name: 'Resumen del negocio', exact: true })).toBeVisible();
    await expect(page.getByText('ESPACIO DE TRABAJO', { exact: true })).toBeVisible();
    await expect(page.getByText('GESTIÓN CONECTADA', { exact: true })).toBeVisible();

    const pageWidth = await page.evaluate(() => document.documentElement.scrollWidth);
    expect(pageWidth, `sin desbordamiento horizontal en ${viewport.name}`).toBeLessThanOrEqual(viewport.width);

    const primaryNav = page.getByRole('navigation', { name: 'Navegación principal' });
    const mobileMenu = page.locator('label[for="primary-navigation-toggle"]');
    if (viewport.width < 768) {
      await expect(mobileMenu).toBeVisible();
      await expect(primaryNav).toBeHidden();
      await mobileMenu.click();
      await expect(page.getByRole('checkbox', { name: 'Mostrar menú' })).toBeChecked();
      await expect(primaryNav).toBeVisible();
    } else {
      await expect(mobileMenu).toBeHidden();
      await expect(primaryNav).toBeVisible();
    }

    const moduleToggle = page.getByRole('button', { name: /Módulos/ });
    await moduleToggle.click();
    const moduleSwitcher = page.getByRole('navigation', { name: 'Cambiar de módulo' });
    await expect(moduleSwitcher).toBeVisible();
    await moduleSwitcher.getByRole('link', { name: /Ventas y caja/ }).click();
    await page.waitForURL(/\/app\/pos$/);
    await waitForInteractiveShell(page);
    await expect(page.getByRole('heading', { name: 'Punto de venta' })).toBeVisible();
    await expect(page.getByLabel('Buscar productos')).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(viewport.width);

    if (viewport.width < 768) {
      await expect(primaryNav).toBeVisible();
      const salesGroup = primaryNav.locator('details').filter({ has: primaryNav.getByText('Caja y terminales', { exact: true }) });
      await expect(salesGroup).toBeVisible();
      await salesGroup.locator('summary').click();
      await expect(salesGroup.getByRole('link', { name: 'Restaurante', exact: true })).toBeVisible();
    }

    await page.screenshot({
      path: testInfo.outputPath(`ojunny-${viewport.name}-pos.png`),
      fullPage: true
    });

    await moduleToggle.click();
    await expect(moduleSwitcher).toBeVisible();
    await moduleSwitcher.getByRole('link', { name: /Gestión comercial/ }).click();
    await page.waitForURL(/\/app$/);
    await waitForInteractiveShell(page);
    const productsGroup = primaryNav.locator('details').filter({ has: primaryNav.getByText('Productos e inventario', { exact: true }) });
    await expect(productsGroup).toBeVisible();
    await productsGroup.locator('summary').click();
    const productsLink = productsGroup.getByRole('link', { name: 'Productos', exact: true });
    await expect(productsLink).toBeVisible();
    await productsLink.click();
    await page.waitForURL(/\/app\/products$/);
    await waitForInteractiveShell(page);
    await expect(page.getByRole('heading', { name: 'Productos', exact: true })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(viewport.width);

    const activeLinkColor = await primaryNav.locator('a.is-current').evaluate(element => getComputedStyle(element).color);
    expect(activeLinkColor).toBe('rgb(255, 255, 255)');
    const sidebarOverflow = await page.locator('.workspace-sidebar').evaluate(element => ({
      x: getComputedStyle(element).overflowX,
      y: getComputedStyle(element).overflowY
    }));
    expect(sidebarOverflow.x).toBe('clip');
    expect(sidebarOverflow.y).not.toBe('hidden');

    await page.screenshot({
      path: testInfo.outputPath(`ojunny-${viewport.name}-products.png`),
      fullPage: true
    });

    // A fresh authenticated principal per viewport keeps the navigation state independent.
    await page.request.post('/account/logout');
  }
});

async function waitForInteractiveShell(page) {
  await expect(page.locator('.workspace-shell')).toBeVisible();
  await expect(page.locator('#blazor-error-ui')).toBeHidden();
  await expect(page.locator('body')).not.toContainText('An unhandled error has occurred');
}
