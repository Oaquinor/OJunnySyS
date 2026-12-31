const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
async function open(page, route) {
  await page.goto('/account/login?returnUrl=' + encodeURIComponent(route));
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña').fill('E2e-local-2026!');
  const rendered = page.waitForEvent('websocket', socket => socket.url().includes('/_blazor'))
    .then(socket => socket.waitForEvent('framereceived', frame =>
      String(frame.payload).includes('JS.EndUpdateRootComponents')));
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await rendered;
  await expect(page).toHaveURL(route);
}
// Solo para la base de pruebas local y desechable de Playwright.
test('Productos · crea una variante sin copiar identificadores ni existencias y descarta otra', async ({page, baseURL}, info) => {
  test.setTimeout(90000);
  expect(['localhost','127.0.0.1','[::1]']).toContain(new URL(baseURL).hostname);
  await page.setViewportSize({width:390,height:844});
  await open(page, '/app/products');
  expect(new URL(page.url()).origin).toBe(new URL(baseURL).origin);
  const stamp = randomUUID().slice(0, 8).toUpperCase();
  const sku = 'V49-' + stamp;
  const next = sku + '-M';
  const name = 'Camiseta ' + stamp;
  const family = 'Deporte ' + stamp;
  const response = await page.request.post('/api/v1/products', {data:{
    sku, name, category:'Ropa / Deportes', unitPrice:125.5, stockOnHand:4,
    initialUnitCost:38, taxRateOverride:0.12, barcode:'BC-' + stamp,
    imageUrl:new URL('/images/branding/ojunnysy-icon.png',baseURL).href
  }});
  expect(response.status()).toBe(201);
  const read = async () => {
    const response = await page.request.get('/api/v1/products?search=' + sku);
    expect(response.ok()).toBeTruthy();
    return (await response.json()).sort((left, right) => left.sku.localeCompare(right.sku));
  };
  const original = (await read()).find(item => item.sku === sku);
  expect(original.stockOnHand).toBe(4);
  const search = page.getByPlaceholder('Buscar producto, SKU, barras o variante…');
  const bySku = value => page.getByRole('row').filter({has:page.getByRole('cell',{name:value,exact:true})});
  const dialog = page.getByRole('dialog',{name:'Crear variante'});
  const create = value => bySku(value).getByRole('button',{name:/Crear variante de/}).click();
  const input = label => dialog.getByLabel(label);
  const code = dialog.getByLabel('SKU',{exact:true});
  const save = dialog.getByRole('button',{name:'Guardar variante'});
  await search.fill(sku);
  await create(sku);
  await expect(dialog.getByRole('heading',{name:'Crear variante'})).toBeVisible();
  await expect(dialog).toContainText(sku);
  await expect(dialog.getByLabel('Nombre',{exact:true})).toHaveValue(name);
  await expect(input('Grupo de artículos')).toHaveValue('Ropa');
  await expect(input('Subgrupo')).toHaveValue('Deportes');
  await expect(input('Familia de variantes')).toHaveValue(name);
  await expect(input('Variante / atributos')).toHaveValue('');
  await expect(input('Precio de venta')).toHaveValue(/^125\.50?$/);
  await expect(dialog.getByRole('spinbutton',{name:'Tasa personalizada (%)'})).toHaveValue(/^12(\.0+)?$/);
  await expect(code).toHaveValue('');
  await expect(input('Código de barras')).toHaveValue('');
  await expect(dialog.getByPlaceholder('https://.../producto.jpg')).toHaveValue('');
  await expect(input('Existencias iniciales')).toHaveValue('0');
  await expect(input('Costo unitario inicial')).toHaveValue('');
  expect(await dialog.evaluate(node=>node.scrollWidth <= node.clientWidth+1)).toBeTruthy();

  await dialog.evaluate(e=>e.scrollTop=0);
  await page.screenshot({path:info.outputPath('variante-390.png'),animations:'disabled'});
  await code.fill(sku.toLowerCase());
  await save.click();
  await expect(dialog.getByRole('alert')).toContainText('SKU distinto');
  await code.fill(next);
  await save.click();
  await expect(dialog.getByRole('alert')).toContainText('familia y los atributos');
  expect(await read()).toEqual([original]);
  await input('Familia de variantes').fill(family);
  await input('Variante / atributos').fill('Azul M');
  await save.click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText('Variante creada correctamente',{exact:false})).toBeVisible();
  const products = await read();
  expect(products).toHaveLength(2);
  expect(products.find(item=>item.sku===sku)).toEqual(original);
  const added = products.find(item=>item.sku===next);
  expect(added.id).not.toBe(original.id);
  expect(added).toMatchObject({name,category:original.category,unitPrice:125.5,taxRateOverride:0.12,
    stockOnHand:0,variantFamily:family,variantLabel:'Azul M'});
  expect(added.barcode ?? null).toBeNull();
  expect(added.imageUrl ?? null).toBeNull();

  await create(next);
  await expect(input('Familia de variantes')).toHaveValue(family);
  await expect(input('Variante / atributos')).toHaveValue('');
  await expect(code).toHaveValue('');
  await code.fill(sku + '-L');
  await dialog.getByRole('button',{name:'Cancelar'}).click();
  await dialog.getByRole('button',{name:'Descartar cambios'}).click();
  await expect(dialog).toHaveCount(0);
  expect(await read()).toEqual(products);
  await bySku(sku).getByRole('button',{name:'Editar',exact:true}).click();
  const edit = page.getByRole('dialog',{name:'Editor de producto'});
  await expect(edit.getByRole('heading',{name:'Editar producto'})).toBeVisible();
  await expect(edit.getByLabel('SKU',{exact:true})).toHaveValue(sku);
  await expect(edit.getByRole('button',{name:'Guardar producto'})).toBeVisible();
  await edit.getByRole('button',{name:'Cancelar'}).click();
});
