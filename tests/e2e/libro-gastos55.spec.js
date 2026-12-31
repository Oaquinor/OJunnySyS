const { randomUUID } = require('node:crypto');
const { test, expect } = require('@playwright/test');
const { openLocalWorkspace } = require('./local-workspace');

const expenses = '/app/expenses';
const recurring = expenses + '/recurring';
const code = () => randomUUID().slice(0, 8);
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const link = (scope, name) => scope.getByRole('link', { name, exact: true });
const section = (page, name) => page.locator('section').filter({
  has: page.getByRole('heading', { name, exact: true, level: 2 }),
}).last();
const row = (page, title, reference) => section(page, title).locator('tbody tr').filter({ hasText: reference });
const register = page => page.locator('form').filter({ has: page.getByLabel('Monto antes de impuesto') });
const recent = 'Gastos recientes';
const requests = 'Solicitudes de gasto';
const schedules = 'Programaciones';
const due = 'Vencimientos preparados';
const post = 'Registrar y contabilizar gasto';
const transfer = { label: 'Transferencia' };
const file = suffix => ({
  name: 'comprobante-' + suffix + '.png',
  mimeType: 'image/png',
  buffer: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64'),
});

async function interactive(page, navigate) {
  const ready = page.waitForEvent('websocket', ws => ws.url().includes('/_blazor')).then(ws =>
    ws.waitForEvent('framereceived', frame => String(frame.payload).includes('JS.EndUpdateRootComponents')));
  await navigate();
  await ready;
}

// Segunda pestaña del mismo espacio local. La actualización tiene que mostrar un dato nuevo.
async function mirror(page, path) {
  const other = await page.context().newPage();
  await interactive(other, () => other.goto(path));
  return other;
}

async function fillExpense(page, description, amount) {
  const form = register(page);
  await form.getByLabel('Concepto', { exact: true }).fill(description);
  await form.getByLabel('Monto antes de impuesto').fill(amount);
  const account = form.getByLabel('Categoría contable');
  await account.selectOption({ index: 1 });
  await expect(account).toHaveValue(/.+/);
  return account.inputValue();
}

test('gastos contabiliza el pago y comprueba adjunto privado y cancelación de la solicitud propia', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(90_000);
  await page.setViewportSize({ width: 1366, height: 900 });
  await openLocalWorkspace(page, baseURL, expenses);
  const observer = await mirror(page, expenses);
  const key = code();
  const paid = 'Mensajería de demostración ' + key;
  const pending = 'Solicitud local ' + key;
  const form = register(page);
  const account = await fillExpense(page, paid, '85.25');
  const issuedOn = await form.getByLabel('Fecha', { exact: true }).inputValue();
  await form.getByLabel('Pagado con').selectOption(transfer);
  const documentNumber = form.getByPlaceholder('Identificador del documento');
  await documentNumber.fill(key);
  await documentNumber.blur();
  await expect(form).toContainText('Selecciona el proveedor al que pertenece el comprobante.');
  await expect(button(form, post)).toBeDisabled();
  await documentNumber.fill('');
  await documentNumber.blur();
  await expect(button(form, post)).toBeEnabled();
  await expect(form).toContainText(/85[.,]25/);
  await button(form, post).click();
  await expect(page.getByText(/registrado y contabilizado por/)).toBeVisible();
  const payment = row(page, recent, paid);
  await expect(payment).toHaveCount(1);
  await expect(payment).toContainText('Transferencia');
  await expect(payment).toContainText(/Base RD\$85[.,]25 · Imp. RD\$0[.,]00/);
  const number = await payment.locator('td').first().locator('strong').innerText();
  const mirrored = row(observer, recent, paid);
  await expect(mirrored).toHaveCount(0);
  await button(section(observer, recent), 'Actualizar').click();
  await expect(mirrored).toContainText(number);
  await observer.close();
  await page.screenshot({ path: testInfo.outputPath('gasto-1366.png') });

  // El administrador no se aprueba a sí mismo. La solicitud se crea por la API local sin desembolso.
  await expect(form.locator('input[type=file]')).toHaveCount(0);
  await expect(form.getByLabel(/Justificación/)).toHaveCount(0);
  await expect(form).toContainText('El pago directo no admite archivos.');
  const create = await page.request.post('/api/v1/expense-approvals', { data: {
    issuedOn, description: pending, subtotal: 48.75, expenseAccountId: account,
    justification: 'Comprobar autorización y cancelación en entorno desechable',
  } });
  expect(create.status()).toBe(201);
  const approval = await create.json();
  const request = row(page, requests, pending);
  await expect(request).toHaveCount(0);
  await button(section(page, requests), 'Actualizar').click();
  await expect(request).toContainText(approval.number);
  await expect(request).toContainText('Pendiente de aprobación');
  await expect(button(request, 'Aprobar')).toHaveCount(0);
  await expect(button(request, 'Rechazar')).toHaveCount(0);

  const voucher = file(key);
  const addFile = request.getByLabel('Agregar comprobante');
  await addFile.setInputFiles({ ...voucher, buffer: Buffer.from('texto de prueba') });
  await expect(page.getByRole('alert').filter({ hasText: /contenido del archivo no coincide/ })).toBeVisible();
  await expect(request.locator('summary')).toHaveCount(0);
  await addFile.setInputFiles(voucher);
  await expect(page.getByText('Comprobante ' + voucher.name + ' guardado de forma privada.', { exact: false })).toBeVisible();
  const summary = request.locator('summary');
  await expect(summary).toHaveText('1 comprobante(s)');
  await summary.click();
  const downloadLink = link(request, 'Descargar ' + voucher.name);
  await expect(downloadLink).toBeVisible();
  const href = await downloadLink.getAttribute('href');
  expect(href.startsWith('/api/v1/expense-approvals/' + approval.id + '/attachments/')).toBe(true);
  const downloading = page.waitForEvent('download');
  await downloadLink.click();
  const download = await downloading;
  expect(download.suggestedFilename()).toBe(voucher.name);
  const chunks = [];
  for await (const chunk of await download.createReadStream()) chunks.push(chunk);
  expect(Buffer.concat(chunks).equals(voucher.buffer)).toBe(true);
  await button(request, 'Cancelar solicitud').click();
  await expect(request).toContainText('Cancelado');
  await expect(button(request, 'Cancelar solicitud')).toHaveCount(0);
  await expect(row(page, recent, pending)).toHaveCount(0);
  await expect(payment).toHaveCount(1);
  await link(page.locator('.workspace-page-actions'), 'Cuentas por pagar').click();
  await expect(page).toHaveURL('/app/payables');
  await expect(page.getByRole('heading', { name: 'Cuentas por pagar', exact: true })).toBeVisible();
  await interactive(page, () => page.goto(expenses));
  await link(page.locator('.workspace-page-actions'), 'Caja y arqueo').click();
  await expect(page).toHaveURL('/app/cash');
  await expect(page.getByRole('heading', { name: 'Caja y arqueo', exact: true })).toBeVisible();
});

test('recurrentes edita pausa prepara omite y paga una sola vez por vencimiento', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(90_000);
  await openLocalWorkspace(page, baseURL, recurring);
  const observer = await mirror(page, recurring);
  const key = code();
  const omit = 'Mensualidad omitida ' + key;
  const pay = 'Servicio trimestral ' + key;
  const schedule = name => row(page, schedules, name);
  const occurrence = name => row(page, due, name);
  const form = page.locator('form').filter({ has: page.getByLabel('Concepto del gasto') });
  const title = form.getByLabel('Nombre', { exact: true });
  const amount = form.getByLabel('Monto antes de impuesto');
  const start = form.getByLabel('Primera fecha');
  const today = await start.inputValue();
  for (const name of [omit, pay]) {
    await title.fill(name);
    await form.getByLabel('Concepto del gasto').fill('Concepto ' + name);
    await amount.fill('50.00');
    await form.getByLabel('Última fecha').fill(today);
    await form.getByLabel('Cuenta de gasto').selectOption({ index: 1 });
    await form.getByLabel('Medio de pago').selectOption(transfer);
    await button(form, 'Guardar programación').click();
    await expect(schedule(name)).toContainText('Mensual');
    await expect(title).toHaveValue('');
  }
  await expect(row(observer, schedules, pay)).toHaveCount(0);
  await button(observer, 'Actualizar').click();
  await expect(row(observer, schedules, pay)).toContainText('Activo');
  await observer.close();
  await button(schedule(pay), 'Editar').click();
  await expect(title).toHaveValue(pay);
  await expect(start).toBeDisabled();
  await amount.fill('999');
  await button(form, 'Cancelar edición').click();
  await expect(title).toHaveValue('');
  await button(schedule(pay), 'Editar').click();
  expect(Number(await amount.inputValue())).toBe(50);
  await amount.fill('72.50');
  await form.getByLabel('Frecuencia').selectOption('Quarterly');
  await button(form, 'Guardar cambios').click();
  await expect(schedule(pay)).toContainText('Trimestral');
  await expect(schedule(pay)).toContainText(/72[.,]50/);
  await button(schedule(omit), 'Pausar').click();
  await expect(schedule(omit)).toContainText('Pausado');
  await button(page, 'Preparar vencimientos').click();
  await expect(occurrence(pay)).toContainText('Pendiente');
  await expect(occurrence(omit)).toHaveCount(0);
  await button(schedule(omit), 'Activar').click();
  await expect(schedule(omit)).toContainText('Activo');
  await button(page, 'Preparar vencimientos').click();
  await expect(occurrence(omit)).toContainText('Pendiente');
  await expect(occurrence(pay)).toHaveCount(1);
  await button(occurrence(omit), 'Omitir').click();
  await expect(occurrence(omit)).toContainText('Omitido');
  await expect(link(occurrence(omit), 'Registrar pago')).toHaveCount(0);
  await link(occurrence(pay), 'Registrar pago').click();
  await expect(page).toHaveURL(/\/app\/expenses\?recurringOccurrenceId=[\da-f-]+$/i);
  const paymentForm = register(page);
  await expect(paymentForm.getByLabel('Concepto', { exact: true })).toHaveValue('Concepto ' + pay);
  expect(Number(await paymentForm.getByLabel('Monto antes de impuesto').inputValue())).toBe(72.5);
  await expect(paymentForm.getByLabel('Fecha', { exact: true })).toHaveValue(today);
  await expect(paymentForm.getByLabel('Pagado con').locator('option:checked')).toHaveText('Transferencia');
  await expect(row(page, recent, pay)).toHaveCount(0);
  await page.setViewportSize({ width: 390, height: 844 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await expect(paymentForm.locator('input[type=file]')).toHaveCount(0);
  expect(await paymentForm.evaluate(el => el.scrollWidth <= el.clientWidth + 1 && el.getBoundingClientRect().right <= innerWidth + 1)).toBe(true);
  await page.screenshot({ path: testInfo.outputPath('gasto-390.png') });
  await button(paymentForm, post).click();
  await expect(page).toHaveURL(recurring);
  await expect(occurrence(pay)).toContainText('Pagado');
  await expect(link(occurrence(pay), 'Registrar pago')).toHaveCount(0);
  await expect(button(occurrence(pay), 'Omitir')).toHaveCount(0);
  await page.setViewportSize({ width: 1366, height: 900 });
  await page.locator('main a[href="/app/expenses"]').filter({ hasText: 'Gastos operativos' }).last().click();
  await expect(page).toHaveURL(expenses);
  await expect(row(page, recent, pay)).toHaveCount(1);
  await expect(row(page, recent, pay)).toContainText(/72[.,]50/);
  await expect(row(page, recent, omit)).toHaveCount(0);
});

test('gastos separa al solicitante del aprobador y protege los importes al pagar', async ({ page, browser, baseURL }, testInfo) => {
  test.setTimeout(120_000);
  // El perfil de Playwright arranca Development con SMTP deshabilitado por defecto.
  // En un servidor reutilizado se requiere confirmación explícita de esa configuración.
  const server = testInfo.config.webServer;
  const localOnly = (server?.env?.Email__Smtp__Host === '' && server?.env?.ASPNETCORE_ENVIRONMENT === 'Development')
    || process.env.OJUNNYSYS_E2E_LOCAL_INVITATIONS === '1';
  test.skip(!localOnly || !!process.env.OJUNNYSYS_E2E_SMTP_HOST || !!process.env.Email__Smtp__Host,
    'Se necesita Development local sin SMTP para crear un segundo actor mediante enlace interno.');
  await openLocalWorkspace(page, baseURL, '/app/users');
  const key = code();
  const role = 'Solicitante local ' + key;
  const email = 'gastos-' + key + '@ojunny.test';
  const password = 'Gasto-QA!' + randomUUID() + '7';
  const created = await page.request.post('/api/v1/users/roles', { data: { name: role, permissions: ['expenses.manage'] } });
  expect(created.status()).toBe(201);
  await interactive(page, () => page.reload());
  await button(page, 'Agregar usuario').click();
  const invite = page.getByRole('dialog', { name: 'Invitar usuario' });
  await invite.getByLabel('Nombre completo').fill('Revisión gastos ' + key);
  await invite.getByLabel('Correo electrónico').fill(email);
  for (const selected of await invite.locator('input[type=checkbox]:checked').all()) await selected.uncheck();
  await invite.getByRole('checkbox', { name: new RegExp(role) }).check();
  await expect(invite.locator('input[type=checkbox]:checked')).toHaveCount(1);
  await button(invite, 'Enviar invitación').click();
  const local = page.getByRole('dialog', { name: 'La invitación está pendiente' });
  const href = await local.locator('a[href*="/account/accept-invitation"]').getAttribute('href');
  const acceptance = new URL(href, baseURL);
  expect(acceptance.origin).toBe(new URL(baseURL).origin);
  expect(acceptance.pathname).toBe('/account/accept-invitation');
  const context = await browser.newContext({ baseURL, serviceWorkers: 'block' });
  const approve = 'Aprobar soporte ' + key;
  const reject = 'Rechazar provisión ' + key;
  try {
    const requester = await context.newPage();
    await requester.goto(acceptance.href);
    await requester.getByLabel('Nueva contraseña', { exact: true }).fill(password);
    await requester.getByLabel('Confirma la contraseña', { exact: true }).fill(password);
    await button(requester, 'Guardar contraseña').click();
    await expect(requester.getByRole('heading', { name: 'Contraseña actualizada' })).toBeVisible();
    await requester.goto('/account/login?returnUrl=' + encodeURIComponent(expenses));
    await requester.getByLabel('Correo electrónico').fill(email);
    await requester.getByLabel('Contraseña', { exact: true }).fill(password);
    await interactive(requester, () => button(requester, 'Iniciar sesión').click());
    await expect(requester).toHaveURL(expenses);
    const form = register(requester);
    await expect(button(form, post)).toHaveCount(0);
    const original = file('solicitud-' + key);
    for (const description of [approve, reject]) {
      await fillExpense(requester, description, '46.50');
      await form.getByLabel(/Justificación/).fill('Respaldo de la prueba local');
      if (description === approve) {
        await form.getByLabel(/Comprobante digital/).setInputFiles(original);
        await expect(form.getByRole('status').filter({ hasText: original.name })).toBeVisible();
      }
      await button(form, 'Solicitar aprobación').click();
      const own = row(requester, requests, description);
      await expect(own).toContainText('Pendiente de aprobación');
      await expect(button(own, 'Aprobar')).toHaveCount(0);
      await expect(row(requester, recent, description)).toHaveCount(0);
    }
    await interactive(page, () => page.goto(expenses));
    const rejected = row(page, requests, reject);
    await button(rejected, 'Rechazar').click();
    await expect(rejected).toContainText('Rechazado');
    await expect(link(rejected, 'Registrar pago')).toHaveCount(0);
    const approved = row(page, requests, approve);
    await approved.locator('summary').click();
    await expect(link(approved, 'Descargar ' + original.name)).toBeVisible();
    await button(approved, 'Aprobar').click();
    await expect(approved).toContainText('Aprobado · pendiente de pago');
    await expect(row(page, recent, approve)).toHaveCount(0);
    await link(approved, 'Registrar pago').click();
    await expect(page).toHaveURL(/\/app\/expenses\?approvalId=[\da-f-]+$/i);
    const payment = register(page);
    await expect(payment.locator('input[type=file]')).toHaveCount(0);
    await expect(payment).toContainText('Solicitudes de gasto');
    const concept = payment.getByLabel('Concepto', { exact: true });
    await expect(concept).toHaveValue(approve);
    await expect(concept).toBeDisabled();
    const amount = payment.getByLabel('Monto antes de impuesto');
    await expect(amount).toBeDisabled();
    expect(Number(await amount.inputValue())).toBe(46.5);
    await expect(payment.getByLabel('Categoría contable')).toBeDisabled();
    await payment.getByLabel('Pagado con').selectOption(transfer);
    await button(payment, 'Registrar pago de la solicitud aprobada').click();
    await expect(page).toHaveURL(expenses);
    await expect(button(register(page), post)).toBeVisible();
    await expect(register(page).getByLabel('Concepto', { exact: true })).toHaveValue('');
    await expect(approved).toContainText('Pagado');
    await expect(link(approved, 'Registrar pago')).toHaveCount(0);
    await expect(row(page, recent, approve)).toHaveCount(1);
    await expect(row(page, recent, approve)).toContainText(/46[.,]50/);
    await expect(row(page, recent, reject)).toHaveCount(0);
    await button(section(requester, requests), 'Actualizar').click();
    await expect(row(requester, requests, approve)).toContainText('Pagado');
    await expect(row(requester, requests, reject)).toContainText('Rechazado');
  } finally {
    await context.close();
  }
});
