const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

const empty = { cookies: [], origins: [] };
test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block', storageState: empty });
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const heading = (scope, name) => scope.getByRole('heading', { name, exact: true });
const link = (scope, name) => scope.getByRole('link', { name, exact: true });
const directory = '/platform/tenants';
const platform = '/platform/billing';
const billing = '/app/workspace/billing';
const guid = /^[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}$/i;
const token = () => randomUUID().replaceAll('-', '').slice(0, 16);

function dedicated(connection) {
  // No revelar la cadena ni aceptar destinos alternativos.
  const pairs = connection.split(';').filter(x => x.trim()).map(x => {
    const cut = x.indexOf('=');
    return [x.slice(0, cut).trim().toLowerCase(), x.slice(cut + 1).trim()];
  });
  const hosts = pairs.filter(([k]) => ['server','host','data source','address','addr','network address'].includes(k));
  const names = pairs.filter(([k]) => ['database','initial catalog'].includes(k));
  return hosts.length === 1 && hosts[0][1] === '127.0.0.1' &&
    names.length === 1 && names[0][1] === 'OJunnySyS_Libro_E2ETests';
}

function localOnly(baseURL, info) {
  const base = new URL(baseURL);
  expect(base.hostname).toBe('127.0.0.1');
  expect(['http:', 'https:']).toContain(base.protocol);
  expect(!base.username && !base.password).toBe(true);
  const servers = [info.config.webServer].flat().filter(Boolean).map(s => s.env || {});
  const sources = [process.env, ...servers];
  const env = Object.assign({}, ...sources);
  const enabled = ['LOCAL_INVITATIONS','SYNTHETIC_PLANS','MANUAL_BILLING'].every(key =>
    process.env['OJUNNYSYS_E2E_' + key] === '1');
  const provider = sources.some(s => Object.entries(s).some(([k, v]) => {
    if (/^(Email__Smtp__Host|Email__Provider|OJUNNYSYS_E2E_SMTP_HOST)$/i.test(k)) return !!v;
    if (/^(CardNet__Enabled|OJUNNYSYS_E2E_CARDNET_ENABLED)$/i.test(k)) return !/^false$/i.test(v);
    return /^(CardNet__|OJUNNYSYS_E2E_CARDNET_)/i.test(k) && !!v;
  }));
  const databases = sources.flatMap(s => Object.entries(s)
    .filter(([k]) => /^(OJUNNYSYS_E2E_CONNECTION|ConnectionStrings__OjunnySyS)$/i.test(k)).map(([,v]) => v));
  const dev = env.ASPNETCORE_ENVIRONMENT === 'Development' && sources.every(s =>
    (!s.ASPNETCORE_ENVIRONMENT || s.ASPNETCORE_ENVIRONMENT === 'Development') &&
    (!s.DOTNET_ENVIRONMENT || s.DOTNET_ENVIRONMENT === 'Development'));
  test.skip(!enabled || !dev || provider || env.Email__Smtp__Host !== '' ||
    !/^false$/i.test(env.CardNet__Enabled || '') || !process.env.OJUNNYSYS_E2E_CONNECTION ||
    !databases.every(dedicated), 'Solo Development local en la base Libro con las tres autorizaciones y sin SMTP ni proveedor.');
}

// Cada envío se habilita una vez, en la sesión correspondiente y con sus campos de ensayo.
async function protect(context, baseURL, login) {
  const origin = new URL(baseURL).origin;
  let next;
  await context.route('**/*', route => {
    const request = route.request();
    const url = new URL(request.url());
    if (url.origin !== origin || /cardnet/i.test(url.pathname)) return route.abort();
    if (request.method() === 'GET') return route.continue();
    if (request.method() !== 'POST') return route.abort();
    if (['/_blazor/negotiate','/_blazor/disconnect'].includes(url.pathname)) return route.continue();
    const payload = new URLSearchParams(request.postData() || '');
    if (url.pathname === '/account/login' && payload.get('Email') === login) return route.continue();
    if (!next || url.pathname !== next.path || url.search || payload.has('Id') ||
      !Object.entries(next.fields).every(([k,v]) => payload.getAll(k).length === 1 && payload.get(k) === v)) {
      return route.abort();
    }
    next = undefined;
    return route.continue();
  });
  return async function submit(control, path, fields) {
    next = { path, fields };
    try {
      await control.click();
      await expect.poll(() => next === undefined).toBe(true);
    } finally { next = undefined; }
  };
}

async function fill(scope, values) {
  for (const [k, v] of Object.entries(values)) await scope.locator('input[name="' + k + '"]').fill(v);
}

test('Cobros locales rechaza una referencia y concilia otra en una sola factura de ensayo', async ({ page, browser, baseURL }, info) => {
  test.setTimeout(155000);
  localOnly(baseURL, info);
  const id = token();
  const company = 'Ensayo local ' + id;
  const email = 'manual65-' + id + '@ojunny.test';
  const password = 'Ficticia!65-' + randomUUID();
  const plan = { Code: 'qa65-' + id, Name: 'Mensual local ' + id, MonthlyPrice: '65', CurrencyCode: 'DOP' };
  const rejected = 'QA65-RECHAZO-' + token();
  const accepted = 'QA65-ENSAYO-' + token();
  const review = await protect(page.context(), baseURL, 'e2e-admin@ojunny.test');
  const isolated = await browser.newContext({ baseURL, storageState: empty, serviceWorkers: 'block' });
  try {
    const send = await protect(isolated, baseURL, email);
    const owner = await isolated.newPage();
    await openLocalWorkspace(page, baseURL, '/app');
    await page.goto(directory);
    const companyRow = page.locator('tbody tr').filter({ has: page.getByRole('cell', { name: email, exact: true }) });
    await expect(companyRow).toHaveCount(0);
    await owner.goto('/account/register');
    const account = owner.locator('form[action="/account/register"]');
    await fill(account, { CompanyName: company, OwnerName: 'Responsable de ensayo', Email: email,
      Password: password, ConfirmPassword: password });
    await account.locator('[name="CurrencyCode"]').selectOption('DOP');
    await send(button(account, 'Crear espacio de prueba'), '/account/register',
      { CompanyName: company, Email: email, CurrencyCode: 'DOP' });
    const confirm = link(owner, 'Confirmar correo en este entorno local');
    expect(await confirm.evaluate(a => a.origin === location.origin && a.pathname === '/account/confirm-email')).toBe(true);
    await confirm.click();
    await expect(heading(owner, 'Correo confirmado')).toBeVisible();
    await owner.goto('/account/login?returnUrl=%2Fapp%2Fworkspace');
    await fill(owner, { Email: email, Password: password });
    await button(owner, 'Iniciar sesión').click();
    await expect(owner).toHaveURL('/app/workspace');
    await expect(heading(owner, company)).toBeVisible();
    await expect(owner.locator('#workspace-body')).toContainText(email);
    await page.reload();
    await expect(companyRow).toHaveCount(1);
    await expect(companyRow).toContainText(company);
    await expect(companyRow.locator('td').nth(4)).toHaveText('Prueba');
    const create = page.locator('form[action="/platform/plans"]').filter({ has: button(page, 'Crear plan') });
    await expect(create.locator('[name="Id"]')).toHaveCount(0);
    await expect(create.locator('[name="IsAvailable"]')).toBeChecked();
    await fill(create, plan);
    await review(button(create, 'Crear plan'), '/platform/plans', { ...plan, IsAvailable: 'true' });
    await expect(page.getByRole('status')).toHaveText('El plan ' + plan.Name + ' quedó guardado en el catálogo.');
    await link(owner.locator('#workspace-body'), 'Plan y facturas').click();
    await expect(owner).toHaveURL(billing);
    const start = owner.locator('form[action="' + billing + '/start"]');
    await start.locator('[name="planCode"]').selectOption(plan.Code);
    await start.locator('[name="interval"]').selectOption('Monthly');
    await send(button(start, 'Continuar y generar factura'), billing + '/start', { planCode: plan.Code, interval: 'Monthly' });
    await expect(owner.getByRole('status')).toContainText('Se generó la factura.');
    const subscription = owner.locator('section').filter({ has: heading(owner, plan.Name) });
    const bill = owner.getByRole('region', { name: 'Facturas de suscripción' }).getByRole('article');
    const transfer = bill.locator('form[action="' + billing + '/transfer"]');
    await expect(subscription).toContainText('Pendiente de pago');
    await expect(subscription).toContainText(/Facturación mensual · DOP 65[.,]00/);
    await expect(bill).toHaveCount(1);
    await expect(bill).toContainText(plan.Name);
    await expect(bill).toContainText('Abierta');
    await expect(bill.locator('form')).toHaveCount(1);
    await expect(transfer).toHaveCount(1);
    const invoiceId = await transfer.locator('[name="invoiceId"]').inputValue();
    const amount = await transfer.locator('[name="amount"]').inputValue();
    const number = await bill.locator('strong').first().innerText();
    expect(invoiceId).toMatch(guid);
    expect(Number(amount)).toBe(65);
    expect(number).toMatch(/^OJ-\d{8}-[A-F0-9]{10}$/);
    expect(number.endsWith(invoiceId.replaceAll('-', '').slice(0, 10).toUpperCase())).toBe(true);

    const payment = ref => owner.getByRole('article').filter({ has: owner.getByText(ref, { exact: true }) });
    const pending = (p, ref) => p.getByRole('region', { name: 'Pagos pendientes de conciliación' })
      .getByRole('article').filter({ has: p.getByText('Referencia: ' + ref, { exact: true }) });
    const contract = page.getByRole('region', { name: 'Contratos de empresa' })
      .getByRole('article').filter({ has: heading(page, company) });
    async function reconcile(reference, accept) {
      const note = (accept ? 'Confirmación ficticia ' : 'Rechazo ficticio ') + id;
      const action = accept ? 'Confirmar pago' : 'Rechazar pago';
      await transfer.getByLabel('Referencia de transferencia').fill(reference);
      await send(button(transfer, 'Reportar transferencia'), billing + '/transfer',
        { invoiceId, amount, currencyCode: 'DOP', reference });
      await expect(owner.getByRole('status')).toHaveText('La transferencia quedó enviada para conciliación.');
      const entry = payment(reference);
      await expect(entry).toHaveCount(1);
      await expect(entry).toContainText('En revisión');
      await expect(entry).toContainText(number);
      await expect(bill).toContainText('Abierta');
      await page.goto(platform);
      await expect(contract).toHaveCount(1);
      for (const value of [email, plan.Name, number, 'Pendiente de pago', 'Sin pagos conciliados']) {
        await expect(contract).toContainText(value);
      }
      const item = pending(page, reference);
      await expect(item).toHaveCount(1);
      await expect(item).toContainText(company + ' · ' + number);
      await expect(item).toContainText(/DOP 65[.,]00 · BankTransfer/);
      const path = await item.locator('form').getAttribute('action');
      const paymentId = path.split('/')[4];
      expect(paymentId).toMatch(guid);
      expect(path).toBe(platform + '/payments/' + paymentId + '/review');
      // Misma referencia en dos pestañas. La segunda debe rechazar el intento repetido.
      const stale = await page.context().newPage();
      await stale.goto(platform);
      const other = pending(stale, reference);
      await expect(other.locator('form')).toHaveAttribute('action', path);
      for (const view of [item, other]) {
        await view.getByLabel('Nota de conciliación').fill(note);
        await review(button(view, action), path, { note, confirm: String(accept) });
        if (view === item) {
          await expect(page.getByRole('status')).toContainText(accept ? 'Pago conciliado.' : 'Pago rechazado para ' + company);
          await expect(item).toHaveCount(0);
        }
      }
      await expect(stale.getByRole('alert')).toHaveText(accept ? 'La factura ya no está abierta.' : 'Este pago ya fue revisado.');
      await stale.close();
      await page.reload();
      await owner.reload();
      await expect(entry).toContainText(accept ? 'Conciliada' : 'Rechazada');
      await expect(entry).toContainText('Nota: ' + note);
      await expect(bill).toHaveCount(1);
      await expect(bill).toContainText(number);
      await expect(bill).toContainText(accept ? 'Pagada' : 'Abierta');
      await expect(subscription).toContainText(accept ? 'Activa' : 'Pendiente de pago');
      await expect(contract).toContainText(accept ? 'Pagada' : 'Abierta');
      await expect(contract).toContainText(accept ? 'Activa' : 'Pendiente de pago');
      if (!accept) {
        await expect(contract).toContainText('Sin pagos conciliados');
        await expect(owner.getByText(/^Recibo REC-/)).toHaveCount(0);
        await expect(button(transfer, 'Reportar transferencia')).toBeEnabled();
        return;
      }
      const receipt = 'REC-' + paymentId.replaceAll('-', '').slice(0, 12).toUpperCase();
      await expect(entry).toContainText('Recibo ' + receipt);
      await expect(owner.getByText(/^Recibo REC-/)).toHaveCount(1);
      await expect(contract.getByText(/^REC-/)).toHaveCount(1);
      await expect(contract.getByText(receipt, { exact: true })).toBeVisible();
      await expect(transfer).toHaveCount(0);
      await expect(payment(rejected)).toContainText('Rechazada');
      await expect(payment(rejected)).not.toContainText(receipt);
    }

    await reconcile(rejected, false);
    await reconcile(accepted, true);
    await page.goto(directory);
    await expect(companyRow.locator('td').nth(2)).toContainText(plan.Name);
    await expect(companyRow.locator('td').nth(4)).toHaveText('Activa');
  } finally {
    await isolated.close();
    await page.close();
  }
});
