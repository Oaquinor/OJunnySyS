const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');

const button = (where,name) => where.getByRole('button',{name,exact:true});
const link = (where,name) => where.getByRole('link',{name,exact:true});
test.use({trace:'off',video:'off',screenshot:'off',serviceWorkers:'block'});
test.beforeEach(async ({page,baseURL}) => {
  const local = new URL(baseURL);
  expect(['127.0.0.1','localhost','[::1]']).toContain(local.hostname);
  await page.context().route('**/*',route => new URL(route.request().url()).origin === local.origin
    ? route.continue() : route.abort());
  test.setTimeout(180000);
});

test('Rangos revisa las dos numeraciones por separado sin emitir ni transmitir documentos',async({page},info)=>{
  test.skip(process.env.ASPNETCORE_ENVIRONMENT!=='Development','Solo empresa ficticia y local de ensayo');
  test.skip(process.env.OJUNNYSYS_E2E_LOCAL_INVITATIONS!=='1' || !!process.env.Email__Smtp__Host || !!process.env.OJUNNYSYS_E2E_SMTP_HOST,
    'Solo con enlace de desarrollo local y servidor de ensayo sin SMTP');
  const key = randomUUID().slice(0,10);
  const email = 'inicio-' + key + '@ojunny.test';
  const password = 'Vista-Local9!' + randomUUID();
  await page.goto('/account/register');
  await page.getByLabel('Nombre de la empresa').fill('Inicio de ensayo ' + key);
  await page.getByLabel('Nombre del responsable').fill('Responsable de ensayo');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña',{exact:true}).fill(password);
  await page.getByLabel('Confirma la contraseña').fill(password);
  await button(page,'Crear espacio de prueba').click();
  const confirmation = link(page,'Confirmar correo en este entorno local');
  await expect(confirmation).toBeVisible();
  expect(await confirmation.evaluate(a => a.origin===location.origin && a.pathname==='/account/confirm-email')).toBe(true);
  await confirmation.click();
  await expect(page.getByRole('heading',{name:'Correo confirmado'})).toBeVisible();
  await page.goto('/account/login?returnUrl=%2Fapp');
  await page.getByLabel('Correo electrónico').fill(email);
  await page.getByLabel('Contraseña',{exact:true}).fill(password);
  await Promise.all([waitForInteractiveRender(page),button(page,'Iniciar sesión').click()]);
  await expect(page).toHaveURL('/app');
  const open=path=>Promise.all([waitForInteractiveRender(page),page.goto(path)]);
  for (const [label,path,kind,prefix,digits,closed] of [
    ['Tipo de e-CF','electronic-sequences','32','E32',10,'Inactivo'],
    ['Tipo de NCF','fiscal-sequences','B02','B02',8,'Inactiva']
  ]) {
    await open('/app/settings/'+path);
    const from=page.getByLabel('Primer secuencial');
    const to=page.getByLabel('Último secuencial');
    const year=Number((await page.getByLabel('Válido hasta').inputValue()).slice(0,4));
    expect(year).toBeGreaterThan(2020);
    await page.getByLabel(label).selectOption(kind);
    await from.fill('701');
    await to.fill('700');
    await to.blur();
    const review=page.locator('.fiscal-range-review');
    await expect(review).toContainText('igual o mayor que el primero');
    await to.fill('705');
    await to.blur();
    const first=prefix+String(701).padStart(digits,'0');
    const last=prefix+String(705).padStart(digits,'0');
    await expect(review).toContainText('5 folios en el rango');
    await expect(review).toContainText(first);
    await expect(review).toContainText(last);
    await button(page,'Registrar rango autorizado').click();
    await expect(page.locator('.success-banner')).toContainText(/registrad/i);
    const row=page.locator('.fiscal-ranges tbody tr').filter({hasText:first});
    await expect(row).toHaveCount(1);
    await expect(row.locator('td').nth(4)).toHaveText('5');
    await expect(row.locator('td').nth(2)).toHaveText(first);
    for (const width of [320,390,768,1366]) {
      await page.setViewportSize({width,height:844});
      await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBeLessThanOrEqual(1);
      if(width===390 || width===1366)
        await row.screenshot({path:info.outputPath('serie-'+prefix+'-'+width+'.png'),animations:'disabled'});
    }
    await button(row,'Desactivar').click();
    await expect(row.locator('.status-pill')).toHaveText(closed);
    await open('/app/settings/'+path);
    await expect(row.locator('.status-pill')).toHaveText(closed);
    await expect(button(row,'Desactivar')).toHaveCount(0);
  }
  await open('/app/fiscal/incoming');
  const result=page.locator('time[datetime]').filter({hasText:/\d{2}\/\d{2}\/\d{4}/}).first();
  const initial=await result.getAttribute('datetime');
  await button(page,'Actualizar').press('Enter');
  await expect.poll(async()=>Date.parse(await result.getAttribute('datetime'))).toBeGreaterThan(Date.parse(initial));
  await expect(page.getByText('Todavía no hay documentos recibidos',{exact:true})).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});
