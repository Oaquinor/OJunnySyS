const { randomUUID } = require('node:crypto');
const { test, expect } = require('@playwright/test');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

const action = (scope, name) => scope.getByRole('button', { name, exact: true });
const link = (scope, name) => scope.getByRole('link', { name, exact: true });
const key = () => randomUUID().slice(0, 8).toUpperCase();

async function visit(page, path) {
  await Promise.all([waitForInteractiveRender(page), page.goto(path)]);
  await expect(page).toHaveURL(path);
}

async function bankSection(page, label, anchor) {
  await link(page.locator('[aria-label="Secciones de bancos"]'), label).click();
  await expect(page).toHaveURL('/app/banking#' + anchor);
  const target = page.locator('#' + anchor);
  await expect(target).toBeInViewport();
  return target;
}

test('bancos cuadra un depósito del mayor y permite deshacer antes de cerrar y exportar', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(150_000);
  await page.setViewportSize({ width: 1366, height: 900 });
  await openLocalWorkspace(page, baseURL, '/app/accounting');
  const suffix = key();
  const asset = '10B-' + suffix;
  const liability = '2P-' + suffix;
  const bankName = 'Banco local ' + suffix;
  const reference = 'EST-' + suffix;
  const description = 'Depósito de prueba ' + suffix;
  const catalog = page.locator('#catalogo');
  const journal = page.locator('#asiento');
  const day = await journal.getByLabel('Fecha', { exact: true }).inputValue();

  // Las dos cuentas son exclusivas de esta prueba. El asiento no usa saldos preexistentes.
  for (const [code, name, type] of [[asset, 'Banco QA', 'Asset'], [liability, 'Contrapartida QA', 'Liability']]) {
    await catalog.getByLabel('Código').fill(code);
    await catalog.getByLabel('Nombre').fill(name);
    await catalog.getByLabel('Tipo').selectOption(type);
    await action(catalog, 'Agregar cuenta').click();
    await expect(catalog.locator('tbody tr').filter({ hasText: code })).toContainText(name);
  }
  const assetRow = catalog.locator('tbody tr').filter({ hasText: asset });
  await action(assetRow, 'Desactivar cuenta ' + asset).click();
  await expect(assetRow).toContainText('Inactiva');
  await expect(journal.getByLabel('Cuenta de línea 1').locator('option').filter({ hasText: asset })).toHaveCount(0);
  await action(assetRow, 'Activar cuenta ' + asset).click();
  await expect(assetRow).toContainText('Activa');
  await journal.getByLabel('Descripción').fill(description);
  await journal.getByLabel('Cuenta de línea 1').selectOption({ label: asset + ' · Banco QA' });
  await journal.getByLabel('Cuenta de línea 2').selectOption({ label: liability + ' · Contrapartida QA' });
  await journal.getByLabel('Débito de línea 1').fill('125.50');
  await journal.getByLabel('Crédito de línea 2').fill('125.50');
  await action(journal, 'Publicar asiento').click();
  await expect(page.getByRole('status').filter({ hasText: 'quedó publicado y balanceado' })).toBeVisible();
  const entry = page.locator('details[id^="journal-"]').filter({ hasText: description });
  await entry.locator('summary').click();
  await expect(entry.locator('table')).toContainText(asset);
  await expect(entry.locator('table')).toContainText(liability);
  const entryNumber = (await entry.locator('summary span').first().innerText()).trim();
  expect(entryNumber).toBeTruthy();

  await visit(page, '/app/banking');
  const accounts = await bankSection(page, 'Cuentas bancarias', 'cuentas-bancarias');
  await accounts.getByLabel('Nombre de la cuenta').fill(bankName);
  await accounts.getByLabel('Banco o institución').fill('Entidad de prueba');
  await accounts.getByLabel('Últimos cuatro dígitos').fill('0055');
  await accounts.getByLabel('Cuenta contable').selectOption({ label: asset + ' · Banco QA' });
  await action(accounts, 'Agregar cuenta').click();
  const bank = accounts.locator('tbody tr').filter({ hasText: bankName });
  await expect(bank).toContainText(asset);
  await expect(bank).toContainText('0055');
  await action(bank, 'Desactivar').click();
  await expect(bank).toContainText('Inactiva');
  await expect(page.locator('#nueva-conciliacion option').filter({ hasText: bankName })).toHaveCount(0);
  await action(bank, 'Activar').click();
  await expect(bank).toContainText('Activa');
  const statement = await bankSection(page, 'Nueva conciliación', 'nueva-conciliacion');
  const date = day.split('-').reverse().join('/');
  await statement.locator('input[type=file]').setInputFiles({
    name: 'extracto-' + suffix + '.csv', mimeType: 'text/csv',
    buffer: Buffer.from('Fecha de transacción;Descripción;Débito RD$;Crédito RD$;No. Referencia\n'
      + date + ';' + description + ';;125,50;DP-' + suffix),
  });
  await expect(statement.getByLabel(/Columna de créditos/)).toHaveValue('3');
  await statement.getByLabel('Formato de fecha').selectOption('DayMonthYear');
  await statement.getByLabel('Formato decimal').selectOption('DecimalComma');
  await action(statement, 'Validar e importar 1 fila').click();
  const movement = statement.locator('tbody tr');
  await expect(movement).toHaveCount(1);
  await expect(movement.first().getByPlaceholder(/Depósito/)).toHaveValue(description);
  await action(statement, 'Agregar movimiento').click();
  await expect(movement).toHaveCount(2);
  await movement.last().getByPlaceholder(/Depósito/).fill('Línea temporal');
  await action(movement.last(), 'Quitar movimiento').click();
  await expect(movement).toHaveCount(1);
  await expect(movement.getByPlaceholder(/Depósito/)).toHaveValue(description);
  await expect(action(movement, 'Quitar movimiento')).toBeDisabled();
  await statement.getByLabel('Cuenta bancaria').selectOption({ label: bankName + ' · ' + asset });
  await statement.getByLabel('Referencia del estado').fill(reference);
  await statement.getByLabel('Balance inicial').fill('0');
  await statement.getByLabel('Balance final').fill('125.50');
  await action(statement, 'Guardar estado bancario').click();
  await expect(page).toHaveURL(/\/app\/banking\/reconciliations\/[\da-f-]+$/i);
  const line = page.locator('tbody tr').filter({ hasText: 'DP-' + suffix });
  const close = action(page, 'Cerrar conciliación');
  await expect(close).toBeDisabled();
  await medirConciliacion(page, testInfo, 'pendiente');
  const match = line.getByRole('combobox', { name: 'Asiento para ' + description });
  for (const undo of [true, false]) {
    await expect(line).toContainText('Pendiente');
    const option = match.locator('option').filter({ hasText: entryNumber });
    await expect(option).toHaveCount(1);
    await match.selectOption(await option.getAttribute('value'));
    await action(line, 'Conciliar').click();
    await expect(line).toContainText(entryNumber);
    await expect(line).toContainText('Conciliado');
    await expect(close).toBeEnabled();
    if (undo) {
      await action(line, 'Deshacer').click();
      await expect(close).toBeDisabled();
      await expect(page.getByText('Se deshizo la conciliación de ese movimiento.')).toBeVisible();
    }
  }
  await medirConciliacion(page, testInfo, 'lista');
  await close.click();
  await expect(page.getByText(/Conciliación cerrada el/)).toBeVisible();
  await expect(close).toHaveCount(0);
  await expect(action(line, 'Deshacer')).toHaveCount(0);
  await medirConciliacion(page, testInfo, 'cerrada');
  const file = page.waitForEvent('download');
  await action(page, 'Exportar conciliación CSV').click();
  const download = await file;
  expect(download.suggestedFilename()).toMatch(/^conciliacion-\d{8}-[\da-f]{32}\.csv$/i);
  const chunks = [];
  for await (const chunk of await download.createReadStream()) chunks.push(chunk);
  const csv = Buffer.concat(chunks).toString('utf8').replaceAll('"', '');
  expect(csv).toContain('Resumen,' + bankName + ',' + day + ',' + reference + ',' + asset + ',Conciliado');
  expect(csv).toContain('Estado bancario,' + description + ',' + day + ',DP-' + suffix + ',' + entryNumber + ',Conciliado,');
  expect(csv).toMatch(/Diferencia \(libros menos ajustado\)[^\r\n]*,0\.00(?:\r?\n|$)/);
  expect(csv).toMatch(/Estado bancario,[^\r\n]*,125\.50(?:\r?\n|$)/);
  await link(page, 'Volver a bancos').click();
  await expect(page).toHaveURL('/app/banking');
  // La ruta cambia antes de que termine la carga de las filas y se asiente el diseño.
  await expect(page.locator('#historial-conciliaciones tbody')).toContainText(reference);
  const history = await bankSection(page, 'Historial', 'historial-conciliaciones');
  const closed = history.locator('tbody tr').filter({ hasText: reference });
  await expect(closed).toContainText('1 / 1 conciliado');
  await link(closed, 'Ver detalle').click();
  await expect(line).toContainText(entryNumber);
  await expect(action(line, 'Deshacer')).toHaveCount(0);
  await link(page, 'Libro contable').click();
  await expect(page).toHaveURL('/app/accounting');
  await expect(entry.locator('summary')).toContainText(entryNumber);
});

async function localPost(page, path, data, status = 200) {
  const response = await page.request.post('/api/v1/' + path, { data });
  expect(response.status(), path).toBe(status);
  return response.json();
}

test('cartera aplica el corte y comprueba la reversión de un abono sintético', async ({ page, baseURL }, testInfo) => {
  test.setTimeout(210_000);
  const path = '/app/receivables';
  await openLocalWorkspace(page, baseURL, path);
  const suffix = key();
  const cutoff = page.getByLabel('Fecha de corte');
  const today = await cutoff.getAttribute('max');
  const date = new Date(today + 'T00:00:00Z');
  date.setUTCDate(date.getUTCDate() - 1);
  const yesterday = date.toISOString().slice(0, 10);
  const customer = await localPost(page, 'customers', {
    firstName: 'Cartera ' + suffix, lastName: 'Local', email: 'cartera-' + suffix + '@example.test', phone: '8095550136',
  }, 201);
  const locations = await (await page.request.get('/api/v1/pos/registers')).json();
  const register = await localPost(page, 'pos/registers', {
    code: 'R5' + suffix, name: 'Caja cartera ' + suffix, warehouseId: locations[0].warehouseId,
  }, 201);
  const item = await localPost(page, 'products', {
    sku: 'CT-' + suffix, name: 'Artículo cartera ' + suffix, category: 'Pruebas', unitPrice: 100,
    stockOnHand: 2, initialUnitCost: 25, taxRateOverride: 0, initialWarehouseId: register.warehouseId,
  }, 201);
  const cash = (await (await page.request.get('/api/v1/pos/client/payment-options')).json()).find(m => m.code === 'cash');
  const session = await localPost(page, 'cash/sessions', { registerCode: register.code, openingFloat: 0 });
  const invoice = { customerId: customer.id, registerCode: register.code, dueDate: today, lines: [{ productId: item.id, quantity: 1 }] };
  const preview = await localPost(page, 'sales/invoices/preview', invoice);
  expect(preview.total).toBe(100);
  const sale = await localPost(page, 'sales/invoices/', {
    idempotencyKey: randomUUID(), invoice, expectedPricingVersion: preview.pricingVersion,
    initialReceipt: { idempotencyKey: randomUUID(), amount: 25, paymentMethodId: cash.id, registerCode: register.code },
  });
  expect(sale.balanceDue).toBe(75);
  const history = page.getByRole('region', { name: 'Historial de cobros' });
  const original = history.locator('article').filter({ hasText: suffix }).filter({ hasNotText: 'Reversión de' });
  await expect(original).toHaveCount(0);
  await action(page, 'Actualizar').click();
  await expect(original).toContainText(sale.number);
  const number = (await original.locator('strong').first().innerText()).split(' · ')[0];
  expect(number).toBeTruthy();
  await cutoff.fill(yesterday);
  await action(page, 'Consultar corte').click();
  await expect(page.getByText('Corte histórico de solo consulta.')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Saldo por cobrar al ' + yesterday.split('-').reverse().join('/') })).toBeVisible();
  await expect(history).toHaveCount(0);
  await expect(action(page, 'Abonar')).toHaveCount(0);
  await action(page, 'Volver a hoy').click();
  await expect(original).toContainText(number);
  await expect(page.getByRole('heading', { name: 'Saldo por cobrar al ' + today.split('-').reverse().join('/') })).toBeVisible();
  const receivable = page.getByRole('region', { name: 'Facturas de clientes' }).locator('tbody tr').filter({ hasText: sale.number });
  await expect(receivable.getByText('VT-1',{exact:true})).toBeVisible();
  await expect(receivable.getByRole('link',{name:sale.number,exact:true})).toContainText(sale.number);
  await expect(receivable.locator('td').nth(7)).toContainText(/75[.,]00/);
  const opening = page.waitForEvent('popup');
  await link(receivable, 'Estado de cuenta').click();
  const statement = await opening;
  await expect(statement).toHaveURL('/app/reports/customer-statement?customerId=' + customer.id + '&cutoff=' + today);
  await expect(statement.getByRole('heading', { level: 2, name: customer.name })).toBeVisible();
  await statement.close();
  const ledger = original.getByRole('link', { name: /Ver asiento/ });
  const destination = await ledger.getAttribute('href');
  const posting = await ledger.getAttribute('title');
  expect(posting).toBeTruthy();
  await ledger.click();
  await expect(page).toHaveURL(destination);
  const detail = page.locator(new URL(destination, baseURL).hash);
  await expect(detail.locator('table')).toBeVisible();
  await expect(detail.locator('summary')).toContainText(posting);
  await expect(detail.locator('table')).toContainText(sale.number);

  await visit(page, path);
  await action(original, 'Revertir cobro').click();
  const reason = original.getByLabel('Motivo de la reversión');
  const confirm = action(original, 'Confirmar reversión');
  await reason.fill('ABC');
  await expect(confirm).toBeDisabled();
  await action(original, 'Cancelar').click();
  await expect(confirm).toHaveCount(0);
  await expect(receivable.locator('td').nth(7)).toContainText(/75[.,]00/);
  await action(original, 'Revertir cobro').click();
  await expect(reason).toHaveValue('');
  await reason.fill('Corrección de efectivo ' + suffix);
  await confirm.click();
  await expect(history.getByText('Reversión de ' + number, { exact: true })).toHaveCount(1);
  await expect(action(original, 'Revertir cobro')).toHaveCount(0);
  await expect(receivable.locator('td').nth(7)).toContainText(/100[.,]00/);
  const closed = await localPost(page, 'cash/sessions/' + session.id + '/close', { countedCash: 0 });
  expect(closed.expectedCash).toBe(0);
  expect(closed.difference).toBe(0);
  for (const width of [320,768,390]) {
    await page.setViewportSize({ width, height: 844 });
    await expect.poll(()=>receivable.evaluate(tr=>{const el=tr.closest('[role=region]');return el.scrollWidth-el.clientWidth})).toBe(0);
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
    expect((await receivable.getByLabel('Importe del abono').boundingBox()).height).toBeGreaterThanOrEqual(44);
  }
  await receivable.evaluate(el=>el.scrollIntoView({block:'start',behavior:'instant'}));
  const pay=action(receivable,'Abonar');
  await expect.poll(()=>pay.evaluate(el=>{
    const b=el.getBoundingClientRect();
    if(el.contains(document.elementFromPoint(b.left+b.width/2,b.top+b.height/2))) return 'visible';
    const out=[];
    for(let node=el;node;node=node.parentElement){
      const rect=node.getBoundingClientRect();
      out.push([node.tagName,node.className,rect.top,rect.bottom,node.scrollHeight,getComputedStyle(node).overflowY]);
    }
    return JSON.stringify(out);
  })).toBe('visible');
  await expect(pay).toBeInViewport({ratio:0.98});
  await expect(receivable.getByLabel('Referencia del pago')).toBeInViewport({ratio:0.98});
  await page.screenshot({path:testInfo.outputPath('abono-390.png'),animations:'disabled'});
  await history.getByText('Reversión de ' + number, { exact: true }).scrollIntoViewIfNeeded();
  await page.screenshot({ path: testInfo.outputPath('cartera-390.png') });
  await page.setViewportSize({ width: 1366, height: 900 });
  await link(original, sale.number).click();
  await expect(page).toHaveURL('/app/receipts/' + sale.id);
  await expect(page.getByText(sale.number, { exact: false }).first()).toBeVisible();
  await visit(page, path);
  await link(receivable, sale.number).click();
  await expect(page).toHaveURL('/app/receipts/' + sale.id);
  await expect(page.getByText(sale.number, { exact: false }).first()).toBeVisible();
  await visit(page, path);
  await receivable.getByLabel('Importe del abono').fill('100');
  await receivable.getByLabel('Medio de cobro').selectOption({ label: 'Transferencia' });
  await receivable.getByLabel('Referencia del pago').fill('TR-' + suffix);
  await action(receivable, 'Abonar').click();
  await expect(history).toContainText('TR-' + suffix);
  await expect(receivable).toHaveCount(0);
});

async function medirConciliacion(page, testInfo, estado) {
  const inicial = page.viewportSize();
  const control = page.getByRole('region', { name: 'Control de cierre', exact: true });
  const pendiente = estado === 'pendiente';
  const cerrada = estado === 'cerrada';
  expect(['pendiente', 'lista', 'cerrada']).toContain(estado);
  const valores = control.locator('dl[aria-label="Saldos al corte"] dd');
  const diferencia = control.getByRole('status').locator('strong');
  const cerrar = control.getByRole('button', { name: 'Cerrar conciliación', exact: true });
  const lineas = page.locator('#movimientos-bancarios');
  await expect(control).toBeVisible();
  await expect(control.getByRole('progressbar', { name: 'Movimientos vinculados' })).toHaveAttribute('value', pendiente ? '0' : '1');
  await expect(valores).toHaveCount(4);
  // Saldo del estado, neto de partidas pendientes, ajustado y mayor.
  const importe = texto => {
    const magnitud = Number(texto.replace(/[^\d.,]/g,'').replace(',', '.'));
    expect(texto).toMatch(/\d[.,]\d{2}/);
    return /[-−(]/.test(texto) ? -magnitud : magnitud;
  };
  const saldos = (await valores.allTextContents()).map(importe);
  expect(saldos).toEqual(pendiente ? [125.5, 125.5, 251, 125.5] : [125.5, 0, 125.5, 125.5]);
  expect(importe(await diferencia.innerText())).toBe(saldos[3] - saldos[2]);
  await expect(lineas).toContainText(pendiente ? '1 movimiento · 1 pendiente' : '1 movimiento · 0 pendientes');
  if (cerrada) {
    await expect(cerrar).toHaveCount(0);
    await expect(control).toContainText('Conciliación cerrada el');
  } else if (pendiente) {
    await expect(cerrar).toBeDisabled();
    await expect(control).toContainText('Vincula el movimiento bancario pendiente.');
  } else {
    await expect(cerrar).toBeEnabled();
    await expect(control).toContainText('Puedes cerrar la conciliación.');
  }
  try {
    const anchos = pendiente ? [320, 390, 768, 1366] : [390, 1366];
    for (const width of anchos) {
      await page.setViewportSize({ width, height: width < 768 ? 844 : 900 });
      await page.evaluate(async () => {
        await document.fonts.ready;
        await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
      });
      const medidas = await page.evaluate(() => {
        const selector = '#workspace-body, [aria-label="Control de cierre"], [aria-label="Saldos al corte"], #movimientos-bancarios, #workspace-body table, #workspace-body tbody tr, #workspace-body button, #workspace-body select';
        const problemas = [...document.querySelectorAll(selector)].flatMap((nodo,indice) => {
          const r = nodo.getBoundingClientRect();
          if (!r.width || !r.height) return [];
          const exceso = nodo.scrollWidth - nodo.clientWidth;
          const fuera = r.left < -1 || r.right > document.documentElement.clientWidth + 1;
          return fuera || (exceso > 1 && nodo.tagName !== 'SELECT') ? [{indice, elemento:nodo.tagName, exceso, fuera}] : [];
        });
        return {
          excesoPagina: document.documentElement.scrollWidth - document.documentElement.clientWidth,
          problemas,
          movil: getComputedStyle(document.querySelector('#movimientos-bancarios tbody tr')).display,
        };
      });
      expect(medidas.excesoPagina, estado + ' ' + width).toBeLessThanOrEqual(1);
      expect(medidas.problemas, estado + ' ' + width).toEqual([]);
      expect(medidas.movil).toBe(width < 1280 ? 'grid' : 'table-row');
      const comparacion = await control.locator('dl').boundingBox();
      const cifra = await diferencia.boundingBox();
      if (width < 768) expect(comparacion.y).toBeGreaterThan(cifra.y + cifra.height);
      else expect(comparacion.x).toBeGreaterThan(cifra.x + cifra.width);
      if (width === 390 || width === 1366) {
        await page.evaluate(() => window.scrollTo({top:0, behavior:'instant'}));
        await page.screenshot({ path:testInfo.outputPath('banco-' + estado + '-' + width + '.png'), animations:'disabled' });
      }
    }
  } finally {
    if (inicial) await page.setViewportSize(inicial);
  }
}
