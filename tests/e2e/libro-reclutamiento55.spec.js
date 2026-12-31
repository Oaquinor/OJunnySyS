const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

// Solo el entorno local de ensayo. No se invita a personas, envían correos ni efectúan pagos.
const recruitment = '/app/hr/recruitment';
const suffix = () => randomUUID().slice(0, 8);
const button = (root, name) => root.getByRole('button', { name, exact: true });
const field = (root, name) => root.getByLabel(name, { exact: true });
const day = n => new Date(Date.now() + n * 86400000).toISOString().slice(0, 10);
const localDate = iso => iso.split('-').reverse().join('/');
const positions = page => page.locator('#recruitment-positions');

test.beforeEach(async ({ context, baseURL }) => {
  const origin = new URL(baseURL).origin;
  expect(['127.0.0.1', 'localhost', '[::1]']).toContain(new URL(baseURL).hostname);
  await context.route(/^https?:/, route =>
    new URL(route.request().url()).origin === origin ? route.continue() : route.abort());
});

async function visit(page, path) {
  const ready = page.waitForEvent('websocket', ws => ws.url().includes('/_blazor')).then(ws =>
    ws.waitForEvent('framereceived', frame => String(frame.payload).includes('JS.EndUpdateRootComponents')));
  await page.goto(path);
  await ready;
  await expect(page).toHaveURL(path);
}

async function vacancy(page, title) {
  const root = positions(page);
  await field(root, 'Puesto').fill(title);
  await button(root, 'Crear vacante').click();
  await expect(root.getByRole('heading', { name: title, exact: true })).toBeVisible();
  await expect(root.getByRole('button').filter({ hasText: title })).toHaveAttribute('aria-pressed', 'true');
  await expect(field(root, 'Puesto')).toHaveValue('');
}

async function apply(page, name, email) {
  const root = positions(page);
  await field(root, 'Nombre del candidato').fill(name);
  await field(root, 'Correo de contacto').fill(email);
  await button(root, 'Registrar candidatura').click();
  await expect(root.locator('article h3').first()).toHaveText(name + ' · ' + email);
  await expect(field(root, 'Correo de contacto')).toHaveValue('');
  await expect(field(root, 'Historial de etapas')).toContainText('Postulación');
}

async function printFrom(page, root, label) {
  await page.evaluate(() => {
    window.print55 = null;
    window.addEventListener('beforeprint', () => {
      window.print55 = document.getElementById('ojunnysy-receipt-page-size')?.textContent || 'native';
    }, { once: true });
  });
  await button(root, label).click();
  await expect.poll(() => page.evaluate(() => window.print55)).toBeTruthy();
  return page.evaluate(() => window.print55);
}

test('vacante móvil conserva el perfil y prepara la ficha A4 sin candidaturas', async ({ page, baseURL }, testInfo) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await openLocalWorkspace(page, baseURL, recruitment);
  const root = positions(page);
  const id = suffix();
  const title = 'Analista de compras ' + id;
  const goal = 'Comparar ofertas de proveedores y documentar la decisión de compra.';
  await root.locator('summary').filter({ hasText: 'Perfil del puesto' }).click();
  await field(root, 'Objetivo del puesto').fill(goal);
  await button(root, 'Añadir competencia').click();
  const skills = field(root, 'Competencia');
  await skills.first().fill('Análisis de costos');
  await button(root, 'Añadir competencia').click();
  await skills.nth(1).fill('Descartable');
  await button(root, 'Quitar competencia').nth(1).click();
  await expect(skills).toHaveCount(1);
  await expect(skills).toHaveValue('Análisis de costos');
  await field(root, 'Plazas').fill('2');
  await vacancy(page, title);
  await apply(page, 'Perfil reservado ' + id, 'reservado-' + id + '@example.test');
  await vacancy(page, 'Auxiliar de compras ' + id);
  const choose = root.getByRole('button').filter({ hasText: title });
  await expect(choose).toHaveAttribute('aria-pressed', 'false');
  await choose.click();
  await expect(choose).toHaveAttribute('aria-pressed', 'true');
  await expect(root.getByRole('heading', { name: title })).toBeFocused();
  await expect(root.getByText(goal, { exact: true })).toBeVisible();
  const path = await root.getByRole('link', { name: 'Ficha imprimible de vacante' }).getAttribute('href');
  expect(path).toMatch(/^\/app\/hr\/recruitment\/vacancies\/[\da-f-]+\/print$/);
  await visit(page, path);
  const sheet = page.locator('#vacancy-print-document');
  await expect(sheet).toContainText(title);
  await expect(sheet).toContainText('2 plazas disponibles de 2');
  await expect(sheet).toContainText(goal);
  await expect(sheet.locator('dt')).toHaveText('Análisis de costos');
  await expect(sheet).not.toContainText('Descartable');
  await expect(sheet).not.toContainText('Perfil reservado');
  await expect(sheet).not.toContainText('@example.test');
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  await page.screenshot({ path: testInfo.outputPath('vacante-390.png'), fullPage: true });
  expect(await printFrom(page, sheet, 'Imprimir o guardar como PDF')).toContain('size: 210mm 297mm; margin: 12mm');
  await sheet.getByRole('link', { name: 'Volver a reclutamiento' }).click();
  await expect(page).toHaveURL(recruitment);
  await expect(root.getByRole('button').filter({ hasText: title })).toContainText('0 de 2 cubiertas');
});

test('solicitud de personal conserva la fecha guardada y registra el rechazo con motivo', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, recruitment);
  const panel = page.locator('#staffing-requests');
  const title = 'Puesto temporal ' + suffix();
  const due = day(12);
  await panel.locator('summary').filter({ hasText: 'Nueva solicitud' }).click();
  await panel.getByLabel('Responsable de selección').selectOption({ index: 1 });
  await field(panel, 'Justificación de personal').fill('Refuerzo temporal del equipo de pruebas');
  const titleField = field(panel, 'Posición solicitada');
  await titleField.fill(title);
  await button(panel, 'Añadir posición').click();
  await expect(titleField).toHaveCount(2);
  await titleField.nth(1).fill('Posición retirada');
  await button(panel, 'Quitar posición').nth(1).click();
  await expect(titleField).toHaveCount(1);
  await expect(titleField).toHaveValue(title);
  await expect(button(panel, 'Quitar posición')).toBeDisabled();
  await button(panel, 'Solicitar aprobación').click();
  const row = panel.locator('details').filter({ hasText: title });
  const summary = row.locator('summary');
  await expect(summary).toContainText('Sin fecha');
  await summary.click();
  await button(row, 'Editar asignación').click();
  const date = row.getByLabel('Nueva fecha objetivo');
  await expect(date).toHaveValue('');
  await date.fill(day(7));
  await button(row, 'Cancelar edición').click();
  await expect(date).toHaveCount(0);
  await expect(summary).toContainText('Sin fecha');
  await button(row, 'Editar asignación').click();
  await expect(date).toHaveValue('');
  await date.fill(due);
  await button(row, 'Guardar asignación').click();
  await expect(summary).toContainText(localDate(due));
  await expect(date).toHaveCount(0);
  const resolution = 'Cierre de la necesidad temporal ' + suffix();
  await field(row, 'Motivo de la decisión').fill(resolution);
  await button(row, 'Rechazar solicitud').click();
  await expect(summary).toContainText('Rechazada');
  await expect(row).toContainText('Resolución · ' + resolution);
  await expect(button(row, 'Editar asignación')).toHaveCount(0);
  await visit(page, recruitment);
  await expect(summary).toContainText(localDate(due));
  await summary.click();
  await expect(row.getByText('Resolución · ' + resolution)).toBeVisible();
  await expect(positions(page).getByRole('button').filter({ hasText: title })).toHaveCount(0);
});

test('flujo versionado migra una candidatura y recupera el PDF exacto de la revisión', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, recruitment);
  const id = suffix();
  const root = positions(page);
  await vacancy(page, 'Control de calidad ' + id);
  await apply(page, 'Muestra ' + id, 'muestra-' + id + '@example.test');
  const flow = root.locator('summary').filter({ hasText: 'Configurar flujo' });
  await expect(flow).toContainText('versión 0');
  await flow.click();
  const review = field(root, 'Revisión · Postulación');
  await expect(review).toHaveCount(1);
  await review.fill('Revisar constancia');
  await button(root, 'Añadir paso · Postulación').click();
  await expect(review).toHaveCount(2);
  await review.nth(1).fill('Revisión adicional');
  await button(root, 'Subir · paso 2 de Postulación').click();
  await expect(review.first()).toHaveValue('Revisión adicional');
  await button(root, 'Bajar · paso 1 de Postulación').click();
  await expect(review.first()).toHaveValue('Revisar constancia');
  await button(root, 'Quitar paso · paso 2 de Postulación').click();
  await expect(review).toHaveCount(1);
  await expect(review).toHaveValue('Revisar constancia');
  await field(root, 'Documento obligatorio').first().check();
  await field(root, 'Motivo de la versión').fill('Control documental interno');
  await button(root, 'Publicar versión para nuevas candidaturas').click();
  await expect(flow).toContainText('versión 1');
  await flow.click();
  const version = root.locator('details details').filter({ hasText: 'Versión 1 · Control documental interno' });
  await version.locator('summary').click();
  await expect(version.getByText(/Postulación · Revisar constancia · 5 días · PDF/)).toBeVisible();

  const evidence = root.getByRole('region', { name: 'Evidencias de selección' });
  await expect(evidence.getByRole('heading')).toContainText('v0');
  await evidence.locator('summary').filter({ hasText: 'Comparar con versión 1' }).click();
  await expect(evidence.getByText(/Se conserva la etapa Postulación/)).toBeVisible();
  await field(evidence, 'Motivo del cambio').fill('Aplicar la revisión de constancias');
  await button(evidence, 'Confirmar cambio de flujo').click();
  await expect(evidence.getByRole('heading')).toContainText('v1');
  await expect(evidence).toContainText('Cambio de flujo v0 a v1');
  await expect(evidence).toContainText('PDF obligatorio');

  // Generar un PDF mínimo real en memoria con Chromium, sin contenido del expediente.
  const blank = await page.context().newPage();
  await blank.setContent('<p>Constancia de prueba ' + id + '</p>');
  const bytes = await blank.pdf({ format: 'A4' });
  await blank.close();
  const file = evidence.locator('input[type=file]');
  const attach = () => file.setInputFiles({ name: 'constancia.pdf', mimeType: 'application/pdf', buffer: bytes });
  await attach();
  await expect(evidence.getByLabel('Tipo de documento')).toBeVisible();
  await button(evidence, 'Quitar archivo').click();
  await expect(evidence.getByLabel('Tipo de documento')).toHaveCount(0);
  await expect(file).toHaveValue('');
  await field(evidence, 'Comentario de revisión').fill('Constancia verificada ' + id);
  await field(evidence, 'Requisito comprobado').check();
  await button(evidence, 'Guardar revisión').click();
  await expect(evidence.getByRole('alert')).toContainText('Este requisito exige un documento.');
  await attach();
  await evidence.getByLabel('Tipo de documento').selectOption('Certificate');
  await button(evidence, 'Guardar revisión').click();
  await expect(evidence).toContainText('Postulación · v1 · Comprobado');
  await expect(evidence.getByText('Constancia verificada ' + id, { exact: true })).toBeVisible();
  await evidence.getByLabel('Filtrar expediente').selectOption('Curriculum');
  await expect(evidence).toContainText('Sin documentos para este filtro.');
  await evidence.getByLabel('Filtrar expediente').selectOption('Certificate');
  const download = page.waitForEvent('download');
  await evidence.getByRole('link', { name: /Descargar evidencia · PDF/ }).click();
  const pdf = await download;
  expect(pdf.suggestedFilename()).toMatch(/^evidencia-[\da-f]{32}\.pdf$/);
  const pieces = [];
  for await (const chunk of await pdf.createReadStream()) pieces.push(chunk);
  expect(Buffer.concat(pieces).equals(bytes)).toBe(true);
});

test('agenda de selección pagina expedientes y distingue reprogramación cancelación y descarte', async ({ page, baseURL }) => {
  test.setTimeout(90_000);
  await openLocalWorkspace(page, baseURL, recruitment);
  const id = suffix();
  const root = positions(page);
  const queue = page.locator('#selection-queue');
  const title = 'Operaciones ' + id;
  await vacancy(page, title);
  const name = i => 'Perfil ' + i + ' ' + id;
  const email = i => 'perfil-' + i + '-' + id + '@example.test';
  for (let i = 1; i <= 7; i++) await apply(page, name(i), email(i));
  const query = field(queue, 'Buscar candidatura');
  await query.fill(title);
  await expect(queue.getByRole('status')).toContainText('7 resultados');
  const files = queue.getByRole('button').filter({ hasText: 'Abrir expediente' });
  await expect(files).toHaveCount(6);
  const previous = await files.allTextContents();
  await button(queue, 'Siguiente').click();
  await expect(queue).toContainText('Página 2 de 2');
  await expect(files).toHaveCount(1);
  expect(previous).not.toContain(await files.textContent());
  await button(queue, 'Anterior').click();
  await expect(queue).toContainText('Página 1 de 2');
  await expect(files).toHaveCount(6);
  expect(await files.allTextContents()).toEqual(previous);
  await query.fill(name(1));
  await files.filter({ hasText: name(1) }).click();
  const article = root.locator('article');
  await expect(article.getByRole('heading', { name: name(1) + ' · ' + email(1) })).toBeFocused();
  const select = root.getByRole('button').filter({ hasText: name(2) });
  await select.click();
  await expect(select).toHaveAttribute('aria-pressed', 'true');
  await expect(article.getByRole('heading', { name: name(2) + ' · ' + email(2) })).toBeFocused();

  const notes = field(article, 'Motivo o notas de entrevista');
  const schedule = async (label, date, time, reason, sequence, status) => {
    await field(article, 'Fecha y hora local').fill(date + 'T' + time);
    await article.getByLabel('Entrevistador').selectOption({ index: 1 });
    await notes.fill(reason);
    await button(article, label).click();
    const entry = article.locator('[data-appointment="' + sequence + '"]');
    await expect(entry).toContainText(status + ' · ' + localDate(date) + ' ' + time);
    await expect(entry).toContainText(reason);
    await expect(notes).toHaveValue('');
  };
  await schedule('Programar entrevista', day(5), '10:15', 'Entrevista inicial', 1, 'Programada');
  await schedule('Reprogramar', day(6), '11:30', 'Cambio de disponibilidad', 2, 'Reprogramada');
  await notes.fill('Intento antes de la cita');
  await button(article, 'Marcar realizada').click();
  await expect(page.getByText('La hora de la entrevista todavía no ha llegado.')).toBeVisible();
  await expect(article.locator('[data-appointment]')).toHaveCount(2);
  await notes.fill('Cancelada por solicitud de la persona');
  await button(article, 'Cancelar entrevista').click();
  await expect(article.locator('[data-appointment="3"]')).toContainText('Cancelada · ');
  await expect(article.locator('[data-appointment="3"]')).toContainText('Cancelada por solicitud de la persona');
  await expect(button(article, 'Marcar realizada')).toHaveCount(0);
  const reason = 'Retiro voluntario ' + id;
  await notes.fill(reason);
  await button(article, 'Descartar con motivo').click();
  const history = field(article, 'Historial de etapas');
  await expect(history.locator('li').last()).toContainText('Descartada');
  await expect(history.locator('li').last()).toContainText(reason);
  await query.fill(name(2));
  await expect(queue).toContainText('No hay procesos con estos filtros.');
  const state = queue.getByLabel('Estado del proceso');
  const stage = queue.getByLabel('Etapa actual');
  await state.selectOption('closed');
  await stage.selectOption('Descartada');
  await expect(files).toHaveCount(1);
  await expect(files).toContainText(name(2));
  await expect(files).toContainText('Descarte registrado');
  await button(queue, 'Restablecer filtros').click();
  await expect(query).toHaveValue('');
  await expect(state).toHaveValue('open');
  await expect(stage).toHaveValue('');
  await expect(files).toHaveCount(6);
});

// Respetar el reloj del servidor y la zona indicada en la agenda. No se simula la transición.
test('entrevista cumplida avanza a evaluación y oferta interna hasta el borrador sin alta en nómina', async ({ page, baseURL }) => {
  test.setTimeout(125_000);
  await openLocalWorkspace(page, baseURL, recruitment);
  const id = suffix();
  const root = positions(page);
  const title = 'Expediente local ' + id;
  const name = 'Persona de prueba ' + id;
  const email = 'expediente-' + id + '@example.test';
  await vacancy(page, title);
  await apply(page, name, email);
  const article = root.locator('article');
  const zone = (await article.getByText(/^Agenda · /).innerText()).split('·')[1].trim();
  const instant = Math.ceil((Date.now() + 7000) / 60000) * 60000;
  const stamp = new Intl.DateTimeFormat('sv-SE', {
    timeZone: zone, year: 'numeric', month: '2-digit', day: '2-digit',
    hour: '2-digit', minute: '2-digit', hourCycle: 'h23'
  }).format(instant).replace(' ', 'T');
  await field(article, 'Fecha y hora local').fill(stamp);
  await article.getByLabel('Entrevistador').selectOption({ index: 1 });
  const notes = field(article, 'Motivo o notas de entrevista');
  await notes.fill('Sesión interna de selección');
  await button(article, 'Programar entrevista').click();
  await expect(article.locator('[data-appointment="1"]')).toContainText('Programada · ' + localDate(stamp.slice(0, 10)) + ' ' + stamp.slice(11));
  await expect.poll(() => Date.now(), { timeout: 73000, intervals: [1000] }).toBeGreaterThan(instant + 300);
  await notes.fill('Revisión de experiencia completada');
  await button(article, 'Marcar realizada').click();
  await expect(article.locator('[data-appointment="2"]')).toContainText('Realizada · ');
  await expect(article.locator('[data-appointment="2"]')).toContainText('Revisión de experiencia completada');
  const advance = async (prompt, label, stage, note) => {
    await field(article, prompt).fill(note);
    await button(article, label).click();
    const last = field(article, 'Historial de etapas').locator('li').last();
    await expect(last.locator('strong')).toHaveText(stage);
    await expect(last).toContainText(note);
  };
  await advance('Evaluación humana y fundamento', 'Guardar evaluación', 'Evaluación', 'Competencias revisadas en la entrevista');
  await advance('Condiciones de la oferta interna', 'Registrar oferta interna', 'Oferta', 'Propuesta interna para el ejercicio');
  await advance('Aceptación y motivo de contratación', 'Confirmar contratación', 'Contratación', 'Aceptación sintética sin alta');
  await expect(article).toContainText('Borrador vinculado · sin alta en nómina');
  await expect(root.getByRole('button').filter({ hasText: title })).toContainText('1 de 1 cubiertas');
  await expect(root.getByText('Vacante cubierta', { exact: true })).toBeVisible();
  await expect(button(root, 'Registrar candidatura')).toHaveCount(0);
  await root.locator('summary').filter({ hasText: 'Borradores de empleados' }).click();
  await expect(root.locator('details p').filter({ hasText: email })).toHaveText(name + ' · ' + email);
});

test('capacitación actualiza cursos y limita la inscripción interna al cupo confirmado', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/training');
  const id = suffix();
  const learner = 'Adulto ' + id;
  const course = 'Taller de control ' + id;
  const group = 'Grupo ' + id;
  const input = field(page, 'Nombre del curso');
  for (const title of [course, 'Otro taller ' + id]) {
    await input.fill(title);
    await button(page, 'Crear curso').click();
    await expect(page.getByRole('heading', { name: title, exact: true })).toBeVisible();
    await expect(input).toHaveValue('');
  }
  const pick = page.getByRole('button').filter({ hasText: course });
  await expect(pick).toHaveAttribute('aria-pressed', 'false');
  await pick.click();
  await expect(pick).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('heading', { name: course, exact: true })).toBeVisible();
  await page.locator('summary').filter({ hasText: 'Nueva cohorte' }).click();
  await field(page, 'Grupo').fill(group);
  await field(page, 'Cupo').fill('1');
  await field(page, 'Fecha de inicio').fill(day(2));
  await field(page, 'Fecha de fin').fill(day(9));
  await button(page, 'Abrir cohorte').click();
  const roster = page.locator('article').filter({ hasText: group });
  await expect(roster).toContainText('0 de 1 plazas ocupadas');
  await expect(pick).toContainText('1 cohortes');
  // El alta local posterior a la apertura obliga a recargar el tablero para ver al participante.
  const response = await page.request.post('/api/v1/customers', { data: {
    firstName: learner, lastName: 'Local', email: 'adulto-' + id + '@example.test', phone: '8095550135'
  } });
  expect(response.status()).toBe(201);
  const candidate = roster.locator('option').filter({ hasText: learner });
  await expect(candidate).toHaveCount(0);
  await button(page, 'Actualizar').click();
  await expect(candidate).toHaveCount(1);
  await roster.getByLabel('Cliente participante').selectOption({ label: learner + ' Local' });
  const submit = button(roster, 'Inscribir cliente');
  await expect(submit).toBeDisabled();
  await roster.getByLabel('Confirmo que la persona tiene 18 años o más.').check();
  await submit.click();
  await expect(roster).toContainText('1 de 1 plazas ocupadas');
  await expect(roster).toContainText('Cupo completo');
  await expect(roster.locator('meter')).toHaveAttribute('value', '1');
  await expect(submit).toHaveCount(0);
  await button(page, 'Actualizar').click();
  await expect(page.getByText('Inscripción interna registrada.')).toHaveCount(0);
  await expect(roster.getByText(learner + ' Local', { exact: true })).toHaveCount(1);
});

test('nómina descarta cambios de cálculo y enlaza el recibo de devengo con su asiento', async ({ page, baseURL }) => {
  await openLocalWorkspace(page, baseURL, '/app/hr/payroll');
  const id = suffix();
  const name = 'Empleado de prueba ' + id;
  const code = 'PR-' + id.toUpperCase();
  const create = page.locator('details').filter({ has: page.locator('summary', { hasText: 'Nuevo empleado' }) });
  const summary = create.locator('summary');
  await expect(summary).toBeVisible();
  if (await create.evaluate(el => el.open)) await summary.click();
  await expect(field(create, 'Código')).toBeHidden();
  await summary.click();
  await expect(field(create, 'Código')).toBeVisible();
  await field(create, 'Código').fill(code);
  await field(create, 'Nombre completo').fill(name);
  await field(create, 'Tarifa diaria').fill('125');
  await button(create, 'Guardar empleado').click();
  const employee = page.locator('#payroll-employee');
  await expect(employee.locator('option').filter({ hasText: code })).toHaveCount(1);
  await employee.selectOption({ label: code + ' · ' + name });
  const period = day(-2);
  await field(page, 'Desde').fill(period);
  await field(page, 'Hasta').fill(period);
  const additions = page.getByRole('region', { name: 'Conceptos manuales adicionales' });
  const preview = page.getByRole('region', { name: 'Vista previa del cálculo' });
  await button(additions, 'Añadir concepto').click();
  await additions.getByLabel('Tipo').selectOption('Earning');
  await field(additions, 'Descripción').fill('Refuerzo eventual');
  await field(additions, 'Importe').fill('15');
  await expect(preview).toContainText('Neto estimado: RD$140.00');
  await button(additions, 'Quitar concepto').click();
  await expect(field(additions, 'Importe')).toHaveCount(0);
  await expect(preview).toContainText('Neto estimado: RD$125.00');
  await button(page, 'Calcular período').click();
  const row = page.locator('article').filter({ hasText: name });
  await expect(row).toContainText('Neto RD$125.00');
  await button(row, 'Corregir cálculo').click();
  await expect(employee).toBeDisabled();
  await field(page, 'Bonificación general manual (legado)').fill('50');
  await expect(preview).toContainText('Neto estimado: RD$175.00');
  await button(page, 'Cancelar edición').click();
  await expect(employee).toBeEnabled();
  await expect(preview).toContainText('Neto estimado: RD$125.00');
  await expect(row).toContainText('Neto RD$125.00');
  const report = page.getByRole('region', { name: 'Resumen de nómina' });
  const stage = report.getByLabel('Estado del cálculo');
  const person = report.getByLabel('Filtrar por empleado');
  await person.selectOption({ label: code + ' · ' + name });
  await stage.selectOption('Posted');
  await expect(row).toHaveCount(0);
  await expect(report).toContainText('Sin resultados para esta selección.');
  await button(report, 'Limpiar filtros').click();
  await expect(stage).toHaveValue('');
  await expect(person).toHaveValue('');
  await expect(row).toContainText('Pendiente de revisión');
  await button(row, 'Confirmar revisión').click();
  await button(row, 'Contabilizar nómina').click();
  await expect(row).toContainText('Contabilizada');
  await row.locator('summary').click();
  await expect(row).toContainText('Neto por pagar RD$125.00');
  await expect(row).toContainText('Este documento no acredita pago.');
  await printFrom(page, row, 'Imprimir recibo');
  const journal = row.getByRole('link', { name: 'Ver asiento' });
  const href = await journal.getAttribute('href');
  const entry = new URL(href, baseURL).searchParams.get('entry');
  expect(entry).toMatch(/^[\da-f-]{36}$/);
  await expect(row).toContainText('Referencia ' + entry);
  await journal.click();
  await expect(page).toHaveURL(href);
  const ledger = page.locator('#journal-' + entry);
  await expect(ledger).toHaveJSProperty('open', true);
  await expect(ledger.locator('summary')).toContainText('Nómina del ' + localDate(period));
  await expect(ledger.locator('tbody tr')).toHaveCount(2);
  await expect(ledger.locator('tbody tr').filter({ hasText: '6100' }).locator('td').nth(3)).toContainText('125');
  await expect(ledger.locator('tbody tr').filter({ hasText: '2400' }).locator('td').nth(4)).toContainText('125');
});
