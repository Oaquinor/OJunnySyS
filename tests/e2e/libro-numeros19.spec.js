const { openLocalWorkspace } = require('./local-workspace');
const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');

test('ventas localiza el folio exacto en dos cajas y conserva el número oficial y la búsqueda textual', async ({ page, baseURL }) => {
  test.setTimeout(125000);
  // Este recorrido crea dos cajas y tres facturas solo en la base desechable del proyecto.
  await openLocalWorkspace(page, baseURL, '/app/sales');
  const suffix = randomUUID().slice(0, 8).toUpperCase();
  const registers = await (await page.request.get('/api/v1/pos/registers')).json();
  const warehouseId = registers[0].warehouseId;
  const create = async (path, data, status = 201) => {
    const response = await page.request.post('/api/v1/' + path, { data });
    expect(response.status()).toBe(status);
    return response.json();
  };
  const customer = await create('customers', {
    firstName: 'Referencia 1 ' + suffix, lastName: 'Prueba', email: 'folio-' + suffix + '@example.test', phone: '8095550108'
  });
  const first = await create('pos/registers', { code: 'F1' + suffix, name: 'Primera ' + suffix, warehouseId });
  const second = await create('pos/registers', { code: 'F2' + suffix, name: 'Segunda ' + suffix, warehouseId,
    saleNumberPrefix: 'DOC-' + suffix + '-', numberWidth: 4 });
  const product = await create('products', { sku:'NR-' + suffix, name:'Producto ' + suffix, category:'Pruebas',
    unitPrice:30, stockOnHand:10, initialUnitCost:5, taxRateOverride:0, initialWarehouseId:warehouseId });
  const issue = async registerCode => {
    const invoice = { customerId:customer.id, registerCode, dueDate:'2099-12-31', lines:[{productId:product.id, quantity:1}] };
    const preview = await create('sales/invoices/preview', invoice, 200);
    return create('sales/invoices/', { idempotencyKey:randomUUID(), invoice, expectedPricingVersion:preview.pricingVersion }, 200);
  };
  const a = await issue(first.code);
  const b = await issue(second.code);
  const c = await issue(first.code);
  expect(a.number).toBe('V-' + first.code + '-000001');
  expect(b.number).toBe('DOC-' + suffix + '-0001');
  expect(c.number).toBe('V-' + first.code + '-000002');

  const search = page.locator('#sales-search');
  const ledger = page.getByRole('region', {name:'Historial de ventas'});
  const row = sale => ledger.getByRole('row').filter({hasText:sale.number});
  await page.setViewportSize({width:390, height:844});
  for (const input of ['1', '000001', '#1', 'VT-1', 'vt-000001']) {
    await search.fill(input);
    await expect(ledger.getByText('Folio exacto VT-1')).toBeVisible();
    await expect(row(a)).toContainText('Caja ' + first.code);
    await expect(row(b)).toContainText('Caja ' + second.code);
    await expect(row(a).getByText('VT-1', { exact:true })).toBeVisible();
    await expect(row(b).getByText('VT-1', { exact:true })).toBeVisible();
    await expect(row(c)).toHaveCount(0);
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBe(0);
    // Fuerza el cambio de consulta entre alias para no reutilizar una aserción anterior.
    await search.fill(c.number);
    await expect(row(c)).toBeVisible();
    await expect(row(a)).toHaveCount(0);
  }
  await page.setViewportSize({width:1440, height:900});
  await search.fill('1');
  await expect(row(c)).toHaveCount(0);
  await verifySalesControls(page,search);
  await page.setViewportSize({width:1440,height:900});
  await ledger.getByRole('button',{name:'Buscar como texto'}).click();
  await expect(row(c)).toBeVisible();
  await ledger.getByRole('button',{name:'Buscar folio exacto'}).click();
  await expect(row(c)).toHaveCount(0);
  await ledger.getByLabel('Filtrar por estado').selectOption('Voided');
  await expect(row(a)).toHaveCount(0);
  await ledger.getByLabel('Filtrar por estado').selectOption('Completed');
  await expect(row(a)).toBeVisible();
  await search.fill('Referencia 1 ' + suffix);
  await expect(row(c)).toBeVisible();
  await row(b).getByRole('link',{name:'Ver factura ' + b.number + ' de caja ' + second.code}).click();
  await expect(page.locator('#invoice-print-document')).toContainText(b.number);
});

// Uses the sales from this test, so the checks also run on a fresh database.
async function verifySalesControls(page,input) {
  for(const width of [1440,1366,1280,1190,1024,768,390,320]){
    await page.setViewportSize({width,height:790});
    await input.focus();
    const measured=await input.evaluate(field=>{
      const line=e=>{
        const range=document.createRange();
        range.selectNodeContents(e);
        const tops=Array.from(range.getClientRects()).filter(r=>r.width>1&&r.height>0).map(r=>r.top);
        return tops.length>0 && Math.max(...tops)-Math.min(...tops)<6 && e.scrollWidth<=e.clientWidth+1;
      };
      const match=sel=>Array.from(document.querySelectorAll(sel));
      const select = document.querySelector('.sales-filter select');
      const style = getComputedStyle(select);
      const box = field.parentElement.getBoundingClientRect(), other = select.getBoundingClientRect();
      return {
        aligned: getComputedStyle(field.parentElement).alignItems==='center'
          && (style.appearance!=='base-select' || style.alignItems==='center')
          && ['left','start'].includes(style.textAlign) && Math.abs(box.height-other.height)<=1
          && (innerWidth<=920 || Math.abs(box.top-other.top)<=1),
        focus:getComputedStyle(field).outlineStyle==='none' && getComputedStyle(field).boxShadow==='none' && getComputedStyle(field.parentElement).outlineStyle!=='none',
        anchors:match('.sale-documents a').every(line),
        headers:innerWidth<1190||match('.sales-register th').every(line),
        screen:document.documentElement.scrollWidth<=innerWidth,
        icons:match('.sales-match button, .workspace-page-actions .button, .sale-documents a').every(e=>e.querySelector('svg'))
      };
    });
    expect(measured,'Ancho '+width).toEqual({aligned:true,focus:true,anchors:true,headers:true,screen:true,icons:true});
  }
}
