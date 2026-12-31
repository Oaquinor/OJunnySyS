const { test, expect } = require('@playwright/test');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ serviceWorkers: 'block', trace: 'off', screenshot: 'off', video: 'off' });
const button = (page, name) => page.getByRole('button', { name, exact: true });

async function start(page, baseURL, info, path) {
  test.setTimeout(90_000);
  const local = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(local.hostname);
  const environments = [process.env, ...[info.config.webServer].flat().map(s => s?.env || {})];
  test.skip(environments.some(env =>
    env.ASPNETCORE_ENVIRONMENT && env.ASPNETCORE_ENVIRONMENT !== 'Development' ||
    env.DOTNET_ENVIRONMENT && env.DOTNET_ENVIRONMENT !== 'Development' ||
    env.Email__Smtp__Host || env.OJUNNYSYS_E2E_SMTP_HOST),
  'Solo en la instancia local de ensayo en Development sin SMTP.');
  let fiscalRequests = 0;
  await page.context().route('**/*', route => {
    const url = new URL(route.request().url());
    if (url.origin === local.origin) return route.continue();
    if (/(^|\.)dgii\.gov\.do$/i.test(url.hostname)) fiscalRequests++;
    return route.abort();
  });
  await openLocalWorkspace(page, baseURL, path);
  return () => expect(fiscalRequests).toBe(0);
}

async function choose(page, input, name, content, mimeType) {
  const [chooser] = await Promise.all([page.waitForEvent('filechooser'), input.click()]);
  expect(chooser.isMultiple()).toBe(false);
  await chooser.setFiles({ name, mimeType, buffer: Buffer.from(content, 'utf8') });
  await expect.poll(() => input.evaluate(el => el.files[0]?.name)).toBe(name);
}

test('Fiscal local · seleccionar un XML incompleto y descartar el archivo vacío sin firmar', async ({ page, baseURL }, info) => {
  const check = await start(page, baseURL, info, '/app/settings/electronic-certification');
  const input = page.getByLabel(/XML oficial del escenario/);
  const validate = button(page, 'Validar XML y firma sin enviar');
  const send = button(page, 'Validar y enviar a DGII');
  const emptyHistory = page.getByText('Aún no se han enviado escenarios desde OJunnySyS.', { exact: true });
  await expect(page.getByText('Falta configurar el PFX de esta empresa.', { exact: true })).toBeVisible();
  await expect(emptyHistory).toBeVisible();
  await expect(input).toHaveAttribute('accept', /\.xml/);
  await expect(validate).toBeDisabled();
  await expect(send).toBeDisabled();
  const name = 'escenario-incompleto.xml';
  await choose(page, input, name, '<escenario-de-ensayo>', 'application/xml');
  // El selector solo verifica nombre y tamaño. Este paso no acredita la firma.
  await expect(page.getByText(name, { exact: true })).toBeVisible();
  await expect(validate).toBeDisabled();
  await expect(send).toBeDisabled();
  await choose(page, input, 'archivo-vacio.xml', '', 'application/xml');
  await expect(page.getByRole('alert').filter({ hasText: 'Selecciona un XML de escenario de hasta 2 MB.' })).toBeVisible();
  await expect(page.getByText(name, { exact: true })).toHaveCount(0);
  await expect(page.getByText('XML hasta 2 MB; el servidor valida su contenido', { exact: true })).toBeVisible();
  await expect(validate).toBeDisabled();
  await expect(send).toBeDisabled();
  await expect(emptyHistory).toBeVisible();
  check();
});

test('Fiscal local · rechazar texto como certificado en memoria y verificar que no se guarda', async ({ page, baseURL }, info) => {
  const check = await start(page, baseURL, info, '/app/settings/electronic-invoicing');
  const input = page.getByLabel(/Certificado digital PKCS#12/);
  const password = page.getByLabel('Contraseña del certificado');
  const validate = button(page, 'Validar localmente');
  const save = button(page, 'Guardar certificado');
  const configured = page.getByText('Configuración guardada', { exact: true });
  const prompt = page.getByText('Selecciona un certificado de hasta 1 MB', { exact: true });
  await expect(save).toBeDisabled();
  await expect(configured).toHaveCount(0);
  await expect(button(page, 'Validar certificado y autenticación')).toHaveCount(0);
  await expect(input).toHaveAttribute('accept', /\.pfx,\.p12/);
  await expect(validate).toHaveAttribute('type', 'button');
  await expect(validate).toBeDisabled();

  const text = 'Solo texto de ensayo, sin datos de identidad ni material de firma.';
  await choose(page, input, 'texto.txt', text, 'text/plain');
  await expect(page.getByRole('alert').filter({ hasText: 'Selecciona un archivo PKCS#12 (.pfx o .p12) de hasta 1 MB.' })).toBeVisible();
  await expect(validate).toBeDisabled();
  await expect(save).toBeDisabled();

  const name = 'solo-texto.p12';
  await choose(page, input, name, text, 'text/plain');
  await expect(page.getByText(name, { exact: true })).toBeVisible();
  await expect(validate).toBeDisabled();
  await password.fill('simulacion-local-sin-clave');
  await password.press('Tab');
  await expect(validate).toBeEnabled();
  await validate.click();
  await expect(page.getByRole('alert').filter({ hasText: 'No se pudo abrir el certificado. Verifica la contraseña y que el archivo esté íntegro.' })).toBeVisible();
  await expect(configured).toHaveCount(0);
  await expect(validate).toBeEnabled();
  await Promise.all([waitForInteractiveRender(page), page.reload()]);
  await expect(prompt).toBeVisible();
  await expect(password).toHaveValue('');
  await expect(input).toHaveValue('');
  await expect(save).toBeDisabled();
  await expect(validate).toBeDisabled();
  await expect(configured).toHaveCount(0);
  await expect(button(page, 'Validar certificado y autenticación')).toHaveCount(0);
  check();
});
