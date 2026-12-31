const { test, expect } = require('@playwright/test');
const { openLocalWorkspace } = require('./local-workspace');

test('el inicio conserva el período aplicado y sus enlaces mientras se corrigen fechas', async ({page,baseURL}, testInfo) => {
  test.setTimeout(110_000);
  await openLocalWorkspace(page,baseURL,'/app');
  await prepareDemoDashboard(page);
  const region = page.getByRole('region',{name:'Período del resumen'});
  const from = region.getByLabel('Desde');
  const to = region.getByLabel('Hasta');
  const button = name => page.getByRole('button',{name,exact:true});
  const primary = page.getByRole('link',{name:'Ver detalle de ventas',exact:true});
  const daily = page.getByRole('link',{name:'Abrir detalle de ventas',exact:true});
  const shown = region.locator('[data-applied-period]');
  const summary = page.getByRole('region',{name:'Ventas y cartera del período'});
  await button('Hoy').click();
  await expect(button('Hoy')).toHaveAttribute('aria-pressed','true');
  const today = await to.inputValue();
  await expect(from).toHaveValue(today);
  await button('Últimos 7 días').click();
  await expect(button('Últimos 7 días')).toHaveAttribute('aria-pressed','true');
  const first = await from.inputValue();
  expect(Date.parse(today)-Date.parse(first)).toBe(6*86400000);
  const href = '/app/reports?from='+first+'&to='+today;
  await expect(primary).toHaveAttribute('href',href);
  await expect(daily).toHaveAttribute('href',href);
  const before = await summary.textContent();
  const dates = await shown.innerText();
  await expect(summary.getByRole('definition')).toHaveCount(6);
  for (const cell of await summary.getByRole('definition').all()) await expect(cell).toHaveText(/[.,]\d{2}$/);
  for (const width of [1366, 768, 390, 320]) {
    await page.setViewportSize({width,height:850});
    await expect.poll(()=>page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)).toBeLessThanOrEqual(1);
    const net = summary.locator('strong').first();
    await expect(net).toBeVisible();
    expect(await net.evaluate(e => e.getBoundingClientRect().bottom)).toBeLessThanOrEqual(850);
    expect(await summary.innerText()).not.toMatch(/\b1 (ventas|notas de crédito|facturas abiertas|partidas abiertas)\b/);
    if (width===1366 || width===390) await page.screenshot({path:testInfo.outputPath('inicio-'+width+'.png'),animations:'disabled'});
  }
  await to.fill(new Date(Date.parse(first)-86400000).toISOString().slice(0,10));
  await to.press('Tab');
  await expect(page.getByText(/Fechas sin aplicar/)).toBeVisible();
  await button('Aplicar período').click();
  await expect(page.getByRole('alert').filter({hasText:'Desde no puede ser posterior'})).toBeVisible();
  await expect(shown).toHaveText(dates);
  expect(await summary.textContent()).toBe(before);
  await expect(primary).toHaveAttribute('href',href);
  await expect(daily).toHaveAttribute('href',href);
  await button('Recuperar fechas').click();
  await expect(to).toHaveValue(today);
  await expect(page.getByText(/Fechas sin aplicar/)).toHaveCount(0);
  await from.fill(today);
  await from.press('Tab');
  await button('Aplicar período').click();
  await expect(primary).toHaveAttribute('href','/app/reports?from='+today+'&to='+today);
  await primary.click();
  await expect(page).toHaveURL('/app/reports?from='+today+'&to='+today);
  await expect(page.getByLabel('Desde',{exact:true})).toHaveValue(today);
  await expect(page.getByLabel('Hasta',{exact:true})).toHaveValue(today);
  const connected = page.waitForEvent('websocket', s=>s.url().includes('/_blazor')).then(socket=>socket.waitForEvent('framereceived',f=>String(f.payload).includes('JS.EndUpdateRootComponents')));
  await page.goto('/app');
  await connected;
  await button('Últimos 7 días').click();
  await expect(daily).toHaveAttribute('href',href);
  await daily.click();
  await expect(page).toHaveURL(href);
  await expect(page.getByLabel('Desde',{exact:true})).toHaveValue(first);
  await expect(page.getByLabel('Hasta',{exact:true})).toHaveValue(today);
});

// Only the local test account. A prior interrupted customization test may have hidden the daily series.
async function prepareDemoDashboard(page) {
  await page.getByRole('button',{name:'Organizar tablero',exact:true}).click();
  const editor=page.getByRole('region',{name:'Organiza tu tablero'});
  await editor.getByRole('button',{name:'Restaurar valores iniciales'}).click();
  await expect(editor.getByRole('status')).toContainText('Se restauraron las secciones y el orden iniciales');
  await page.getByRole('button',{name:'Cerrar organización'}).click();
  await expect(editor).toHaveCount(0);
}
