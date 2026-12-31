const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
test.describe.configure({ timeout: 180_000 });
const key = () => randomUUID().slice(0, 8).toUpperCase();
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const ready = (page, act) => Promise.all([waitForInteractiveRender(page), act()]);
const region = (page, name) => page.getByRole('region', { name, exact: true });

test.beforeEach(async ({ page, baseURL }) => {
  const target = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(target.hostname);
  await page.context().route(/^https?:/, route => new URL(route.request().url()).origin === target.origin
    ? route.continue() : route.abort());
});
test.afterEach(async ({ page }) => { await page.close(); });

async function api(page, path, data, status = 200) {
  const result = await page.request.fetch('/api/v1/' + path, {
    method: data ? 'POST' : 'GET', maxRedirects: 0, data,
  });
  expect(result.status(), path.split('?')[0]).toBe(status);
  if (status !== 204) return result.json();
}
const customer = (page, suffix) => api(page, 'customers', { firstName: 'Ensayo', lastName: suffix,
  email: 'socio-' + suffix.toLowerCase() + '@example.test', phone: '' }, 201);

async function fit(page, scope) {
  for (const width of [1366, 768, 320, 390]) {
    await page.setViewportSize({ width, height: 850 });
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(1);
    await expect.poll(() => scope.evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
  }
}

async function reviewerSession(page, suffix) {
  const name = 'Analista ' + suffix;
  const role = 'Dictamen local ' + suffix;
  const email = 'dictamen-' + suffix.toLowerCase() + '@ojunny.test';
  await api(page, 'users/roles', { name: role, permissions: ['cooperative.read', 'cooperative.loan.review'] }, 201);
  await ready(page, () => page.reload());
  await button(page, 'Agregar usuario').click();
  const invite = page.getByRole('dialog', { name: 'Invitar usuario' });
  await invite.getByLabel('Nombre completo').fill(name);
  await invite.getByLabel('Correo electrónico').fill(email);
  for (const selected of await invite.locator('input[type=checkbox]:checked').all()) await selected.uncheck();
  await invite.getByRole('checkbox', { name: new RegExp('^' + role) }).check();
  await expect(invite.locator('input:checked')).toHaveCount(1);
  await button(invite, 'Enviar invitación').click();
  const pending = page.getByRole('dialog', { name: 'La invitación está pendiente' });
  await button(pending, 'Entendido').waitFor();
  // La URL de aceptación se usa dentro del DOM y nunca se devuelve al proceso de pruebas.
  const local = await pending.evaluate(dialog => {
    const a = dialog.querySelector('a');
    if (!a || a.origin !== location.origin || a.pathname !== '/account/accept-invitation') return false;
    a.click();
    return true;
  });
  expect(local).toBe(true);
  const pass = 'Revisor-' + randomUUID() + '!7';
  await page.getByLabel('Nueva contraseña', { exact: true }).fill(pass);
  await page.getByLabel('Confirma la contraseña', { exact: true }).fill(pass);
  await button(page, 'Guardar contraseña').click();
  await expect(page.getByRole('heading', { name: 'Contraseña actualizada' })).toBeVisible();
  await page.context().clearCookies();
  await page.goto('/account/login?returnUrl=%2Fapp%2Fcooperative');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill(pass);
  await ready(page, () => button(page, 'Iniciar sesión').click());
  await expect(page).toHaveURL('/app/cooperative');
  return name;
}

test('cooperativa permite volver sin dictaminar y registra la revisión de una persona distinta', async ({ page, baseURL }, info) => {
  const env = info.config.webServer?.env;
  test.skip(process.env.OJUNNYSYS_E2E_LOCAL_INVITATIONS !== '1' ||
    !!process.env.OJUNNYSYS_E2E_SMTP_HOST || !!process.env.Email__Smtp__Host ||
    !!env?.Email__Smtp__Host || (env && env.ASPNETCORE_ENVIRONMENT !== 'Development'),
    'Solo empresa desechable en Development con invitación local sin SMTP.');
  await openLocalWorkspace(page, baseURL, '/app/users');
  const suffix = key(), code = 'AF-' + suffix;
  const person = await customer(page, suffix);
  const member = await api(page, 'cooperative/members', { customerId: person.id, code });
  const board = () => api(page, 'cooperative/?search=' + code);
  const drafts = [];
  for (const [choice, status, reason] of [
    ['favorable', 'Dictamen favorable', 'Documentos verificados ' + suffix],
    ['unfavorable', 'Dictamen no favorable', 'Falta soporte ' + suffix],
  ]) {
    const purpose = 'Equipo ' + choice + ' ' + suffix;
    const loan = await api(page, 'cooperative/loans', { requestId: randomUUID(), memberId: member.id,
      purpose, principal: 640, currency: 'DOP' });
    const draft = (await board()).loans.find(x => x.id === loan.id);
    await api(page, 'cooperative/loans/' + loan.id + '/submit', { expectedRevision: draft.revision }, 204);
    drafts.push({ choice, status, reason, purpose, id: loan.id });
  }
  const author = (await board()).currentActorId;
  const name = await reviewerSession(page, suffix);
  const user = await board();
  expect(user.canManage).toBe(false);
  expect(user.canReviewLoan).toBe(true);
  expect(user.currentActorId !== author).toBe(true);
  await button(page.getByRole('navigation', { name: 'Apartados de cooperativa' }), 'Préstamos').click();
  const search = region(page, 'Buscar en cooperativa');
  await search.getByRole('searchbox').fill(code);
  await button(search, 'Buscar registros').click();
  await expect(button(search, 'Buscar registros')).toBeEnabled();
  const form = region(page, 'Dictamen de solicitud de préstamo');
  const decision = form.getByRole('combobox');
  const reasonBox = form.getByLabel('Motivo del dictamen');
  const evidenceBox = form.getByLabel('Referencia del soporte revisado');
  const save = button(form, 'Guardar dictamen definitivo');
  for (const loan of drafts) {
    const article = page.getByRole('article').filter({ hasText: loan.purpose });
    const edit = button(article, 'Registrar dictamen');
    const version = user.loans.find(x => x.id === loan.id).revision;
    const evidence = 'Documento ' + key();
    await expect(article).toContainText('En revisión');
    await expect(button(article, 'Cancelar solicitud')).toHaveCount(0);
    await edit.click();
    await expect(form.getByRole('heading')).toBeFocused();
    await expect(form).toContainText(loan.purpose);
    await expect(form).toContainText(code);
    if (loan.choice === 'favorable') {
      await fit(page, form);
      await decision.selectOption('unfavorable');
      await reasonBox.fill('Borrador descartable');
      await evidenceBox.fill('Borrador');
      await button(form, 'Volver sin dictaminar').click();
      await expect(form).toHaveCount(0);
      await expect(search.getByRole('searchbox')).toHaveValue(code);
      await expect(article).toContainText('En revisión');
      const unchanged = (await board()).loans.find(x => x.id === loan.id);
      expect(unchanged.revision).toBe(version);
      expect(unchanged.reviewedBy ?? null).toBeNull();
      await edit.click();
    }
    await expect(decision).toHaveValue('');
    await expect(reasonBox).toHaveValue('');
    await expect(evidenceBox).toHaveValue('');
    await decision.selectOption(loan.choice);
    await reasonBox.fill(loan.reason);
    await evidenceBox.fill('   ');
    await expect(save).toBeDisabled();
    await evidenceBox.fill(evidence);
    await expect(save).toBeEnabled();
    await save.click();
    await expect(article).toContainText(loan.status);
    await expect(article).toContainText(name);
    await expect(article).toContainText(loan.reason);
    await expect(article).toContainText(evidence);
    await expect(edit).toHaveCount(0);
    const saved = (await board()).loans.find(x => x.id === loan.id);
    expect(saved.revision).toBe(version + 1);
    expect(saved.reviewedBy === user.currentActorId && saved.createdBy === author).toBe(true);
    expect(saved.reviewedAtUtc).toBeTruthy();
    expect(saved.reviewReason).toBe(loan.reason);
    expect(saved.reviewEvidence).toBe(evidence);
  }
});

test('cartera avanza y vuelve con los documentos del corte sin mezclar borradores de abono', async ({ page, baseURL }) => {
  const path = '/app/receivables', suffix = key();
  await openLocalWorkspace(page, baseURL, path);
  const report = n => api(page, 'reports/receivables-aging?pageSize=25&page=' + n);
  const start = await report(1);
  const count = Math.max(1, 26 - start.openInvoices);
  const person = await customer(page, suffix);
  const registers = await api(page, 'pos/registers?includeInactive=false');
  const register = registers.find(x => x.code === 'MAIN') ?? registers[0];
  const product = await api(page, 'products', { sku: 'RE-' + suffix, name: 'Pieza ' + suffix, category: 'Ensayo',
    initialWarehouseId: register.warehouseId, unitPrice: 73, stockOnHand: count, initialUnitCost: 6, taxRateOverride: 0 }, 201);
  const numbers = new Set();
  for (let i = 0; i < count; i++) {
    const invoice = { customerId: person.id, registerCode: register.code, dueDate: start.asOfDate,
      lines: [{ productId: product.id, quantity: 1 }] };
    const preview = await api(page, 'sales/invoices/preview', invoice);
    const sale = await api(page, 'sales/invoices/', { invoice, expectedPricingVersion: preview.pricingVersion,
      idempotencyKey: randomUUID() });
    numbers.add(sale.number);
  }
  expect(numbers.size).toBe(count);
  await ready(page, () => page.reload());
  const pager = page.getByRole('navigation', { name: 'Paginación de cuentas por cobrar' });
  const invoices = region(page, 'Facturas de clientes');
  const previous = button(pager, 'Anterior'), next = button(pager, 'Siguiente');
  const first = await report(1);
  expect(first.openInvoices).toBe(start.openInvoices + count);
  expect(first.totalPages).toBeGreaterThan(1);
  async function verify(data) {
    const low = (data.page - 1) * 25 + 1, high = low + data.items.length - 1;
    await expect(pager).toContainText('Mostrando ' + low + '–' + high + ' de ' + data.openInvoices +
      ' · página ' + data.page + ' de ' + data.totalPages);
    const expected = data.items.map(x => x.number);
    await expect.poll(async () => {
      const seen = await invoices.locator('tbody a[href^="/app/receipts/"]').evaluateAll(links =>
        links.map(link => link.getAttribute('aria-label')));
      return seen.length === expected.length && seen.every((number, index) => number === expected[index]);
    }).toBe(true);
    if (data.page === 1) await expect(previous).toBeDisabled(); else await expect(previous).toBeEnabled();
    if (data.page === data.totalPages) await expect(next).toBeDisabled(); else await expect(next).toBeEnabled();
  }
  await verify(first);
  await fit(page, pager);
  // Solo se escribe una referencia local en la fila de una factura recién emitida. Nunca se pulsa Abonar.
  const own = first.items.find(x => numbers.has(x.number));
  const draft = 'Borrador ' + suffix;
  const reference = number => invoices.getByRole('group', { name: 'Abono de ' + number, exact: true }).getByLabel('Referencia del pago');
  if (own) {
    await reference(own.number).fill(draft);
    await reference(own.number).blur();
  }
  await next.press('Enter');
  const second = await report(2);
  await verify(second);
  expect(second.asOfDate).toBe(first.asOfDate);
  expect(second.totalBalance).toBe(first.totalBalance);
  expect(second.items.some(x => first.items.some(y => y.number === x.number))).toBe(false);
  await expect(invoices.locator('input[aria-label="Referencia del pago"]').first()).toHaveValue('');
  await previous.click();
  await verify(first);
  if (own) await expect(reference(own.number)).toHaveValue(draft);
  // En una semilla con vencimientos más antiguos, localizar también la página propia.
  let current = first;
  while (!current.items.some(x => numbers.has(x.number)) && current.page < current.totalPages) {
    await next.click();
    current = await report(current.page + 1);
    await verify(current);
  }
  const target = current.items.find(x => numbers.has(x.number));
  expect(Boolean(target)).toBe(true);
  expect(target.balanceDue).toBe(target.total);
  if (!own) {
    await reference(target.number).fill(draft);
    await reference(target.number).blur();
    await previous.click();
    await verify(await report(current.page - 1));
    await expect(invoices.locator('input[aria-label="Referencia del pago"]').first()).toHaveValue('');
    await next.click();
    await verify(current);
    await expect(reference(target.number)).toHaveValue(draft);
  }
});
