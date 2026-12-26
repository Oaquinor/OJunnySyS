const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

function interactive(page) {
  return new Promise((resolve, reject) => {
    const wait = setTimeout(() => finish(new Error('Blazor no completó el render interactivo.')), 20_000);
    const onSocket = socket => {
      if (socket.url().includes('/_blazor'))
        socket.on('framereceived', frame => {
          if (String(frame.payload).includes('JS.EndUpdateRootComponents')) finish();
        });
    };
    function finish(error) {
      clearTimeout(wait);
      page.off('websocket', onSocket);
      if (error) reject(error); else resolve();
    }
    page.on('websocket', onSocket);
  });
}

test('restaurante prepara por estación y por artículo antes de cobrar sin efectivo', async ({ page }) => {
  test.setTimeout(120_000);
  await page.goto('/account/login?returnUrl=%2Fapp%2Fcash');
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  let rendered = interactive(page);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/app\/cash$/);
  await rendered;
  await page.locator('select').filter({has: page.locator('option[value="MAIN"]')}).selectOption('MAIN', {timeout: 15_000});
  const open = page.getByRole('button', { name: 'Abrir caja', exact: true });
  if (await open.isVisible()) {
    await page.getByLabel('Fondo inicial').fill('100');
    await open.click();
    await expect(page.getByLabel('Efectivo contado')).toBeVisible();
  }

  const registers = await (await page.request.get('/api/v1/pos/client/terminals')).json();
  const register = registers.find(item => item.code === 'MAIN');
  expect(register).toBeTruthy();
  const suffix = randomUUID().slice(0,8);
  const names = ['Plato A','Plato B','Bebida'].map(name => name + ' ' + suffix);
  const products = [];
  for (const [index,name] of names.entries()) {
    const response = await page.request.post('/api/v1/products', {data: {
      sku: 'REST-' + suffix + '-' + index, name, category: 'Pruebas E2E', unitPrice: 100,
      stockOnHand: 10, initialUnitCost: 25, taxRateOverride: 0, initialWarehouseId: register.warehouseId
    }});
    expect(response.status()).toBe(201);
    products.push(await response.json());
  }

  rendered = interactive(page);
  await page.goto('/app/restaurant');
  await rendered;
  const nav = page.getByRole('navigation', {name: 'Vistas de restaurante'});
  await expect(nav).toBeVisible();
  const number = 800 + Math.floor(Math.random() * 200);
  const table = page.locator('article').filter({has: page.getByRole('heading', {name: 'Mesa ' + number, exact: true})});
  await page.getByLabel('Mesa', {exact: true}).fill(String(number));
  await page.getByLabel('Nombre o código').fill(suffix);
  await page.getByRole('button', {name:'Buscar', exact:true}).click();
  for (const [index, station] of [[0,'Kitchen'], [1,'Kitchen'], [2,'Bar']]) {
    const label = page.locator('select').filter({hasText:'Selecciona un producto'});
    await expect(label.locator('option', {hasText:names[index]})).toBeAttached();
    await label.selectOption(products[index].id);
    await page.locator('select').filter({has:page.locator('option[value="Kitchen"]')}).selectOption(station);
    await page.getByRole('button', {name:'Agregar producto'}).click();
  }
  await page.getByRole('button', {name:'Enviar comanda'}).click();
  await expect(table).toBeVisible();
  await nav.getByRole('button', {name:'Caja', exact:true}).click();
  await expect(table.getByRole('button', {name:'Cobrar mesa'})).toHaveCount(0);
  await nav.getByRole('button', {name:'Cocina', exact:true}).click();
  await expect(table.getByText('0 de 2 listos')).toBeVisible();
  await expect(table).not.toContainText(names[2]);
  await table.getByRole('button', {name:'Marcar listo · ' + names[0]}).click();
  await expect(table.getByText('1 de 2 listos')).toBeVisible();
  await table.getByRole('button', {name:'Marcar listo · ' + names[1]}).click();
  await expect(table).not.toBeVisible();
  await nav.getByRole('button', {name:'Barra', exact:true}).click();
  await expect(table.getByText('0 de 1 listos')).toBeVisible();
  await table.getByRole('button', {name:'Marcar listo · ' + names[2]}).click();
  await expect(table).not.toBeVisible();

  await nav.getByRole('button', {name:'Caja', exact:true}).click();
  await expect(table.getByRole('button', {name:'Cobrar mesa'})).toBeVisible();
  const total = (await table.locator('header span').textContent()).replace(/[^\d.]/g,'');
  const payment = table.locator('select').filter({hasText:'Solo efectivo'});
  const card = await payment.locator('option').filter({hasText:/Tarjeta/i}).first().getAttribute('value');
  await payment.selectOption(card);
  await table.getByLabel(/Importe con/).fill(total);
  await table.getByLabel('Referencia del pago').fill('E2E-RESTAURANT-' + suffix);
  await expect(table.getByLabel('Efectivo recibido')).toHaveCount(0);
  await expect(table.getByRole('button', {name:'Cobrar mesa'})).toBeEnabled();
  await table.getByRole('button', {name:'Cobrar mesa'}).click();
  await expect(page.getByRole('link', {name:/Venta registrada · Abrir recibo/})).toBeVisible();
  await expect(table).not.toBeVisible();
});
