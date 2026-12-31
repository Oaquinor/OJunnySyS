const {test,expect}=require('@playwright/test');
const {randomUUID}=require('node:crypto');

async function open({page,baseURL},path) {
  // The write scenario must use the disposable local tenant from the project's Playwright setup.
  expect(['localhost','127.0.0.1','[::1]']).toContain(new URL(baseURL).hostname);
  await page.goto('/account/login?returnUrl='+encodeURIComponent(path));
  await page.getByLabel('Correo electrónico').fill('e2e-admin@ojunny.test');
  await page.getByLabel('Contraseña',{exact:true}).fill('E2e-local-2026!');
  const connected=page.waitForEvent('websocket',s=>s.url().includes('/_blazor')).then(s=>
    s.waitForEvent('framereceived',f=>String(f.payload).includes('JS.EndUpdateRootComponents')));
  await page.getByRole('button',{name:'Iniciar sesión'}).click();
  await connected;
  await expect(page).toHaveURL(path);
}
test('directorio móvil conserva la edición y el teclado no llega al fondo', async ({page,baseURL})=>{
  await page.setViewportSize({width:320,height:740});
  await open({page,baseURL},'/app/customers');
  const opener=page.getByRole('button',{name:'Nuevo cliente'});
  await opener.click();
  const editor=page.getByRole('dialog',{name:'Agregar cliente'});
  const first=editor.getByLabel('Nombre',{exact:true});
  await first.fill('Ejemplo local');
  await page.mouse.click(2,2);
  await expect(first).toHaveValue('Ejemplo local');
  await editor.getByRole('button',{name:'Guardar cliente'}).focus();
  await page.keyboard.press('Tab');
  await expect(editor.getByRole('button',{name:'Cerrar'})).toBeFocused();
  await editor.getByRole('button',{name:'Cancelar'}).click();
  await expect(opener).toBeFocused();
  const off=page.getByRole('button',{name:'Desactivar',exact:true}).first();
  await off.click();
  await expect(page.getByRole('dialog',{name:'Desactivar cliente'})).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await expect(off).toBeFocused();
  await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
});
test('búsqueda de módulos con teclado y movimiento reducido',async({page,baseURL})=>{
  await page.emulateMedia({reducedMotion:'reduce',colorScheme:'dark'});
  await open({page,baseURL},'/app');
  await page.keyboard.press('Control+k');
  const search=page.getByLabel('Buscar pantallas');
  await expect(search).toBeFocused();
  await search.fill('agenda');
  await expect(page.locator('#module-switcher')).toContainText('Agenda comercial');
  await expect(page.locator('#module-switcher')).toHaveCSS('animation-name','none');
  await page.keyboard.press('Escape');
  await expect(page.locator('.atelier-module-button')).toBeFocused();
});
test('agenda usa tareas reales y separa vencidas, próximas y sin fecha',async({page,baseURL})=>{
  await page.setViewportSize({width:390,height:844});
  await open({page,baseURL},'/app/crm');
  const customers=await (await page.request.get('/api/v1/customers')).json();
  const suffix=randomUUID().slice(0,8);
  for(const [label,due] of [['Revisar',-2],['Preparar',3],['Coordinar',null]]) {
    const response=await page.request.post('/api/v1/crm/activities',{data:{
      customerId:customers[0].id,kind:4,subject:label+' '+suffix,details:'Ensayo local',
      dueAtUtc:due===null?null:new Date(Date.now()+due*86400000).toISOString()
    }});
    expect(response.status()).toBe(201);
  }
  await page.getByRole('link',{name:'Agenda comercial',exact:true}).last().click();
  const nav=page.getByRole('navigation',{name:'Vencimiento'});
  for(const [title,label] of [['Vencidas','Revisar'],['Próximos 7 días','Preparar'],['Sin fecha','Coordinar']]) {
    await nav.getByRole('link',{name:title}).click();
    const queue=page.getByRole('region',{name:'Pendientes comerciales'});
    await expect(queue).toContainText(label+' '+suffix);
    await expect(queue.getByRole('listitem').filter({hasText:suffix})).toHaveCount(1);
  }
  await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBe(0);
  await page.reload();
  await expect(page.getByText('Coordinar '+suffix)).toBeVisible();
  await page.getByRole('listitem').filter({hasText:suffix}).getByRole('link',{name:/Ver seguimiento/}).click();
  await expect(page).toHaveURL(/crm\?customerId=.*#seguimiento/);
});
test('informe · detalle diario conserva el CSV del período aplicado',async({page,baseURL})=>{
  await open({page,baseURL},'/app/reports');
  const detail=page.getByLabel('Día del detalle');
  test.skip(await detail.count()===0,'Requiere la factura de la prueba de navegación.');
  const csv=page.getByRole('link',{name:/Descargar CSV/});
  const url=await csv.getAttribute('href');
  await detail.selectOption({index:1});
  await expect(page.getByText('Coincide con el neto del día.')).toBeVisible();
  await expect(csv).toHaveAttribute('href',url);
  const documents=page.getByRole('region',{name:'Ventas y notas de crédito del detalle'});
  await page.setViewportSize({width:390,height:844});
  await detail.focus();
  await page.keyboard.press('Tab');
  await expect(documents).toBeFocused();
  await page.keyboard.press('ArrowRight');
  await expect.poll(()=>documents.evaluate(el=>el.scrollLeft)).toBeGreaterThan(0);
  await page.getByLabel('Número de venta o nota').fill('PENDIENTE');
  await page.getByLabel('Número de venta o nota').blur();
  await expect(page.getByText(/Filtros sin aplicar/)).toBeVisible();
  await page.emulateMedia({media:'print'});
  await expect(page.locator('.reports-filter')).toBeHidden();
  await expect(page.locator('.sales-paper-context')).toBeVisible();
  await expect(page.locator('.sales-paper-context')).not.toContainText('PENDIENTE');
  await page.emulateMedia({media:'screen'});
  await expect(csv).toHaveAttribute('href',url);
});
