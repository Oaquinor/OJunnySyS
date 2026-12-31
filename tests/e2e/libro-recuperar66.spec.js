const { test, expect } = require('@playwright/test');
const { randomUUID, createHash } = require('node:crypto');
const fs = require('node:fs');
const { trial } = require('./libro-trial66');
const { waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', video: 'off', screenshot: 'off', serviceWorkers: 'block' });
const button = (scope, name) => scope.getByRole('button', { name, exact: true });
const link = (scope, name) => scope.getByRole('link', { name, exact: true });
const hash = value => createHash('sha256').update(value).digest('hex').toUpperCase();

async function createCompany(page, company, email) {
  const password = 'Local-66!' + randomUUID();
  await page.goto('/account/register');
  await page.getByLabel('Nombre de la empresa').fill(company);
  await page.getByLabel('Nombre del responsable').fill('Responsable de ensayo');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill(password);
  await page.getByLabel('Confirma la contraseña').fill(password);
  await button(page, 'Crear espacio de prueba').click();
  const confirmation = link(page, 'Confirmar correo en este entorno local');
  await expect(confirmation).toBeVisible();
  expect(await confirmation.evaluate(a => a.origin === location.origin && a.pathname === '/account/confirm-email')).toBe(true);
  await confirmation.click();
  await expect(page.getByRole('heading', { name: 'Correo confirmado' })).toBeVisible();
  await page.goto('/account/login?returnUrl=%2Fapp');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña', { exact: true }).fill(password);
  await Promise.all([waitForInteractiveRender(page), button(page, 'Iniciar sesión').click()]);
  await expect(page).toHaveURL('/app');
}

test('A0263 A0261 A0344 A0345 · recuperar, cancelar y descargar dos archivos de ensayo', async ({ page, baseURL }) => {
  test.skip(process.env.OJ66_FIXTURE !== '1', 'Solo con la base sintética explícita del lote 66.');
  const sql = trial(baseURL);
  await page.context().route('**/*', route => new URL(route.request().url()).origin === baseURL
    ? route.continue() : route.abort());
  const key = randomUUID().replaceAll('-', '');
  const company = 'Ensayo fiscal ' + key;
  const email = 'fiscal-' + key + '@ojunny.test';
  await createCompany(page, company, email);

  // Datos generados aquí. Exige un único propietario confirmado de la empresa recién creada.
  const owner = sql(`SELECT t.Id, u.Id FROM Tenants t JOIN AspNetUsers u ON u.TenantId = t.Id
    WHERE t.Name = '${company}' AND t.OwnerEmail = '${email}' AND u.Email = t.OwnerEmail AND u.EmailConfirmed = 1;`);
  if (!/^[a-f0-9-]{36}\t[a-f0-9-]{36}$/i.test(owner)) throw new Error('Empresa de ensayo no identificada.');
  const [tenant, user] = owner.split('\t');
  const attempt = randomUUID(), record = randomUUID();
  const folio = 'E310000000066';
  // Marcadores sin firma. Se prueban lectura, descarga y auditoría, nunca la recepción ni la firma fiscal.
  const xml = `<Ensayo sinFirma="true" tipo="ECF">${key}</Ensayo>`;
  const ack = `<Ensayo sinFirma="true" tipo="ARECF">${key}</Ensayo>`;
  sql(`START TRANSACTION;
    INSERT INTO ElectronicFiscalCertificationAttempts
      (Id,TenantId,SubmittedByUserId,ScenarioName,DocumentType,XmlSha256,Status,SubmissionAttempts,CreatedAtUtc)
      VALUES ('${attempt}','${tenant}','${user}','Ensayo-66.xml','32','${hash('ensayo-' + key)}',0,0,UTC_TIMESTAMP());
    INSERT INTO ReceivedElectronicFiscalDocuments
      (Id,TenantId,DocumentType,IssuerRnc,BuyerRnc,ElectronicNcf,XmlSha256,SignedXml,SignedAcknowledgementXml,CreatedAtUtc,ReceivedAtUtc)
      VALUES ('${record}','${tenant}','31','000000001','000000002','${folio}','${hash(xml)}','${xml}','${ack}',UTC_TIMESTAMP(),UTC_TIMESTAMP());
    COMMIT;`);

  const open = url => Promise.all([waitForInteractiveRender(page), page.goto(url)]);
  await open('/app/settings/electronic-certification');
  const row = page.locator('tr').filter({ has: page.locator('strong', { hasText: 'Ensayo-66.xml' }) });
  const recover = button(row, 'Recuperar TrackId');
  const field = page.getByLabel('TrackId consultado en CerteCF');
  const query = button(page, 'Consultar sin reenviar');
  await test.step('A0263 · abrir el formulario por teclado y revisar el estado inicial', async () => {
    await expect(row).toContainText('Preparado');
    await expect(recover.locator('svg[data-oj-icon="search"]')).toBeVisible();
    await expect(field).toHaveCount(0);
    await recover.press('Enter');
    await expect(field).toHaveValue('');
    await expect(field).toHaveAttribute('maxlength', '120');
    await expect(field).toHaveAttribute('autocomplete', 'off');
    await expect(query).toBeDisabled();
    await field.fill('   ');
    await field.blur();
    await expect(query).toBeDisabled();
  });
  await test.step('A0261 · cancelar el borrador sin consultar ni transmitir', async () => {
    await field.fill('ENSAYO-66-LOCAL');
    await field.blur();
    await expect(query).toBeEnabled();
    const cancel = button(page.locator('form').filter({ has: field }), 'Cancelar');
    await expect(cancel).toHaveAttribute('type', 'button');
    await expect(cancel.locator('svg[data-oj-icon="close"]')).toBeVisible();
    await cancel.click();
    await expect(field).toHaveCount(0);
    await expect(query).toHaveCount(0);
    await recover.click();
    await expect(field).toHaveValue('');
    await expect(query).toBeDisabled();
    expect(sql(`SELECT COUNT(*) FROM ElectronicFiscalCertificationAttempts WHERE Id='${attempt}' AND TenantId='${tenant}'
      AND Status=0 AND TrackId IS NULL AND SubmissionAttempts=0 AND LastCheckedAtUtc IS NULL AND SubmittedAtUtc IS NULL AND Revision=0;`)).toBe('1');
  });

  await open('/app/fiscal/incoming');
  const incoming = page.locator('tr').filter({ hasText: folio });
  await expect(incoming).toHaveCount(1);
  for (const [action, label, kind, filename, payload, event] of [
    ['A0344', 'XML firmado', 'document', folio + '.xml', xml, 'IncomingFiscalDocumentRead'],
    ['A0345', 'ARECF', 'acknowledgement', 'ARECF-' + folio + '.xml', ack, 'IncomingFiscalAcknowledgementRead'],
  ]) {
    await test.step(action + ' · descargar ' + label + ' y comprobar la auditoría', async () => {
      const control = link(incoming, label);
      const url = '/api/v1/electronic-fiscal/incoming/' + record + '/' + kind;
      await expect(control).toHaveAttribute('href', url);
      await expect(control.locator('svg[data-oj-icon="download"]')).toBeVisible();
      const [download] = await Promise.all([page.waitForEvent('download'), control.click()]);
      expect(download.suggestedFilename()).toBe(filename);
      expect(download.url()).toBe(baseURL + url);
      expect(await download.failure()).toBeNull();
      expect(fs.readFileSync(await download.path()).equals(Buffer.from(payload))).toBe(true);
      await download.delete();
      expect(sql(`SELECT COUNT(*) FROM TenantAuditEvents WHERE TenantId='${tenant}' AND ActorUserId='${user}'
        AND EntityId='${record}' AND EventCode='${event}' AND Result='ReadSucceeded';`)).toBe('1');
    });
  }
});
