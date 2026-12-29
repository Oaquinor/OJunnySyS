const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

// Run before platform-plans.spec.js, as with permissions-restaurant.spec.js.
// Uses the existing E2E tenant and invitation policies. Never creates or resets a database.
// Without Mailpit, an already-created synthetic owner can be supplied with the three
// OJUNNYSYS_E2E_RECRUITMENT_OWNER_EMAIL/PASSWORD/NAME environment variables.
test('reclutamiento exige dos aprobadores y conserva el perfil en la ficha privada', async ({ page, browser }, testInfo) => {
  test.setTimeout(180_000);
  const base = testInfo.project.use.baseURL || process.env.OJUNNYSYS_E2E_BASE_URL || 'http://127.0.0.1:5162';
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(new URL(base).hostname);
  const mailpit = process.env.OJUNNYSYS_E2E_MAILPIT_API;
  if (mailpit) expect(['127.0.0.1', 'localhost', '[::1]']).toContain(new URL(mailpit).hostname);
  const presetEmail = process.env.OJUNNYSYS_E2E_RECRUITMENT_OWNER_EMAIL;
  test.skip(!presetEmail && !mailpit, 'Configura Mailpit o un responsable sintético existente; no se omite la invitación de forma insegura.');
  const suffix = randomUUID().slice(0, 8);
  const password = process.env.OJUNNYSYS_E2E_RECRUITMENT_OWNER_PASSWORD || 'E2e-Recruitment-2026!';
  let owner = { email: presetEmail, name: process.env.OJUNNYSYS_E2E_RECRUITMENT_OWNER_NAME, invitationUrl: null };
  await login(page, process.env.OJUNNYSYS_E2E_ADMIN_EMAIL || 'e2e-admin@ojunny.test',
    process.env.OJUNNYSYS_E2E_ADMIN_PASSWORD || 'E2e-local-2026!', '/app/users');
  if (!presetEmail) {
    const response = await page.request.post('/api/v1/users/roles', {
      data: { name: `Responsable selección ${suffix}`, permissions: ['hr.candidates.read', 'hr.recruitment', 'hr.hire'] }
    });
    expect(response.ok(), await response.text()).toBeTruthy();
    const role = await response.json();
    owner = { email: `recruitment-${suffix}@ojunny.test`, name: `Responsable selección ${suffix}`, invitationUrl: null };
    const invitation = await page.request.post('/api/v1/users', {
      data: { displayName: owner.name, email: owner.email, roleIds: [role.id] }
    });
    expect(invitation.ok(), await invitation.text()).toBeTruthy();
    const message = await waitForInvite(page, mailpit, owner.email);
    owner.invitationUrl = message.Text.match(/https?:\/\/[^\s]+account\/accept-invitation[^\s]*/)?.[0];
    expect(owner.invitationUrl).toBeTruthy();
    expect(new URL(owner.invitationUrl).origin).toBe(new URL(base).origin);
  } else {
    expect(owner.name, 'El fixture debe indicar el nombre exacto del responsable').toBeTruthy();
  }

  const ownerContext = await browser.newContext({ baseURL: base });
  const ownerPage = await ownerContext.newPage();
  const scriptErrors = [];
  for (const p of [page, ownerPage]) p.on('pageerror', error => scriptErrors.push(error.message));
  try {
    if (owner.invitationUrl) {
      await ownerPage.goto(owner.invitationUrl);
      await expect(ownerPage.getByRole('heading', { name: 'Crea una contraseña nueva' })).toBeVisible();
      await ownerPage.getByLabel('Nueva contraseña').fill(password);
      await ownerPage.getByLabel('Confirma la contraseña').fill(password);
      await ownerPage.getByRole('button', { name: 'Guardar contraseña', exact: true }).click();
      await expect(ownerPage.getByRole('heading', { name: 'Contraseña actualizada' })).toBeVisible();
    }
    await login(ownerPage, owner.email, password, '/app/hr/recruitment');
    const panel = ownerPage.getByRole('region', { name: 'Solicitudes de personal' });
    await panel.getByText('Nueva solicitud', { exact: true }).click();
    await panel.getByLabel('Responsable de selección').selectOption({ label: owner.name });
    await panel.getByLabel('Justificación de personal').fill('Cobertura operativa del escenario de pruebas.');
    const title = `Analista selección ${suffix}`;
    await panel.getByLabel('Posición solicitada').fill(title);
    await panel.getByLabel('Cantidad de plazas').fill('2');
    await panel.getByText('Perfil del puesto · objetivo y competencias', { exact: true }).click();
    await panel.getByLabel('Objetivo del puesto').fill('Analizar y mejorar los procesos operativos.');
    await panel.getByRole('button', { name: 'Añadir competencia', exact: true }).click();
    await panel.getByLabel('Competencia', { exact: true }).fill('Análisis de problemas');
    await panel.getByLabel('Nivel requerido').selectOption({ label: 'Avanzado' });
    await panel.getByRole('button', { name: 'Solicitar aprobación', exact: true }).click();
    await expect(panel.getByText('Solicitud registrada para aprobación.', { exact: true })).toBeVisible();
    const ownRequest = findRequest(ownerPage, title);
    await ownRequest.locator('summary').first().click();
    await expect(ownRequest.locator('summary').first()).toContainText('Pendiente del responsable');
    await expect(ownRequest.getByRole('button', { name: 'Aprobar en RRHH y abrir vacante', exact: true })).toBeDisabled();
    await expect(ownRequest.getByRole('button', { name: 'Ver expediente de vacante', exact: true })).toHaveCount(0);
    await ownRequest.getByLabel('Motivo de la decisión').fill('Necesidad confirmada por el responsable.');
    await ownRequest.getByRole('button', { name: 'Autorizar como responsable', exact: true }).click();
    await expect(ownRequest.locator('summary').first()).toContainText('Pendiente de RRHH');
    await expect(ownRequest.getByRole('button', { name: 'Aprobar en RRHH y abrir vacante', exact: true })).toBeDisabled();
    await expect(ownRequest.getByRole('button', { name: 'Ver expediente de vacante', exact: true })).toHaveCount(0);
    await ownerPage.screenshot({ path: testInfo.outputPath('owner-approved.png'), fullPage: true });

    const ready = waitForInteractiveRender(page);
    await page.goto('/app/hr/recruitment');
    await ready;
    const hrRequest = findRequest(page, title);
    await hrRequest.locator('summary').first().click();
    await hrRequest.getByLabel('Motivo de la decisión').fill('RRHH confirma presupuesto y apertura.');
    await hrRequest.getByRole('button', { name: 'Aprobar en RRHH y abrir vacante', exact: true }).click();
    await expect(hrRequest.locator('summary').first()).toContainText('Aprobada');
    await hrRequest.getByRole('button', { name: 'Ver expediente de vacante', exact: true }).click();
    await expect(page.getByRole('heading', { name: title, exact: true })).toBeVisible();
    await expect(page.getByText('Análisis de problemas · Avanzado', { exact: true }).last()).toBeVisible();
    const popup = page.waitForEvent('popup');
    await page.getByRole('link', { name: 'Ficha imprimible de vacante', exact: true }).click();
    const sheet = await popup;
    sheet.on('pageerror', error => scriptErrors.push(error.message));
    await expect(sheet).toHaveURL(/\/app\/hr\/recruitment\/vacancies\/[a-f0-9-]+\/print$/);
    await expect(sheet.getByRole('heading', { name: title, exact: true })).toBeVisible();
    await expect(sheet.getByText('Analizar y mejorar los procesos operativos.', { exact: true })).toBeVisible();
    await expect(sheet.getByText('Análisis de problemas', { exact: true })).toBeVisible();
    await expect(sheet.getByText('Avanzado', { exact: true })).toBeVisible();
    await sheet.screenshot({ path: testInfo.outputPath('vacancy-desktop.png'), fullPage: true });
    await sheet.pdf({ path: testInfo.outputPath('vacancy.pdf'), format: 'A4', printBackground: true });
    await sheet.setViewportSize({ width: 390, height: 844 });
    await sheet.screenshot({ path: testInfo.outputPath('vacancy-mobile.png'), fullPage: true });
    expect(await sheet.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth + 1)).toBeTruthy();
    expect(scriptErrors).toEqual([]);
    await sheet.close();
  } finally {
    await ownerContext.close();
  }
});

function findRequest(page, title) {
  return page.getByRole('region', { name: 'Solicitudes de personal' }).locator('details')
    .filter({ has: page.locator('summary').filter({ hasText: title }) }).last();
}

async function login(page, email, password, destination) {
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(destination));
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill(password);
  const ready = waitForInteractiveRender(page);
  await page.getByRole('button', { name: 'Iniciar sesión', exact: true }).click();
  await expect(page).toHaveURL(new RegExp(destination.replaceAll('/', '\\/') + '$'));
  await ready;
}

// Matches the existing navigation E2E helper: wait for Blazor's interactive root render.
function waitForInteractiveRender(page) {
  return new Promise((resolve, reject) => {
    const timeout = setTimeout(() => finish(new Error('Blazor no completó el render interactivo.')), 30_000);
    const onWebSocket = socket => {
      if (!socket.url().includes('/_blazor')) return;
      socket.on('framereceived', frame => {
        if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
      });
    };
    const finish = error => {
      clearTimeout(timeout); page.off('websocket', onWebSocket);
      if (error) reject(error); else resolve();
    };
    page.on('websocket', onWebSocket);
  });
}

async function waitForInvite(page, mailpit, email) {
  let found;
  await expect.poll(async () => {
    const response = await page.request.get(`${mailpit}/api/v1/search?query=${encodeURIComponent(email)}`);
    if (!response.ok()) return false;
    const result = await response.json();
    found = result.messages?.find(message => message.Subject === 'Invitación a un espacio de OJunnySyS'
      && message.To?.some(recipient => recipient.Address?.toLowerCase() === email.toLowerCase()));
    return Boolean(found);
  }, { timeout: 30_000, intervals: [250, 500, 1000] }).toBe(true);
  const response = await page.request.get(`${mailpit}/api/v1/message/${encodeURIComponent(found.ID)}`);
  expect(response.ok()).toBeTruthy();
  return response.json();
}
