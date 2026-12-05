const { test, expect } = require('@playwright/test');

test('registro envía confirmación SMTP y el enlace activa el correo', async ({ page }) => {
  const mailpitApi = process.env.OJUNNYSYS_E2E_MAILPIT_API;
  test.skip(!mailpitApi, 'Configura un buzón SMTP de pruebas para validar la entrega de correo.');

  const suffix = `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 8)}`;
  const email = `registro-${suffix}@ojunny.test`;
  await page.goto('/account/register');
  await page.getByLabel('Nombre de la empresa').fill(`Empresa SMTP ${suffix}`);
  await page.getByLabel('Nombre del responsable').fill('Responsable E2E');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill('E2e-Mail-2026!');
  await page.getByLabel('Confirma la contraseña').fill('E2e-Mail-2026!');
  await page.getByRole('button', { name: 'Crear espacio de prueba' }).click();
  await expect(page.getByRole('heading', { name: 'Revisa tu correo' })).toBeVisible();
  await expect(page.getByText(/Revisa tu correo y confirma la dirección/)).toBeVisible();
  await expect(page.getByRole('link', { name: /Confirmar correo en este entorno local/ })).toHaveCount(0);

  let deliveredMessage;
  await expect.poll(async () => {
    try {
      const response = await page.request.get(`${mailpitApi}/api/v1/search?query=${encodeURIComponent(email)}`);
      if (!response.ok()) return false;
      const result = await response.json();
      deliveredMessage = result.messages?.find(message =>
        message.To?.some(recipient => recipient.Address?.toLowerCase() === email.toLowerCase()));
      return Boolean(deliveredMessage);
    } catch {
      return false;
    }
  }, { timeout: 30_000, intervals: [250, 500, 1000] }).toBe(true);

  expect(deliveredMessage.Subject).toBe('Confirma tu cuenta de OJunnySyS');
  const messageResponse = await page.request.get(`${mailpitApi}/api/v1/message/${encodeURIComponent(deliveredMessage.ID)}`);
  expect(messageResponse.ok()).toBeTruthy();
  const message = await messageResponse.json();
  expect(message.Text).toContain('/account/confirm-email?');
  const confirmationUrl = message.Text.match(/https?:\/\/[^\s]+\/account\/confirm-email\?[^\s]+/)?.[0];
  expect(confirmationUrl).toBeTruthy();

  await page.goto(confirmationUrl);
  await expect(page.getByRole('heading', { name: 'Correo confirmado' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Iniciar sesión' })).toBeVisible();
});
