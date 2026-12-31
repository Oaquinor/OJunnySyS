const {test,expect} = require('@playwright/test');
const {measureAccount} = require('./measure-account');
test.use({viewport:{width:390,height:844},reducedMotion:'reduce'});
test('acceso móvil oculta la clave con Escape y al salir del campo',async({page})=>{
  await page.goto('/account/login');
  await measureAccount(page,'P081');
  const field=page.getByLabel('Contraseña',{exact:true});
  await field.fill('Ejemplo visual');
  await field.press('Tab');
  const reveal=page.getByRole('button',{name:'Mostrar clave actual'});
  await expect(reveal).toBeFocused();
  await page.keyboard.press('Space');
  await expect(field).toHaveAttribute('type','text');
  await page.keyboard.press('Escape');
  await expect(field).toHaveAttribute('type','password');
  await reveal.click();
  await expect(field).toHaveAttribute('type','text');
  await page.keyboard.press('Tab');
  await expect(field).toHaveAttribute('type','password');
  await expect(field).toHaveValue('Ejemplo visual');
  await page.getByRole('link',{name:/Olvidaste/}).click();
  await expect(page).toHaveURL('/account/forgot-password');
});
test('enlace inválido permite volver al inicio de la recuperación',async({page})=>{
  await page.goto('/account/reset-password');
  await expect(page.getByRole('heading',{name:'El enlace ya no es válido'})).toBeVisible();
  await measureAccount(page,'P083');
  await page.getByRole('link',{name:'Solicitar otro enlace'}).click();
  await expect(page).toHaveURL('/account/forgot-password');
});
test('denegación sin sesión no concede acceso y permite volver con teclado',async({page,baseURL})=>{
  await page.goto('/account/denied');
  await expect(page.getByRole('heading',{name:'Acceso denegado'})).toBeVisible();
  await measureAccount(page,'P096');
  await expect(page.getByRole('button',{name:'Cerrar sesión'})).toHaveCount(0);
  await page.keyboard.press('Tab');
  await expect(page.getByRole('link',{name:'Saltar al contenido'})).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.locator('#form-content')).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('link',{name:'Volver al inicio'})).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(new URL('/',baseURL).href);
  expect((await page.request.get('/api/v1/customers',{maxRedirects:0})).status()).toBe(401);
});
test('el estado sin empresa ofrece volver al inicio de sesión',async({page})=>{
  await page.goto('/account/tenant-unavailable');
  await expect(page.getByRole('heading',{name:'No hay una empresa activa'})).toBeVisible();
  await measureAccount(page,'P089');
  await page.getByRole('button',{name:'Cerrar sesión'}).click();
  await expect(page).toHaveURL(/\/account\/login|\/$/);
});
test('sin JavaScript el acceso conserva la clave nativa y el formulario',async({browser,baseURL})=>{
  const context=await browser.newContext({baseURL,javaScriptEnabled:false,viewport:{width:320,height:700}});
  try {
    const page=await context.newPage();
    await page.goto('/account/login');
    await expect(page.getByLabel('Contraseña',{exact:true})).toHaveAttribute('type','password');
    await expect(page.locator('form[method="post"] input[name="__RequestVerificationToken"]')).toHaveCount(1);
    await expect(page.getByRole('button',{name:'Iniciar sesión'})).toBeEnabled();
  } finally {await context.close();}
});
