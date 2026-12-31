const { expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace } = require('./local-workspace');

// Solo con la semilla local desechable. La venta a crédito no registra pagos.
async function newReceipt(page,baseURL,quantity=1,multiple=false) {
  await openLocalWorkspace(page,baseURL,'/app/sales');
  expect(new URL(page.url()).origin).toBe(new URL(baseURL).origin);
  const code = 'IMP53-' + randomUUID().slice(0,8).toUpperCase();
  async function create(path,data,status=201) {
    const result = await page.request.post('/api/v1/' + path,{data,maxRedirects:0});
    expect(result.status(),path).toBe(status);
    return result.json();
  }
  const registers = await (await page.request.get('/api/v1/pos/registers?includeInactive=false')).json();
  const register = registers.find(x=>x.code==='MAIN') ?? registers[0];
  const customer = await create('customers',{firstName:'Muestra ' + code,lastName:'Ensayo',
    email:code.toLowerCase() + '@example.test',phone:'8095550132'});
  const product = await create('products',{sku:code,name:'Cafetera de filtro · Serie Ámbar',category:'Ensayo',unitPrice:30,
    initialUnitCost:10,stockOnHand:2,taxRateOverride:0,initialWarehouseId:register.warehouseId});
  const invoice = {customerId:customer.id,registerCode:register.code,dueDate:'2099-12-31',
    lines:[{productId:product.id,quantity}]};
  if(multiple) {
    const other = await create('products',{sku:'F-'+code,name:'Filtro de acero',category:'Ensayo',unitPrice:10,
      initialUnitCost:5,stockOnHand:2,taxRateOverride:0,initialWarehouseId:register.warehouseId});
    invoice.lines.push({productId:other.id,quantity:1});
  }
  const preview = await create('sales/invoices/preview',invoice,200);
  return create('sales/invoices/',{invoice,expectedPricingVersion:preview.pricingVersion,
    idempotencyKey:randomUUID()},200);
}

async function loadReceipt(page,sale) {
  const ready = page.waitForEvent('websocket',s=>s.url().includes('/_blazor')).then(s=>
    s.waitForEvent('framereceived',f=>String(f.payload).includes('JS.EndUpdateRootComponents')));
  await page.goto('/app/receipts/' + sale.id);
  await ready;
  await expect(page.locator('article.receipt-paper')).toContainText(sale.number);
}


module.exports = { newReceipt, loadReceipt };
