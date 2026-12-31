const {test,expect}=require('@playwright/test');
const {randomUUID}=require('node:crypto');
const {openLocalWorkspace}=require('./local-workspace');
const action=(p,name)=>p.getByRole('button',{name,exact:true});
const link=(p,name)=>p.getByRole('link',{name,exact:true});
const visible=(p,name)=>expect(p.getByRole('heading',{name,exact:true})).toBeVisible();
test.use({screenshot:'off',video:'off',trace:'off',serviceWorkers:'block'});
test.beforeEach(async ({page,baseURL})=>{
  const local = new URL(baseURL);
  expect(['127.0.0.1','localhost','[::1]']).toContain(local.hostname);
  await page.context().route('**/*', route=>new URL(route.request().url()).origin===local.origin ? route.continue() : route.abort());
});

test('Portada y acceso · navegación de extremo a extremo por teclado',async({page})=>{
  test.setTimeout(125000);
  const home = async()=>{
    await page.goto('/');
    await expect(page.locator('h1')).toContainText('Tu negocio');
  };
  const activate=async control=>{
    await control.focus();
    await expect(control).toBeFocused();
    await control.press('Enter');
  };
  const check=async(locator,heading)=>{
    await activate(locator);
    await visible(page,heading);
  };
  const reg='Crea el espacio de tu empresa';
  const login='Bienvenido';
  const header=page.locator('header').first();
  const footer=page.locator('footer').last();
  await page.setViewportSize({width:1366,height:850});
  await home();
  for (const [root,hash] of [[header,'plataforma'],[header,'instalable'],[header,'preguntas'],[page.locator('main'),'plataforma'],[footer,'preguntas']]){
    await activate(root.locator('a[href="#'+hash+'"]').first());
    await expect(page).toHaveURL('/#'+hash);
    await expect(page.locator('#'+hash)).toBeInViewport();
  }
  for(const root of [header,footer]){
    await activate(root.locator('a[href="/"]').first());
    await expect(page).toHaveURL('/');
    await expect(page.locator('h1')).toBeInViewport();
    await activate(root.locator('a[href="#preguntas"]').first());
    await expect(page).toHaveURL('/#preguntas');
  }
  await check(header.locator('a[href^="/account/login"]'),login);
  await check(link(page,'Crea tu empresa de prueba'),reg);
  await activate(link(page,'Volver al sitio'));
  await expect(page.locator('h1')).toContainText('Tu negocio');
  await check(header.locator('a[href="/account/register"]'),reg);
  await check(link(page,'Inicia sesión'),login);
  await check(link(page,'Reenviar confirmación de correo'),'Solicita otro enlace');
  await check(link(page,'Volver a iniciar sesión'),login);
  await check(link(page,'¿Olvidaste tu contraseña?'),'Recupera tu acceso');
  await check(link(page,'Volver a iniciar sesión'),login);
  await page.setViewportSize({width:390,height:844});
  for(const label of ['Crear mi espacio de prueba','Crear mi espacio','Crear espacio de prueba','Ya tengo una cuenta','Acceso a la plataforma']){
    await home();
    const origin = label==='Acceso a la plataforma' ? footer : page.locator('main');
    await check(link(origin,label),label.startsWith('Crear')?reg:login);
  }
});

test('Retorno al POS · acceso manual tras recuperar la conexión',async({page,baseURL})=>{
  test.setTimeout(115000);
  await openLocalWorkspace(page,baseURL,'/app/sales');
  await page.goto('/offline.html');
  await link(page,'Ir al punto de venta al reconectar').click();
  await expect(page).toHaveURL('/app/pos');
  await expect(page.locator('#pos-search')).toBeEnabled({timeout:65000});
});

test('Acceso de ensayo · registro y recuperación de la misma cuenta sin SMTP',async({page})=>{
  test.setTimeout(115000);
  test.skip(process.env.OJUNNYSYS_E2E_LOCAL_INVITATIONS!=='1' || !!process.env.Email__Smtp__Host || !!process.env.OJUNNYSYS_E2E_SMTP_HOST,
    'Solo entorno de ensayo con invitaciones locales sin SMTP');
  const id = randomUUID().slice(0,10);
  const contact='ensayo-'+id+'@ojunny.test';
  const secret=()=> 'Prueba-VT!'+randomUUID()+'9';
  const initial=secret();
  const follow=async(text,path)=>{
    const dest=link(page,text);
    await expect(dest).toBeVisible();
    expect(await dest.evaluate((a,p)=>a.origin===location.origin && a.pathname===p,path)).toBe(true);
    await dest.click();
  };
  await page.goto('/account/register');
  await page.getByLabel('Nombre de la empresa').fill('Ensayo '+id);
  await page.getByLabel('Nombre del responsable').fill('Prueba de acceso');
  await page.getByLabel('Correo electrónico').fill(contact);
  await page.getByLabel('Contraseña',{exact:true}).fill(initial);
  await page.getByLabel('Confirma la contraseña').fill(initial);
  await action(page,'Crear espacio de prueba').click();
  await visible(page,'Revisa tu correo');
  const resend = link(page,'solicitar una nueva confirmación');
  const [other] = await Promise.all([page.context().waitForEvent('page'),resend.click({modifiers:['ControlOrMeta']})]);
  await visible(other,'Solicita otro enlace');
  await other.getByLabel('Correo electrónico').fill(contact);
  await action(other,'Enviar instrucciones').click();
  await visible(other,'Revisa tu correo');
  await link(other,'Volver a OJunnySyS').click();
  await expect(other.locator('h1')).toContainText('Tu negocio');
  await other.close();
  await follow('Confirmar correo en este entorno local','/account/confirm-email');
  await visible(page,'Correo confirmado');
  await link(page,'Iniciar sesión').click();
  await visible(page,'Bienvenido');
  await link(page,'¿Olvidaste tu contraseña?').click();
  await page.getByLabel('Correo electrónico').fill(contact);
  await action(page,'Enviar instrucciones').click();
  await visible(page,'Revisa tu correo');
  const [back] = await Promise.all([page.context().waitForEvent('page'),link(page,'Volver a iniciar sesión').click({modifiers:['ControlOrMeta']})]);
  await visible(back,'Bienvenido');
  await back.close();
  await follow('Restablecer contraseña','/account/reset-password');
  await visible(page,'Crea una contraseña nueva');
  const replacement=secret();
  await page.getByLabel('Nueva contraseña',{exact:true}).fill(replacement);
  await page.getByLabel('Confirma la contraseña',{exact:true}).fill(replacement);
  await action(page,'Guardar contraseña').click();
  await visible(page,'Contraseña actualizada');
  await link(page,'Iniciar sesión').click();
  await visible(page,'Bienvenido');
});
