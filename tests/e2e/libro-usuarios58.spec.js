const { test, expect } = require('@playwright/test');
const { randomUUID, createHash } = require('node:crypto');
const { inflateRawSync } = require('node:zlib');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

test.use({ trace: 'off', screenshot: 'off', video: 'off', serviceWorkers: 'block' });
const retention = '/app/document-retention';
const audit = '/app/audit';
const approvals = '/api/v1/expense-approvals';
const button = (root, name) => root.getByRole('button', { name, exact: true });
const dialog = (page, name) => page.getByRole('dialog', { name, exact: true });
const row = (page, text) => page.locator('tbody tr').filter({ has: page.getByText(text, { exact: true }) });
const visit = (page, url) => Promise.all([waitForInteractiveRender(page), page.goto(url)]);
const hash = buffer => createHash('sha256').update(buffer).digest('hex');
async function checkResponsive(page) {
  for(const width of [320,390,768,1366]) {
    await page.emulateMedia({colorScheme:width===390?'dark':'light',reducedMotion:width===320?'reduce':'no-preference'});
    await page.setViewportSize({width,height:850});
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth-innerWidth)).toBe(0);
  }
}
const guid = /^[0-9a-f-]{36}$/i;

test.beforeEach(async ({ page, baseURL }) => {
  test.setTimeout(190_000);
  const target = new URL(baseURL);
  expect(['localhost', '127.0.0.1', '[::1]']).toContain(target.hostname);
  await page.context().route('**/*', route => new URL(route.request().url()).origin === target.origin
    ? route.continue() : route.abort());
  await openLocalWorkspace(page, baseURL, '/app/expenses');
});
test.afterEach(async ({ page }) => { await page.close(); });

// No se aprueba ni contabiliza ningún gasto. Solo se cancelan solicitudes creadas aquí.
async function fixture(page, count) {
  const form = page.locator('form').filter({ has: page.getByLabel('Monto antes de impuesto') });
  const category = form.getByLabel('Categoría contable');
  await category.selectOption({ index: 1 });
  const expenseAccountId = await category.inputValue();
  expect(guid.test(expenseAccountId)).toBe(true);
  const issuedOn = await form.getByLabel('Fecha', { exact: true }).inputValue();
  const tag = randomUUID().slice(0, 12);
  // PNG distintos porque cada solicitud deduplica por contenido y admite cinco.
  const images = await page.evaluate(n => {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 1;
    const context = canvas.getContext('2d');
    return Array.from({ length: n }, (_, i) => {
      context.fillStyle = 'rgb(' + (10 + i) + ',90,100)';
      context.fillRect(0, 0, 1, 1);
      return canvas.toDataURL('image/png').split(',')[1];
    });
  }, count);
  return async () => {
    const files = [];
    for (let i = 0; i < count; i += 5) {
      const created = await page.request.post(approvals, { maxRedirects: 0, data: {
        issuedOn, description: 'Conservación QA ' + tag + '-' + i, subtotal: 1.25,
        justification: 'Ensayo local sin pago ni aprobación', expenseAccountId,
      } });
      expect(created.status()).toBe(201);
      const own = await created.json();
      expect(guid.test(own.id) && guid.test(own.requestedByUserId)).toBe(true);
      const path = approvals + '/' + own.id;
      try {
        for (let j = i; j < Math.min(count, i + 5); j++) {
          const fileName = 'archivo-' + tag + '-' + j + '.png';
          const added = await page.request.post(path + '/attachments', { maxRedirects: 0,
            data: { fileName, contentType: 'image/png', content: images[j] } });
          expect(added.status()).toBe(201);
          const attachment = await added.json();
          expect(attachment.fileName).toBe(fileName);
          expect(guid.test(attachment.id)).toBe(true);
          const bytes = Buffer.from(images[j], 'base64');
          expect(attachment.sha256.toLowerCase()).toBe(hash(bytes));
          files.push({ fileName, bytes, issuedOn, number: own.number, actor: own.requestedByUserId,
            url: path + '/attachments/' + attachment.id, id: attachment.id.replaceAll('-', '') });
        }
      } finally {
        const cancelled = await page.request.post(path + '/cancel?expectedRevision=' + own.revision, { maxRedirects: 0 });
        expect(cancelled.status()).toBe(200);
      }
    }
    return files;
  };
}

// Solo las dos entradas del ZIP de prueba generado por ZipArchive. Sin extraer al disco.
function readArchive(zip) {
  const end = zip.length - 22;
  expect(zip.readUInt32LE(end)).toBe(0x06054b50);
  expect(zip.readUInt16LE(end + 10)).toBe(2);
  let index = zip.readUInt32LE(end + 16);
  const entries = new Map();
  for (let i = 0; i < 2; ++i) {
    expect(zip.readUInt32LE(index)).toBe(0x02014b50);
    const method = zip.readUInt16LE(index + 10);
    expect([0, 8]).toContain(method);
    const length = zip.readUInt32LE(index + 20);
    const nameLength = zip.readUInt16LE(index + 28);
    const name = zip.toString('utf8', index + 46, index + 46 + nameLength);
    const local = zip.readUInt32LE(index + 42);
    expect(zip.readUInt32LE(local)).toBe(0x04034b50);
    const start = local + 30 + zip.readUInt16LE(local + 26) + zip.readUInt16LE(local + 28);
    const data = zip.subarray(start, start + length);
    entries.set(name, method === 8 ? inflateRawSync(data, { maxOutputLength: 4096 }) : data);
    index += 46 + nameLength + zip.readUInt16LE(index + 30) + zip.readUInt16LE(index + 32);
  }
  return entries;
}

async function readOwn(page, file) {
  const response = await page.request.get(file.url, { maxRedirects: 0 });
  expect(response.status()).toBe(200);
  expect((await response.body()).equals(file.bytes)).toBe(true);
  await response.dispose();
}

test('conservación bloquea libera y verifica el archivo exportado y su evento de auditoría', async ({ page }) => {
  const create = await fixture(page, 1);
  await visit(page, retention);
  const [file] = await create();
  const document = row(page, file.fileName);
  await expect(document).toHaveCount(0);
  await button(page, 'Actualizar').click();
  await expect(document).toContainText(file.number);
  await expect(document).toContainText('Sin bloqueo');
  await expect(document).toContainText('Rev. 1');

  const block = dialog(page, 'Aplicar bloqueo legal');
  const reason = block.getByLabel('Motivo requerido');
  const hold = 'Revisión local ' + file.number;
  const release = 'Revisión finalizada ' + file.number;
  await button(document, 'Bloquear').click();
  await reason.fill(hold);
  await page.mouse.click(3, 3);
  await expect(reason).toHaveValue(hold);
  await button(block, 'Cancelar').click();
  await expect(block).toBeHidden();
  await expect(document).toContainText('Sin bloqueo');
  await button(document, 'Bloquear').click();
  await expect(reason).toHaveValue('');
  await reason.press('Escape');
  await expect(block).toBeHidden();
  await button(document, 'Bloquear').click();
  await reason.fill(hold);
  await button(block, 'Confirmar').click();
  await expect(document).toContainText('Bloqueo legal activo');
  await expect(document).toContainText(hold);
  await expect(document).toContainText('Rev. 2');
  await button(document, 'Liberar').click();
  const unlock = dialog(page, 'Liberar bloqueo legal');
  await unlock.getByLabel('Motivo requerido').fill(release);
  await button(unlock, 'Confirmar').click();
  await expect(document).toContainText('Liberado: ' + release);
  await expect(document).toContainText('Sin bloqueo');
  await expect(document).toContainText('Rev. 3');
  const history = dialog(page, 'Historial del bloqueo');
  const show = button(document, 'Historial de bloqueo: ' + file.fileName);
  await show.click();
  await expect(history.locator('tbody tr')).toHaveCount(2);
  await expect(history.locator('tbody tr').filter({ hasText: hold })).toContainText('Bloqueo aplicado');
  await expect(history.locator('tbody tr').filter({ hasText: release })).toContainText('Bloqueo liberado');
  await page.mouse.click(3, 3);
  await expect(history).toBeVisible();
  await button(history, 'Cerrar').click();
  await expect(history).toBeHidden();
  await show.click();
  await button(history, 'Cerrar').press('Escape');
  await expect(history).toBeHidden();

  await readOwn(page, file);
  const log = await page.context().newPage();
  await visit(log, audit + '?actor=' + file.actor);
  const event = row(log, file.id);
  await expect(event.filter({ hasText: 'PrivateAttachmentRead' })).toHaveCount(1);
  const remove = log.getByRole('link', { name: 'Quitar filtro de usuario' });
  await remove.click();
  await expect(log).toHaveURL(audit);
  await expect(remove).toBeHidden();
  const filters = log.getByRole('form', { name: 'Filtros del historial' });
  const start = filters.getByLabel('Desde (UTC)');
  const end = filters.getByLabel('Hasta (UTC)');
  const apply = button(filters, 'Aplicar filtros');
  await start.fill('2030-01-01');
  await end.fill('2020-01-01');
  await expect(log.getByText(/Hay filtros pendientes/)).toBeVisible();
  await apply.click();
  await expect(log.getByText(/La fecha inicial no puede superar/)).toBeVisible();
  await expect(event.filter({ hasText: 'PrivateAttachmentRead' })).toHaveCount(1);
  await start.fill('2019-01-01');
  await apply.click();
  await expect(log.getByText('No hay eventos para mostrar')).toBeVisible();
  await button(filters, 'Limpiar filtros').click();
  await expect(start).toHaveValue('');
  await expect(end).toHaveValue('');
  await expect(event.filter({ hasText: 'PrivateAttachmentRead' })).toHaveCount(1);
  const entity = filters.getByLabel('Tipo de registro');
  await entity.fill('SinEventos' + randomUUID());
  await button(filters, 'Aplicar filtros').click();
  await expect(log.getByText('No hay eventos para mostrar')).toBeVisible();
  await entity.fill('ExpenseApprovalAttachment');
  await filters.getByRole('combobox', { name: 'Acción', exact: true }).selectOption({ label: 'Seguridad' });
  await button(filters, 'Aplicar filtros').click();
  await expect(event).toHaveCount(1);
  await expect(event).toContainText('Seguridad');
  await expect(event).toContainText('PrivateAttachmentRead');
  await event.getByText('Identificador y traza').press('Enter');
  await expect(event.getByText(file.id,{exact:true})).toBeVisible();
  await checkResponsive(log);
  const exported = event.filter({ hasText: 'PrivateAttachmentArchiveExport' });
  const [download] = await Promise.all([
    page.waitForEvent('download'),
    document.getByRole('link', { name: 'Exportar archivo y manifiesto: ' + file.fileName, exact: true }).click(),
  ]);
  const chunks = [];
  for await (const chunk of await download.createReadStream()) chunks.push(chunk);
  const entries = readArchive(Buffer.concat(chunks));
  expect(entries.get('document/' + file.fileName).equals(file.bytes)).toBe(true);
  const manifest = JSON.parse(entries.get('manifest.json').toString('utf8'));
  expect(manifest).toMatchObject({ schemaVersion: 1, category: 'ExpenseApproval', fileName: file.fileName,
    contentType: 'image/png', documentNumber: file.number, documentDate: file.issuedOn,
    sizeBytes: file.bytes.length, sha256: hash(file.bytes) });
  await expect(exported).toHaveCount(0);
  await button(log, 'Actualizar').click();
  await expect(exported).toHaveCount(1);
  await expect(exported).toContainText('ReadSucceeded');
  await expect(exported).toContainText('ExpenseApprovalAttachment');
  await expect(exported).toContainText('Seguridad');
  await log.close();
});

test('conservación y auditoría avanzan y vuelven conservando el lote de origen', async ({ page }) => {
  const create = await fixture(page, 26);
  const files = await create();
  // MySQL can give several files the same creation time. The secondary ID sort breaks that tie.
  const first = page.getByText(/^Página 1 de \d+$/);
  const second = page.getByText(/^Página 2 de \d+$/);
  await visit(page, retention);
  const names=page.locator('tbody td[data-ledger-label="Archivo"] > span');
  await expect(names).toHaveCount(25);
  const firstNames=await names.allTextContents();
  expect(new Set(firstNames).size).toBe(25);
  const absent=files.filter(x=>!firstNames.includes(x.fileName));
  expect(absent).toHaveLength(1);
  const oldest=absent[0], latest=files.find(x=>x.fileName===firstNames[0]);
  expect(latest).toBeDefined();
  await expect(row(page, latest.fileName)).toHaveCount(1);
  await expect(row(page, oldest.fileName)).toHaveCount(0);
  const query = page.getByLabel('Buscar en esta página');
  await query.fill(oldest.fileName);
  await expect(page.getByText('Sin coincidencias en esta página.')).toBeVisible();
  await query.fill(latest.fileName);
  await expect(page.locator('tbody tr')).toHaveCount(1);
  const match = row(page, latest.fileName);
  await match.getByText('Huella SHA-256').click();
  await expect(match.locator('code')).toBeVisible();
  await checkResponsive(page);
  expect((await match.locator('code').innerText()).toLowerCase()).toBe(hash(latest.bytes));
  await button(page, 'Limpiar búsqueda').click();
  await expect(query).toHaveValue('');
  await expect(page.locator('tbody tr')).toHaveCount(25);
  await expect(button(page, 'Anterior')).toBeDisabled();
  await button(page, 'Siguiente').click();
  await expect(second).toBeVisible();
  await expect(row(page, oldest.fileName)).toHaveCount(1);
  await expect(row(page, latest.fileName)).toHaveCount(0);
  expect((await names.allTextContents()).filter(n=>firstNames.includes(n))).toHaveLength(0);
  await button(page, 'Anterior').click();
  await expect(first).toBeVisible();
  await expect(row(page, latest.fileName)).toHaveCount(1);
  await expect(row(page, oldest.fileName)).toHaveCount(0);

  await expect(names).toHaveText(firstNames);

  // Si la empresa está recién sembrada completar solo lo necesario para cruzar 50 eventos.
  await visit(page, audit);
  const count = page.getByText(/^\d+ eventos encontrados$/);
  const total = parseInt(await count.innerText(), 10);
  for (let i = 0; i < 50 - total; ++i) await readOwn(page, files[i % 25]);
  await readOwn(page, latest);
  await button(page, 'Actualizar').click();
  const marker = row(page, latest.id).filter({ hasText: 'PrivateAttachmentRead' });
  await expect(marker).toHaveCount(1);
  await expect(page.locator('tbody tr')).toHaveCount(50);
  await expect(button(page, 'Anterior')).toBeDisabled();
  await button(page, 'Siguiente').click();
  await expect(second).toBeVisible();
  await expect(page.locator('tbody tr').first()).toBeVisible();
  await expect(marker).toHaveCount(0);
  await button(page, 'Anterior').click();
  await expect(first).toBeVisible();
  await expect(marker).toHaveCount(1);
  await expect(button(page, 'Anterior')).toBeDisabled();
});
