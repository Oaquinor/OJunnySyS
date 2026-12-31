const { test, expect } = require('@playwright/test');
const { randomUUID } = require('node:crypto');
const { openLocalWorkspace, waitForInteractiveRender } = require('./local-workspace');
const { newReceipt } = require('./local-receipt');

const button = (where,name) => where.getByRole('button',{name,exact:true});
const link = (where,name) => where.getByRole('link',{name,exact:true});
test.use({trace:'off',video:'off',screenshot:'off',serviceWorkers:'block'});
test.beforeEach(async ({page,baseURL}) => {
  const local = new URL(baseURL);
  expect(['127.0.0.1','localhost','[::1]']).toContain(local.hostname);
  await page.context().route('**/*',route => new URL(route.request().url()).origin === local.origin
    ? route.continue() : route.abort());
  test.setTimeout(120000);
});

test('Inicio · bajar una sección y cancelar sin cambiar preferencias',async ({page,baseURL}) => {
  await page.setViewportSize({width:390,height:844});
  await openLocalWorkspace(page,baseURL,'/app');
  const editor = page.getByRole('region',{name:'Organiza tu tablero'});
  const sections = editor.locator('ol li');
  const labels = () => sections.locator('label').allTextContents();
  const checks = () => sections.locator('input[type="checkbox"]').evaluateAll(nodes => nodes.map(n => n.checked));
  const open = button(page,'Organizar tablero');
  const sequence = () => page.locator('[data-dashboard-widget]').evaluateAll(nodes => nodes.map(el => el.dataset.dashboardWidget));
  const original = await sequence();
  await open.click();
  await expect(sections).toHaveCount(4);
  const names = await labels();
  const visible = await checks();
  const first = sections.filter({has:page.getByRole('checkbox',{name:names[0].trim(),exact:true})});
  await test.step('A0320 · Desplazar solo la primera sección', async () => {
    await expect(first).toContainText('Posición 1');
    await button(first,'Bajar ' + names[0].trim()).press('Enter');
    await expect(first).toContainText('Posición 2');
    expect(await labels()).toEqual([names[1],names[0],...names.slice(2)]);
    expect(await checks()).toEqual([visible[1],visible[0],...visible.slice(2)]);
  });
  await test.step('A0322 · Descartar tanto visibilidad como orden',async () => {
    const toggle = first.getByRole('checkbox');
    await toggle.setChecked(!visible[0]);
    await expect(toggle).toBeChecked({checked:!visible[0]});
    await button(editor,'Cancelar').click();
    await expect(editor).toHaveCount(0);
    expect(await sequence()).toEqual(original);
    await open.click();
    await expect(first).toContainText('Posición 1');
    expect(await labels()).toEqual(names);
    expect(await checks()).toEqual(visible);
    await Promise.all([waitForInteractiveRender(page),page.reload()]);
    expect(await sequence()).toEqual(original);
  });
});

test('Inicio · abrir ventas y caja desde el acceso del período',async ({page,baseURL},info) => {
  const sale = await newReceipt(page,baseURL,2);
  await Promise.all([waitForInteractiveRender(page),page.goto('/app')]);
  // Vista temporal en la cuenta desechable. No guardar ni restablecer preferencias.
  await button(page,'Organizar tablero').click();
  const settings = page.getByRole('region',{name:'Organiza tu tablero'});
  for (const input of await settings.getByRole('checkbox').all()) await input.check();
  await button(page,'Cerrar organización').click();
  const period = page.getByRole('region',{name:'Período del resumen'});
  await button(period,'Últimos 7 días').click();
  await expect(button(period,'Últimos 7 días')).toHaveAttribute('aria-pressed','true');
  const from = await period.getByLabel('Desde').inputValue();
  const to = await period.getByLabel('Hasta').inputValue();
  const href = '/app/reports?from=' + from + '&to=' + to;
  const receipt = link(page,sale.number);
  await expect(receipt).toHaveAttribute('href','/app/receipts/' + sale.id);
  const drill = page.locator('.home-drill[href="/app/reports?from=' + to + '&to=' + to + '"]');
  await expect(drill).toHaveCount(1);
  for (const width of [320,390,768,1366]) {
    await page.emulateMedia({colorScheme:width === 768 ? 'dark':'light',reducedMotion:width<768 ? 'reduce':'no-preference'});
    await page.setViewportSize({width,height:width < 768 ? 844 : 900});
    await page.evaluate(async () => { await document.fonts.ready; scrollTo(0,0); });
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth-innerWidth)).toBeLessThanOrEqual(1);
    const summary = page.getByRole('region',{name:'Ventas y cartera del período'});
    await expect(summary.getByRole('definition')).toHaveCount(6);
    if (width === 390) {
      const run = button(period,'Aplicar período');
      await expect(run).toBeVisible();
      const filterBox = await run.boundingBox();
      expect(filterBox.width).toBeGreaterThanOrEqual(44);
      expect(filterBox.height).toBeGreaterThanOrEqual(44);
      const total = await summary.locator('.home-net strong').first().boundingBox();
      expect(total.y + total.height).toBeLessThan(615);
    }
    const net=summary.locator('.home-net');
    await expect(net).toBeVisible();
    expect(await net.evaluate(e=>e.scrollWidth-e.clientWidth)).toBeLessThanOrEqual(1);
    const contrast=await net.locator('strong').first().evaluate(e=>{
      const lum=s=>s.match(/[\d.]+/g).slice(0,3).map(Number).map(x=>x/255).map(x=>x<=.04045?x/12.92:Math.pow((x+.055)/1.055,2.4)).reduce((v,x,i)=>v+x*[.2126,.7152,.0722][i],0);
      const a=lum(getComputedStyle(e).color),b=lum(getComputedStyle(e.closest('.home-net')).backgroundColor);
      return (Math.max(a,b)+.05)/(Math.min(a,b)+.05);
    });
    expect(contrast).toBeGreaterThanOrEqual(4.5);
    if (width === 390 || width === 1366) {
      await page.screenshot({path:info.outputPath('inicio-' + width + '.png'),animations:'disabled'});
      await page.screenshot({path:info.outputPath('inicio-completo-' + width + '.png'),fullPage:true,animations:'disabled'});
    }
  }
  await test.step('A0342 · Llevar al informe el período aplicado',async () => {
    await button(page,'Atajos').press('Enter');
    const shortcuts = page.getByRole('complementary',{name:'Accesos rápidos'});
    await expect(shortcuts).toBeFocused();
    const target = shortcuts.getByRole('link',{name:/Ver ventas y caja/});
    await expect(target).toHaveAttribute('href',href);
    await target.click();
    await expect(page).toHaveURL(href);
    await expect(page.getByLabel('Desde',{exact:true})).toHaveValue(from);
    await expect(page.getByLabel('Hasta',{exact:true})).toHaveValue(to);
  });
});

test('Inicio · abrir la primera venta desde una empresa vacía',async ({page,baseURL}) => {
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
  expect(new URL(page.url()).origin).toBe(new URL(baseURL).origin);
  await test.step('A0338 · Entrar al POS desde el estado sin ventas',async () => {
    const recent = page.getByRole('region',{name:'Ventas recientes y accesos rápidos'});
    await expect(recent.getByText('Aún no hay ventas',{exact:true})).toBeVisible();
    await link(recent,'Ir al punto de venta').click();
    await expect(page).toHaveURL('/app/pos');
    await expect(page.getByRole('heading',{name:'Punto de venta',exact:true})).toBeVisible({timeout:60000});
    await expect(page.locator('#pos-modules-open')).toBeVisible({timeout:60000});
  });
});
