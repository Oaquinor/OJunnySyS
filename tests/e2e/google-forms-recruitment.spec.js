const { test, expect } = require('@playwright/test');

// Usar exclusivamente en el inquilino sintético local. No se envía ninguna candidatura.
test('Google Forms prepara una sola candidatura, mantiene local el CSV y respeta el borrador', async ({ page, baseURL }) => {
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(new URL(baseURL).hostname);
  const destination = '/app/hr/recruitment';
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(destination));
  await page.getByLabel('Correo electrónico').fill(process.env.OJUNNYSYS_E2E_ADMIN_EMAIL || 'e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña', { exact: true }).fill(process.env.OJUNNYSYS_E2E_ADMIN_PASSWORD || 'E2e-local-2026!');
  const leaked = new Set();
  const sentinels = ['EXTRA_PRIVATE_FORM_FIELD', 'unselected@example.test', 'selected@example.test'];
  function watch(data) {
    for (const token of sentinels) if (String(data).includes(token)) leaked.add(token);
  }
  page.on('websocket', socket => socket.on('framesent', frame => watch(frame.payload)));
  page.on('request', request => watch(request.url() + (request.postData() || '')));
  const ready = page.waitForEvent('websocket', socket => socket.url().includes('/_blazor'))
    .then(socket => socket.waitForEvent('framereceived', frame => String(frame.payload).includes('JS.EndUpdateRootComponents')));
  await page.getByRole('button', { name: 'Iniciar sesión', exact: true }).click();
  await ready;
  const positions = page.locator('#recruitment-positions');
  const file = positions.locator('[data-forms-file]');
  await expect(positions).toBeVisible();
  if (!await file.count()) {
    await positions.getByLabel('Puesto', { exact: true }).fill('Analista sintético CSV');
    await positions.getByRole('button', { name: 'Crear vacante' }).click();
    await expect(page.getByText('Vacante creada.', { exact: true })).toBeVisible();
  }
  const open = positions.getByText('Usar una respuesta de Google Forms', { exact: true });
  await open.click();
  await expect(file).toBeEnabled();
  const upload = buffer => file.setInputFiles({ name: 'respuestas.csv', mimeType: 'text/csv', buffer: Buffer.from(buffer) });
  const error = positions.locator('[data-forms-error]');
  const prepare = positions.getByRole('button', { name: 'Completar candidatura', exact: true });
  const name = positions.getByLabel('Nombre del candidato', { exact: true });
  const email = positions.getByLabel('Correo de contacto', { exact: true });

  await upload(Buffer.alloc(1024 * 1024 + 1));
  await expect(error).toContainText('1 MiB');
  await upload(Buffer.from([0xff, 0xff]));
  await expect(error).toContainText('UTF-8');
  await upload('Nombre,Nómbre\nSol,Sol');
  await expect(error).toContainText('repetidos');
  await upload('\uFEFFIdentidad,Contacto,Notas\r\nPrimera,unselected@example.test,EXTRA_PRIVATE_FORM_FIELD\r\n' +
    '"María, Sol",selected@example.test,"Nota\r\nen dos líneas"\r\n=1+1,invalid@example.test,Prueba');
  const mapName = positions.locator('[data-forms-name]');
  const mapEmail = positions.locator('[data-forms-email]');
  await mapName.selectOption({ label: 'Identidad' });
  await mapEmail.selectOption({ label: 'Identidad' });
  await expect(error).toContainText('diferentes');
  await mapEmail.selectOption({ label: 'Contacto' });
  await positions.locator('[data-forms-row]').selectOption({ label: 'Respuesta 3' });
  await expect(error).toContainText('sin fórmulas');
  await expect(prepare).toBeHidden();
  await positions.locator('[data-forms-search]').fill('maria');
  await expect(positions.locator('[data-forms-person]')).toHaveText('María, Sol');
  await expect(positions.locator('[data-forms-contact]')).toHaveText('s•••@example.test');
  await expect(name).toHaveValue('');
  await expect(email).toHaveValue('');
  expect(leaked.size).toBe(0);
  await prepare.click();
  await expect(name).toHaveValue('María, Sol');
  await expect(email).toHaveValue('selected@example.test');
  await expect(positions.getByText(/Datos de Google Forms sin registrar/)).toBeVisible();
  await expect(positions.getByRole('button', { name: 'Registrar candidatura', exact: true })).toHaveAttribute('type', 'submit');
  expect(leaked.has('EXTRA_PRIVATE_FORM_FIELD')).toBe(false);
  expect(leaked.has('unselected@example.test')).toBe(false);

  await open.click();
  await expect(positions.locator('[data-forms-fields]')).toBeHidden();
  await upload('Nombre completo;Dirección de correo electrónico\nSegunda;otro@example.test');
  await expect(positions.locator('[data-forms-person]')).toHaveText('Segunda');
  await expect(prepare).toBeDisabled();
  await expect(name).toHaveValue('María, Sol');
  await expect(email).toHaveValue('selected@example.test');
  await positions.getByRole('button', { name: 'Quitar archivo' }).click();
  await expect(positions.locator('[data-forms-fields]')).toBeHidden();
  await expect(page.getByText('Candidatura registrada.', { exact: true })).toHaveCount(0);
});
