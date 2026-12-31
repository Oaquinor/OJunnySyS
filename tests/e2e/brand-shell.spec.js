const { test, expect } = require('@playwright/test');

test('identidad autenticada mantiene shell, módulos y submenús usables a 390 y 1440 px', async ({ browser }, testInfo) => {
  test.setTimeout(90_000);

  for (const viewport of [
    { name: 'mobile', width: 390, height: 844 },
    { name: 'desktop', width: 1440, height: 900 }
  ]) {
    const context = await browser.newContext({
      viewport: { width: viewport.width, height: viewport.height },
      baseURL: process.env.OJUNNYSYS_E2E_BASE_URL || 'http://127.0.0.1:5162'
    });
    const page = await context.newPage();
    await page.goto('/account/login?returnUrl=%2Fapp');
    await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
    await page.getByLabel('Contraseña').fill('E2e-local-2026!');
    const interactive = waitForInteractiveRender(page);
    await page.getByRole('button', { name: 'Iniciar sesión' }).click();
    await interactive;
    await page.waitForURL(/\/app(?:\?.*)?$/);
    await waitForInteractiveShell(page);
    await expect(page.getByRole('heading', { name: 'Resumen del negocio', exact: true })).toBeVisible();
    await expect(page.getByText('ESPACIO DE TRABAJO', { exact: true })).toBeVisible();
    await expect(page.getByText('GESTIÓN CONECTADA', { exact: true })).toBeVisible();

    const warningTone = await page.evaluate(() => {
      const probe = document.createElement('span');
      probe.className = 'status-pill status-warning';
      probe.textContent = 'Pendiente';
      document.body.append(probe);
      const style = getComputedStyle(probe);
      // Canvas converts CSS Color 4 (e.g. oklch()) to display sRGB.
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = 1;
      const ctx = canvas.getContext('2d');
      const rgb = value => {
        ctx.clearRect(0, 0, 1, 1);
        ctx.fillStyle = value;
        ctx.fillRect(0, 0, 1, 1);
        return [...ctx.getImageData(0, 0, 1, 1).data.slice(0, 3)];
      };
      const result = { background: rgb(style.backgroundColor), color: rgb(style.color) };
      probe.remove();
      return result;
    });
    // Semantic amber: a pale warm surface and a deep warm foreground.
    // This avoids coupling the test to a particular Tailwind generation.
    const [br, bg, bb] = warningTone.background;
    const [fr, fg, fb] = warningTone.color;
    expect(br).toBeGreaterThanOrEqual(240);
    expect(bg).toBeGreaterThanOrEqual(220);
    expect(br).toBeGreaterThanOrEqual(bg);
    expect(bg - bb).toBeGreaterThanOrEqual(8);
    expect(fr - fg).toBeGreaterThanOrEqual(35);
    expect(fg - fb).toBeGreaterThanOrEqual(15);
    expect(contrastRatio(warningTone.color, warningTone.background)).toBeGreaterThanOrEqual(4.5);

    const pageWidth = await page.evaluate(() => document.documentElement.scrollWidth);
    expect(pageWidth, `sin desbordamiento horizontal en ${viewport.name}`).toBeLessThanOrEqual(viewport.width);

    const primaryNav = page.locator('#primary-navigation');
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
    await expect(moduleSwitcher).toBeHidden();
    // The POS WASM shell loads after the route changes; wait for it before checking its navigation.
    await expect(page.locator('.pos-ui-shell')).toBeVisible({ timeout: 15_000 });
    await expect(page.locator('#primary-navigation')).toContainText('VENTAS Y CAJA', { timeout: 15_000 });
    await expect(page.getByRole('heading', { name: 'Punto de venta' })).toBeVisible();
    await expect(page.locator('.pos-ui-shell > header')).toHaveCSS('background-color', 'rgb(16, 47, 40)');
    await expect(page.getByLabel('Buscar productos')).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(viewport.width);

    if (viewport.width < 768 && !(await primaryNav.isVisible())) await mobileMenu.click();
    await expect(primaryNav).toBeVisible();
    await expect(primaryNav.getByRole('link', { name: 'Restaurante', exact: true })).toBeVisible();

    await page.screenshot({
      path: testInfo.outputPath(`ojunny-${viewport.name}-pos.png`),
      fullPage: true
    });

    await moduleToggle.click();
    await expect(moduleSwitcher).toBeVisible();
    const managementInteractive = waitForInteractiveRender(page);
    await moduleSwitcher.getByRole('link', { name: /Gestión comercial/ }).click();
    await managementInteractive;
    await page.waitForURL(/\/app$/);
    await expect(moduleSwitcher).toBeHidden();
    await expect(page.locator('#primary-navigation')).toContainText('GESTIÓN COMERCIAL');
    await waitForInteractiveShell(page);
    if (viewport.width < 768 && !(await primaryNav.isVisible())) await mobileMenu.click();
    const productsGroup = primaryNav.locator('details', { hasText: 'Productos e inventario' });
    await expect(productsGroup).toBeVisible();
    if (!(await productsGroup.evaluate(element => element.open))) await productsGroup.locator('summary').click();
    const productsLink = productsGroup.getByRole('link', { name: 'Productos', exact: true });
    await expect(productsLink).toBeVisible();
    await productsLink.click();
    await page.waitForURL(/\/app\/products$/);
    await waitForInteractiveShell(page);
    await expect(page.getByRole('heading', { name: 'Productos', exact: true })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(viewport.width);

    await expect(primaryNav).toContainText('GESTIÓN COMERCIAL');
    if (viewport.width < 768 && !(await primaryNav.isVisible())) await mobileMenu.click();
    await expect(primaryNav).toBeVisible();
    await expect(primaryNav.getByRole('link', { name: 'Productos', exact: true })).toHaveAttribute('aria-current', 'page');
    const currentProduct = primaryNav.getByRole('link', { name: 'Productos', exact: true })
      .and(page.locator('.workspace-atelier a.is-current[aria-current="page"]'));
    // The Atelier navigation uses dark text on a light surface. Wait for both transition endpoints.
    await expect(currentProduct).toHaveCSS('color', 'rgb(24, 78, 60)');
    await expect(currentProduct).toHaveCSS('background-color', 'rgb(233, 241, 236)');
    const [foreground, surface] = await currentProduct.evaluate(element => {
      const style = getComputedStyle(element);
      return [style.color, style.backgroundColor].map(color => color.match(/\d+/g).map(Number));
    });
    expect(contrastRatio(foreground, surface)).toBeGreaterThanOrEqual(4.5);
    const sidebarOverflow = await page.locator('.workspace-sidebar').evaluate(element => ({
      x: getComputedStyle(element).overflowX,
      y: getComputedStyle(element).overflowY,
      excess: element.scrollWidth - element.clientWidth
    }));
    // CSS Overflow §3.1 computes clip as hidden when the other axis scrolls.
    const scrolls = ['auto', 'scroll'].includes(sidebarOverflow.y);
    expect(sidebarOverflow.x).toBe(scrolls ? 'hidden' : 'clip');
    expect(sidebarOverflow.excess).toBeLessThanOrEqual(1);
    expect(['auto','scroll','visible']).toContain(sidebarOverflow.y);
    await expect(currentProduct).toBeInViewport();

    await page.screenshot({
      path: testInfo.outputPath(`ojunny-${viewport.name}-products.png`),
      fullPage: true
    });

    await context.close();
  }
});

function contrastRatio(foreground, background) {
  const luminance = value => {
    const channels = value.map(channel => channel / 255);
    const linear = channels.map(channel => channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4);
    return 0.2126 * linear[0] + 0.7152 * linear[1] + 0.0722 * linear[2];
  };
  const values = [luminance(foreground), luminance(background)].sort((a, b) => b - a);
  return (values[0] + 0.05) / (values[1] + 0.05);
}

async function waitForInteractiveShell(page) {
  await expect(page.locator('.workspace-shell')).toBeVisible();
  await expect(page.locator('#blazor-error-ui')).toBeHidden();
  await expect(page.locator('body')).not.toContainText('An unhandled error has occurred');
}

// Mirrors the established navigation.spec.js hydration boundary.
function waitForInteractiveRender(page) {
  return new Promise((resolve, reject) => {
    const timeout = setTimeout(() => finish(new Error('Blazor no completó el render interactivo.')), 15_000);
    const onWebSocket = socket => {
      if (!socket.url().includes('/_blazor')) return;
      socket.on('framereceived', frame => {
        if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
      });
    };
    const finish = error => {
      clearTimeout(timeout);
      page.off('websocket', onWebSocket);
      if (error) reject(error);
      else resolve();
    };
    page.on('websocket', onWebSocket);
  });
}

// The launcher searches the real permission-aware navigation catalog and restores focus.
test('workspace launcher searches actual routes and works with the keyboard', async ({ page }) => {
  await page.goto('/account/login?returnUrl=%2Fapp');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  const interactive = waitForInteractiveRender(page);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await interactive;
  await page.waitForURL(/\/app(?:\?.*)?$/);
  await waitForInteractiveShell(page);
  const toggle = page.getByRole('button', { name: 'Módulos', exact: true });
  await toggle.click();
  const search = page.getByRole('searchbox', { name: 'Buscar pantallas' });
  await expect(search).toBeFocused();
  await search.fill('ordenes compra');
  const menu = page.getByRole('navigation', { name: 'Cambiar de módulo' });
  await expect(menu.getByRole('link', { name: /Órdenes de compra/ })).toHaveAttribute('href', '/app/purchases');
  await search.fill('zzzzsinresultados');
  await expect(menu.getByText('No encontramos pantallas', { exact: false })).toBeVisible();
  await search.press('Escape');
  await expect(menu).toBeHidden();
  await expect(toggle).toBeFocused();
});
