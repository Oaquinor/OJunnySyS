const { measureAccount } = require('./measure-account');
const { test, expect } = require('@playwright/test');

test('registro envía confirmación SMTP y el enlace activa el correo', async ({ page }) => {
  test.setTimeout(120_000);
  const mailpitApi = process.env.OJUNNYSYS_E2E_MAILPIT_API;
  test.skip(!mailpitApi, 'Configura un buzón SMTP de pruebas para validar la entrega de correo.');

  const suffix = `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 8)}`;
  const email = `registro-${suffix}@ojunny.test`;
  await page.goto('/account/register');
  await measureAccount(page, 'P085');
  await page.getByLabel('Nombre de la empresa').fill(`Empresa SMTP ${suffix}`);
  await page.getByLabel('Nombre del responsable').fill('Responsable E2E');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill('E2e-Mail-2026!');
  await page.getByLabel('Confirma la contraseña').fill('E2e-Mail-2026!');
  await page.getByRole('button', { name: 'Crear espacio de prueba' }).click();
  await expect(page.getByRole('heading', { name: 'Revisa tu correo' })).toBeVisible();
  await expect(page.getByText(/Revisa tu correo y confirma la dirección/)).toBeVisible();
  await measureAccount(page, 'P086');
  await expect(page.getByRole('link', { name: /Confirmar correo en este entorno local/ })).toHaveCount(0);

  const confirmationMessage = await waitForEmail(page, mailpitApi, email, 'Confirma tu cuenta de OJunnySyS');
  const confirmationUrl = messageUrl(page.url(), confirmationMessage.Text, '/account/confirm-email?');
  expect(new URL(confirmationUrl).origin).toBe(new URL(page.url()).origin);
  await page.goto(confirmationUrl);
  await expect(page.getByRole('heading', { name: 'Correo confirmado' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Iniciar sesión' })).toBeVisible();
  await measureAccount(page, 'P079');

  await page.goto('/account/forgot-password');
  await measureAccount(page, 'P080');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByRole('button', { name: 'Enviar instrucciones' }).click();
  await expect(page.getByRole('heading', { name: 'Revisa tu correo' })).toBeVisible();
  await measureAccount(page, 'P084');
  const resetMessage = await waitForEmail(page, mailpitApi, email, 'Restablece tu contraseña de OJunnySyS');
  const resetUrl = messageUrl(page.url(), resetMessage.Text, '/account/reset-password?');
  expect(new URL(resetUrl).origin).toBe(new URL(page.url()).origin);
  await page.goto(resetUrl);
  await expect(page.getByRole('heading', { name: 'Crea una contraseña nueva' })).toBeVisible();
  await measureAccount(page, 'P088');
  await page.getByLabel('Nueva contraseña').fill('E2e-New-Mail-2026!');
  await page.getByLabel('Confirma la contraseña').fill('E2e-New-Mail-2026!');
  await page.getByRole('button', { name: 'Guardar contraseña' }).click();
  await expect(page.getByRole('heading', { name: 'Contraseña actualizada' })).toBeVisible();
  await measureAccount(page, 'P082');

  await page.goto('/account/login?returnUrl=%2Fapp');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña').fill('E2e-New-Mail-2026!');
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app$/);
});

async function waitForEmail(page, mailpitApi, email, subject) {
  let deliveredMessage;
  await expect.poll(async () => {
    try {
      const response = await page.request.get(`${mailpitApi}/api/v1/search?query=${encodeURIComponent(email)}`);
      if (!response.ok()) return false;
      const result = await response.json();
      deliveredMessage = result.messages?.find(message => message.Subject === subject
        && message.To?.some(recipient => recipient.Address?.toLowerCase() === email.toLowerCase()));
      return Boolean(deliveredMessage);
    } catch {
      return false;
    }
  }, { timeout: 30_000, intervals: [250, 500, 1000] }).toBe(true);

  const response = await page.request.get(`${mailpitApi}/api/v1/message/${encodeURIComponent(deliveredMessage.ID)}`);
  expect(response.ok()).toBeTruthy();
  return response.json();
}

function messageUrl(current, message, route) {
  const expected = new URL(current).origin + route;
  const link = message.split(/\s+/).find(value => value.startsWith(expected));
  // Never send test tokens to a different site or print a token in a failed assertion.
  if (!link || !URL.canParse(link)) {
    const candidate = message.split(/\s+/).find(value => value.includes(route));
    const host = (candidate || '').split('/account/')[0].slice(0,55).replace(/[A-Za-z]/g,'x');
    throw new Error('No se recibió el enlace del servidor local para ' + route + ' (' + host + ')');
  }
  return link;
}
