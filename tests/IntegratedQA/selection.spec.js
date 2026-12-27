const {test,expect}=require('@playwright/test');
const path='/app/hr/recruitment';
const run=Date.now().toString().slice(-7);
const job='Coordinación de almacén '+run, name='Persona Ficticia '+run, email='prueba'+run+'@example.test';
const out=process.env.REPORT_PROOF+'/';
async function login(page,user){
 await page.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await page.locator('input[type=email]').fill(user+'@ojunny.test');
 await page.locator('input[type=password]').fill(process.env['QA_PASSWORD_'+user.replaceAll('-','_').toUpperCase()]);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 if(user==='cashier'){await expect(page).toHaveURL(/denied/);return;}
 await expect(page).toHaveURL(/hr\/recruitment/);
 await expect(page.locator('section[aria-label="Seguimiento de selección"]')).toBeVisible();
 await page.waitForTimeout(1800);
}

const queue=p=>p.getByRole('region',{name:'Seguimiento de selección'});
for(const [user,width] of [['e2e-admin',1366],['manager',390]]){
 test(user+' seguimiento',async({page})=>{
 await page.setViewportSize({width,height:800});
 await login(page,user);
 const q=queue(page);
 const cards=q.getByRole('button',{name:/Abrir expediente/});
 await expect(cards).toHaveCount(1);
 await expect(cards.first()).toContainText('Oferta');
 await q.getByLabel('Estado del proceso').selectOption('closed');
 await expect(cards).toHaveCount(5);
 await q.getByLabel('Etapa actual').selectOption('Descartada');
 await expect(cards).toHaveCount(1);
 await q.getByPlaceholder('Nombre o puesto').fill('sin coincidencias prueba 5346');
 await expect(q.getByText('No hay procesos con estos filtros.')).toBeVisible();
 await q.getByRole('button',{name:'Restablecer filtros'}).click();
 await expect(cards).toHaveCount(1);
 await q.getByLabel('Estado del proceso').selectOption('all');
 await expect(cards).toHaveCount(6);
 await q.screenshot({path:out+user+'.png'});
 expect(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth)).toBeTruthy();
 const card=cards.last();
 const name=await card.locator('strong').first().innerText();
 await q.getByPlaceholder('Nombre o puesto').fill(name);
 await expect(cards.first()).toContainText(name);
 await cards.first().focus();
 await page.keyboard.press('Enter');
 const heading=page.locator('article h3[tabindex]');
 await expect(heading).toBeFocused();
 await expect(heading).toContainText(name);
 await expect(page.locator('article').getByText(/Tiempo en etapa/).first()).toBeVisible();
 await page.locator('article').screenshot({path:out+user+'-history.png'});
 });
}
test('empresa aislada',async({page})=>{
 await login(page,'segunda');
 const q=queue(page);
 await q.getByLabel('Estado del proceso').selectOption('all');
 await expect(q.getByRole('button',{name:/Abrir expediente/})).toHaveCount(0);
 await expect(q.getByText('No hay procesos con estos filtros.')).toBeVisible();
});
test('cajero denegado',async({page})=>{await login(page,'cashier')});
