const {test,expect} = require('@playwright/test');
const {openLocalWorkspace} = require('./local-workspace');

test('balance contable abre en el destino y permite cambiar de corte y corregir el diario', async ({page,baseURL})=>{
  test.setTimeout(100_000);
  await page.setViewportSize({width:390,height:844});
  await openLocalWorkspace(page,baseURL,'/app/reports/financial-statements');
  await page.getByRole('navigation',{name:'Reportes relacionados'}).getByRole('link',{name:'Balance de comprobación'}).click();
  const balance=page.locator('#balance');
  await expect(balance).toBeFocused();
  await expect(balance).toBeInViewport();
  const date=balance.getByLabel('Al corte');
  const yesterday = new Date(Date.parse(await date.inputValue())-86400000).toISOString().slice(0,10);
  await date.fill(yesterday);
  await date.press('Tab');
  await expect(balance).toContainText('Fecha sin aplicar');
  await balance.getByRole('button',{name:'Actualizar balance'}).click();
  await expect(balance).toContainText('Corte aplicado '+yesterday.split('-').reverse().join('/'));
  await expect(balance).not.toContainText('Fecha sin aplicar');
  await page.getByRole('link',{name:'Libro diario',exact:true}).click();
  const journal=page.locator('#diario');
  await expect(journal).toBeFocused();
  const end=journal.getByLabel('Hasta');
  const start=journal.getByLabel('Desde');
  const original=await end.inputValue();
  await start.fill(original);
  await end.fill(yesterday);
  await end.press('Tab');
  await journal.getByRole('button',{name:'Aplicar período'}).click();
  await expect(page.getByRole('alert').first()).toBeVisible();
  await end.fill(original);
  await end.press('Tab');
  await journal.getByRole('button',{name:'Aplicar período'}).click();
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(journal.locator('.result-count')).toContainText('asientos en el período');
});

test('el cierre anual conduce al catálogo contable en escritorio',async ({page,baseURL})=>{
  await openLocalWorkspace(page,baseURL,'/app/accounting/annual-close');
  await page.getByRole('link',{name:'Consultar catálogo de cuentas'}).click();
  await expect(page.locator('#catalogo')).toBeFocused();
  await expect(page.locator('#catalogo')).toBeInViewport();
});
