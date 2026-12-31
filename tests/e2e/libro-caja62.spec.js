const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const combo = (scope, name) => scope.getByRole('combobox', { name, exact: true });
const key = () => randomUUID().slice(0, 8).toUpperCase();
const money = x => new RegExp('(?:^|[^0-9])' + x.toFixed(2).replace('.', '[.,]') + '(?![0-9])');
const web = (page, path) => Promise.all([waitForInteractiveRender(page), page.goto(path)]);
const mobile = { width: 390, height: 844 };

test.beforeEach(async ({ page, baseURL }) => {
  test.setTimeout(150_000);
  const local = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(local.hostname);
  await page.context().route(/^https?:/, route =>
    new URL(route.request().url()).origin === local.origin ? route.continue() : route.abort());
  await page.setViewportSize({ width: 1366, height: 900 });
  await openLocalWorkspace(page, baseURL, '/app/sales');
});

async function api(page, path, data, status = data ? 201 : 200) {
  const res = await page.request.fetch('/api/v1/' + path, {
    method: data ? 'POST' : 'GET', data, maxRedirects: 0,
  });
  expect(res.status(), path).toBe(status);
  return JSON.parse((await res.text()).trim() || 'null');
}

async function pos(page) {
  await page.goto('/app/pos');
  await expect(page.locator('#pos-search')).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('#pos-search')).toBeEnabled();
  await expect(page.locator('#pos-register')).toBeEnabled();
}

async function capture(page, info, file) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  await page.screenshot({ path: info.outputPath(file), animations: 'disabled' });
}

test('Caja · abrir turno propio y conciliar entrada y retiro con el diario', async ({ page }, info) => {
  const suffix = key();
  const warehouseId = (await api(page, 'pos/registers')).find(r => r.code === 'MAIN').warehouseId;
  const terminal = await api(page, 'pos/registers', { code: 'C' + suffix, name: 'Caja ensayo ' + suffix, warehouseId });
  const session = () => api(page, 'cash/session?registerCode=' + terminal.code);
  expect(await session()).toBeNull();
  await web(page, '/app/cash');
  const register = combo(page, 'Terminal');
  await register.selectOption(terminal.code);
  const closed = page.locator('[data-cash-terminal="' + terminal.code + '"]');
  await closed.getByLabel('Fondo inicial').fill('100');
  await button(closed, 'Abrir caja').click();
  await expect(page.getByText('Turno abierto · ' + terminal.code, { exact: true })).toBeVisible();
  const opened = await session();
  expect(opened).toMatchObject({ registerCode: terminal.code, openingFloat: 100, expectedCash: 100, movements: [] });
  const form = page.getByRole('region', { name: 'Movimiento de caja', exact: true });
  const expected = page.locator('dl[aria-label="Arqueo del turno"] dt').filter({ hasText: 'Efectivo esperado' }).locator('..').locator('dd');
  const rows = page.getByRole('region', { name: 'Movimientos del turno' }).locator('tbody tr');
  const actions = [
    { kind: 'CashIn', title: 'Entrada', account: '4100', amount: 25.50, balance: 125.50, memo: 'Ingreso ensayo ' + suffix },
    { kind: 'CashOut', title: 'Retiro', account: '6000', amount: 10.25, balance: 115.25, memo: 'Mensajería ensayo ' + suffix },
  ];
  try {
    await expect(expected).toContainText(money(100));
    await form.getByLabel('Motivo').fill('Borrador de este terminal');
    await form.getByLabel('Importe').fill('75');
    await register.selectOption('');
    await expect(button(page, 'Abrir caja')).toBeDisabled();
    await expect(register).toBeEnabled();
    await register.selectOption(terminal.code);
    await expect(form.getByLabel('Motivo')).toHaveValue('');
    await expect(form.getByLabel('Importe')).toHaveValue(/^0([.]0+)?$/);
    const cashMethod = await combo(form, 'Cuenta de efectivo').inputValue();
    expect(cashMethod).not.toMatch(/^00000000-/);
    for (const [i, step] of actions.entries()) {
      if (i) await page.setViewportSize(mobile);
      await combo(form, 'Tipo').selectOption(step.kind);
      await form.getByLabel('Importe').fill(String(step.amount));
      const contra = combo(form, 'Contrapartida contable');
      const choice = contra.locator('option').filter({ hasText: new RegExp('^\\s*' + step.account + ' ') });
      await contra.selectOption(await choice.getAttribute('value'));
      await form.getByLabel('Motivo').fill(step.memo);
      await expect(form.locator('output')).toContainText(money(step.balance));
      expect((await session()).movements).toHaveLength(i);
      await form.scrollIntoViewIfNeeded();
      await capture(page, info, i ? 'caja-390.png' : 'caja-1366.png');
      await button(form, 'Registrar movimiento').click();
      const row = rows.filter({ hasText: step.memo });
      await expect(row).toHaveCount(1);
      await expect(row).toContainText(step.title);
      await expect(row).toContainText(money(step.amount));
      await expect(expected).toContainText(money(step.balance));
      await expect(form.getByLabel('Motivo')).toHaveValue('');
      await expect(combo(form, 'Cuenta de efectivo')).toHaveValue(cashMethod);
      const current = await session();
      expect(current).toMatchObject({ id: opened.id, expectedCash: step.balance, cashIn: 25.50, cashOut: i ? 10.25 : 0 });
      expect(current.movements).toHaveLength(i + 1);
      const posted = current.movements.find(m => m.description === step.memo);
      expect(posted).toMatchObject({ amount: step.amount, userId: opened.openedByUserId });
      await expect(row).toContainText(posted.number);
    }
    await web(page, '/app/accounting');
    for (const step of actions) {
      const entry = page.locator('details[id^="journal-"]').filter({ hasText: step.title + ' de caja · ' + terminal.code });
      await expect(entry).toHaveCount(1);
      await entry.locator('summary').click();
      const lines = entry.locator('tbody tr').filter({ hasText: step.memo });
      await expect(lines).toHaveCount(2);
      const debit = step.kind === 'CashIn' ? 3 : 4;
      const account = new RegExp('^\\s*' + step.account + ' ');
      await expect(lines.filter({ hasText: account }).locator('td').nth(7 - debit)).toContainText(money(step.amount));
      await expect(lines.filter({ hasNotText: account }).locator('td').nth(debit)).toContainText(money(step.amount));
    }
  } finally {
    // Cerrar exclusivamente el turno recién abierto por el ensayo.
    const own = await session();
    if (own?.id === opened.id) {
      const closedShift = await api(page, 'cash/sessions/' + own.id + '/close', { countedCash: own.expectedCash }, 200);
      expect(closedShift.difference).toBe(0);
    }
  }
});

test('POS · reintentar la página fallida y volver al grupo anterior sin perder el cliente', async ({ page }) => {
  const suffix = key();
  const created = [];
  try {
    for (let i = 0; i < 26; i++) {
      const n = String(i).padStart(2, '0');
      created.push(await api(page, 'customers', {
        firstName: 'Cliente POS ' + n, lastName: suffix,
        email: 'caja-' + suffix + '-' + n + '@ojunny.test', phone: '82955600' + n,
      }));
    }
    await pos(page);
    const lookup = page.getByRole('group', { name: 'Selección de cliente' });
    const search = lookup.locator('#pos-customer-search');
    const selection = lookup.locator('#pos-customer-selection');
    const options = selection.locator('option:not([value=""])');
    const values = () => options.evaluateAll(items => items.map(item => item.value));
    const second = url => url.pathname === '/api/v1/pos/client/customers' &&
      url.searchParams.get('search') === suffix && url.searchParams.get('page') === '2';
    // Únicamente la primera respuesta de la segunda página se interrumpe.
    await page.route(second, route => route.fulfill({ status: 503, json: {} }), { times: 1 });
    await search.fill(suffix);
    await expect(lookup.getByRole('status')).toHaveText('26 clientes · página 1 de 2');
    await expect(options).toHaveCount(25);
    const first = await values();
    const remaining = created.map(c => c.id).filter(id => !first.includes(id));
    expect(remaining).toHaveLength(1);
    await selection.selectOption(first[0]);
    await expect(selection).toHaveValue(first[0]);
    await button(lookup, 'Siguiente').click();
    await expect(lookup.getByRole('alert')).toContainText('No se pudieron buscar los clientes');
    await expect(lookup.getByRole('status')).toHaveText('Página 2 sin actualizar');
    expect(await values()).toEqual([first[0]]);
    await expect(button(lookup, 'Anterior')).toBeDisabled();
    const retried = page.waitForResponse(res => second(new URL(res.url())) && res.ok());
    await button(lookup, 'Reintentar').press('Enter');
    const response = await retried;
    expect((await response.json()).items.map(c => c.id)).toEqual(remaining);
    await expect(lookup.getByRole('status')).toHaveText('26 clientes · página 2 de 2');
    await expect(lookup.getByRole('alert')).toHaveCount(0);
    await expect(search).toBeFocused();
    await expect(selection).toHaveValue(first[0]);
    expect((await values()).sort()).toEqual([first[0], remaining[0]].sort());
    await button(lookup, 'Anterior').click();
    await expect(lookup.getByRole('status')).toHaveText('26 clientes · página 1 de 2');
    await expect(button(lookup, 'Anterior')).toBeDisabled();
    await expect(search).toHaveValue(suffix);
    await expect(selection).toHaveValue(first[0]);
    expect(await values()).toEqual(first);
  } finally {
    for (const row of created) {
      const removed = await page.request.delete('/api/v1/customers/' + row.id + '?expectedRevision=' + row.revision, { maxRedirects: 0 });
      expect(removed.ok()).toBeTruthy();
    }
  }
});

async function destination(page, scope, name, path, title) {
  const link = scope.getByRole('link', { name, exact: true });
  await expect(link).toHaveAttribute('target', '_blank');
  await expect(link).toHaveAttribute('rel', /noopener/);
  const [tab] = await Promise.all([page.context().waitForEvent('page'), link.click()]);
  await expect(tab).toHaveURL(new URL(path, page.url()).href);
  await expect(tab.getByRole('heading', { name: title, exact: true })).toBeVisible();
  expect(await tab.evaluate(() => window.opener === null)).toBe(true);
  return tab;
}

test('POS · abrir el diseñador y la configuración completa sin guardar el borrador de impresión', async ({ page }, info) => {
  await pos(page);
  const initial = await api(page, 'pos/client/business-settings');
  const designer = await destination(page, page, 'Diseñar impresión', '/app/reports/designer', 'Diseñador de documentos');
  await expect(designer.locator('#designer-paper')).toBeVisible();
  await expect(designer.getByLabel('Nombre del diseño')).toBeVisible();
  await designer.close();
  await expect(page).toHaveURL('/app/pos');
  await page.setViewportSize(mobile);
  await button(page, 'Impresión rápida').click();
  const dialog = page.getByRole('dialog', { name: 'Impresión rápida' });
  await dialog.getByLabel('Ancho del papel').selectOption('58');
  const left = dialog.getByLabel('Margen izquierdo (mm)');
  await left.fill('11');
  await expect(dialog.getByRole('alert')).toContainText('0 a 10');
  await expect(button(dialog, 'Guardar opciones')).toBeDisabled();
  await left.fill('3');
  await dialog.getByLabel('Margen derecho (mm)').fill('2');
  await expect(dialog.locator('output')).toContainText('Área imprimible 53 mm');
  await expect(button(dialog, 'Guardar opciones')).toBeEnabled();
  const draft = 'Borrador local ' + key();
  await dialog.getByLabel('Mensaje al pie').fill(draft);
  await capture(page, info, 'impresion-390.png');
  const settings = await destination(page, dialog, 'Configuración completa', '/app/settings', 'Empresa y POS');
  await expect(settings.locator('#receipt-identity')).toBeVisible();
  await expect(settings.getByLabel('Ancho de papel')).toHaveValue(String(initial.receiptPaperWidthMm));
  await settings.close();
  await expect(dialog.getByLabel('Mensaje al pie')).toHaveValue(draft);
  await expect(dialog.locator('output')).toContainText('Área imprimible 53 mm');
  await button(dialog, 'Cerrar impresión rápida').click();
  await expect(page.locator('#pos-print-open')).toBeFocused();
  expect(await api(page, 'pos/client/business-settings')).toMatchObject({
    receiptPaperWidthMm: initial.receiptPaperWidthMm, receiptFooter: initial.receiptFooter,
    receiptMarginLeftMm: initial.receiptMarginLeftMm, receiptMarginRightMm: initial.receiptMarginRightMm,
  });
});
