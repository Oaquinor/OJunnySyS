const { test, expect } = require('@playwright/test');
const { openLocalWorkspace } = require('./local-workspace');

// Solo la empresa sintética local que prepara el runner de Playwright.
// Estos recorridos consultan, filtran o descartan cambios locales sin guardar.
const button = (root, name) => root.getByRole('button', { name, exact: true });
const link = (root, name) => root.getByRole('link', { name, exact: true });
const nav = (page, name) => page.getByRole('navigation', { name, exact: true });
async function switchView(menu, name) {
  const target = button(menu, name);
  await target.click();
  await expect(target).toHaveAttribute('aria-pressed', 'true');
  await expect(target).toBeEnabled();
}

test('cooperativa conserva la búsqueda entre apartados y permite limpiarla al volver', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/cooperative');
  const tabs = nav(page, 'Apartados de cooperativa');
  const form = page.getByRole('region', { name: 'Buscar en cooperativa' });
  const query = form.getByRole('searchbox');
  await expect(button(tabs, 'Afiliados')).toHaveAttribute('aria-pressed', 'true');
  await query.fill('QA32-sin-coincidencias-97c24');
  await button(form, 'Buscar registros').click(); // A0130
  await expect(page.getByText(/No hay afiliados en esta página/)).toBeVisible();
  for (const [tab, label] of [
    ['Cuentas', 'Código de cuenta, banco o afiliado'],
    ['Movimientos', 'Referencia o código de cuenta'],
    ['Préstamos', 'Propósito, nombre o código de afiliado'],
    ['Afiliados', 'Buscar por nombre o código'],
  ]) {
    await switchView(tabs, tab); // A0134
    await expect(query).toHaveAccessibleName(label);
    await expect(query).toHaveValue('QA32-sin-coincidencias-97c24');
  }
  await button(form, 'Limpiar búsqueda').click(); // A0131
  await expect(query).toHaveValue('');
  await button(page, 'Actualizar').click(); // A0129
  await expect(query).toBeEnabled();
  await expect(nav(page, 'Páginas de cooperativa')).toContainText('Página 1');
});

test('reclutamiento abre el informe, la solicitud y el perfil sin crear expedientes', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/hr/recruitment');
  const report = page.locator('summary').filter({ hasText: 'Informe de selección' });
  await report.click(); // A0543
  const vacancy = page.getByLabel('Vacante del informe');
  await expect(vacancy).toBeVisible();
  await button(page, 'Limpiar filtros del informe').click();
  await expect(vacancy.locator('option:checked')).toHaveText('Todas las vacantes');
  await report.press('Enter');
  await expect(vacancy).toBeHidden();
  const staffing = page.locator('#staffing-requests');
  const request = staffing.locator('summary').filter({ hasText: 'Nueva solicitud' });
  await request.click(); // A0698
  await expect(staffing.getByLabel('Responsable de selección')).toBeVisible();
  await request.click();
  await expect(staffing.getByLabel('Responsable de selección')).toBeHidden();
  const jobs = page.locator('#recruitment-positions');
  const profile = jobs.locator('summary').filter({ hasText: 'Perfil del puesto' });
  await profile.click(); // A0540
  const objective = jobs.getByLabel('Objetivo del puesto');
  await objective.fill('Texto temporal de verificación');
  await profile.click();
  await expect(objective).toBeHidden();
  await profile.click();
  await expect(objective).toHaveValue('Texto temporal de verificación');
  await objective.fill('');
  await profile.click();
  await button(jobs, 'Actualizar').click(); // A0529
  await expect(button(jobs, 'Actualizar')).toBeEnabled();
  await expect(jobs.getByRole('heading', { name: 'Vacantes', exact: true })).toBeVisible();
});

test('restaurante alterna mesas y caja y vuelve de una búsqueda sin productos', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/restaurant');
  const tabs = nav(page, 'Vistas de restaurante');
  const search = page.getByRole('searchbox', { name: 'Nombre o código', exact: true });
  await search.fill('QA32-producto-inexistente-97c24');
  await button(page, 'Buscar').click(); // A0618
  await expect(page.getByText(/Sin productos disponibles en esta búsqueda/)).toBeVisible();
  await search.fill('');
  await button(page, 'Buscar').click();
  await switchView(tabs, 'Caja'); // A0614
  await expect(search).toBeHidden();
  await expect(page.getByRole('heading', { name: /^Cuentas abiertas/ })).toBeVisible();
  await button(page, 'Actualizar mesas').click(); // A0612
  await switchView(tabs, 'Mesero / mesas');
  await expect(search).toHaveValue('');
  await expect(page.getByRole('heading', { name: 'Nueva comanda' })).toBeVisible();
});

test('Kardex descarta un intervalo inválido y permite ir a ajustes y regresar', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/inventory/kardex');
  const filters = page.getByRole('region', { name: 'Filtros del Kardex' });
  const from = filters.getByLabel('Desde');
  const to = filters.getByLabel('Hasta');
  await to.fill('2025-04-10');
  await from.fill('2025-04-11');
  await from.blur();
  await expect(filters.getByRole('alert')).toContainText('La fecha inicial supera la final');
  await expect(button(filters, 'Consultar')).toBeDisabled();
  await from.fill('2025-04-10');
  await from.blur();
  await expect(filters.getByRole('alert')).toHaveCount(0);
  await page.locator('summary[aria-label="Herramientas del reporte"]').click();
  const tools = nav(page, 'Herramientas del reporte');
  await expect(tools).toBeVisible();
  const adjustments = link(tools, 'Ajustes');
  await expect(adjustments).toHaveAttribute('href', '/app/inventory/adjustments');
  await adjustments.click(); // A0351
  await expect(page).toHaveURL(/\/app\/inventory\/adjustments$/);
  await link(page, 'Ver Kardex').click(); // A0346
  await expect(page).toHaveURL(/\/app\/inventory\/kardex$/);
  await expect(filters).toBeVisible();
});

test('contabilidad añade y retira una línea y comprueba la partida doble sin publicar', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/accounting');
  const tabs = nav(page, 'Secciones de contabilidad');
  const entry = page.locator('#asiento');
  await link(tabs, 'Nuevo asiento').click(); // A0063
  await expect(entry).toBeFocused();
  await button(entry, 'Agregar línea').click(); // A0071
  await expect(entry.getByLabel('Cuenta de línea 3')).toBeVisible();
  await entry.getByLabel('Débito de línea 1').fill('24');
  await expect(entry.getByRole('status')).toContainText('Diferencia');
  await entry.getByLabel('Crédito de línea 2').fill('24');
  await expect(entry.getByRole('status')).toHaveText('Cuadrado');
  await button(entry, 'Eliminar línea 3').click(); // A0070
  await expect(entry.getByLabel('Cuenta de línea 3')).toHaveCount(0);
  await expect(button(entry, 'Eliminar línea 1')).toBeDisabled();
  for (const [name, id] of [['Libro diario', 'diario'], ['Balance de comprobación', 'balance'],
    ['Catálogo de cuentas', 'catalogo'], ['Nuevo asiento', 'asiento']]) {
    await link(tabs, name).click(); // A0064 A0065 A0062 A0063
    await expect(page.locator('#' + id)).toBeFocused();
  }
  await expect(entry.getByRole('status')).toHaveText('Cuadrado');
  await expect(entry.getByLabel('Débito de línea 1')).toHaveValue('24');
  await expect(entry.getByLabel('Crédito de línea 2')).toHaveValue('24');
});

test('estados financieros conserva el corte al cambiar de sección y aplica la consulta', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/reports/financial-statements');
  const period = page.getByRole('region', { name: 'Período del informe' });
  const tabs = nav(page, 'En este informe');
  await expect(period.getByRole('status')).toContainText('Período aplicado');
  await period.getByLabel('Desde').fill('2025-04-01');
  await period.getByLabel('Hasta / corte').fill('2025-04-30');
  await period.getByLabel('Hasta / corte').blur();
  await expect(period.getByRole('status')).toContainText('Filtros sin aplicar');
  for (const [name, id] of [['Estado de situación financiera', 'situacion'], ['Estado de resultados', 'resultados']]) {
    await link(tabs, name).click(); // A0300 A0299
    await expect(page.locator('#' + id)).toBeFocused();
    await expect(period.getByLabel('Hasta / corte')).toHaveValue('2025-04-30');
  }
  await button(period, 'Actualizar estados').click(); // A0302
  await expect(period.getByRole('status')).toContainText('Período aplicado del 01/04/2025 al 30/04/2025');
  await expect(period.getByRole('status')).not.toContainText('Filtros sin aplicar');
});
