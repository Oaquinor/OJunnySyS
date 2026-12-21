const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const proof=process.env.REPORT_PROOF||'result5383';

(async () => {
  const browser=await chromium.launch();
  try {
    const route='/app/purchase-requests';
    async function login(user,width) {
      const page=await browser.newPage({baseURL:'http://127.0.0.1:5383',viewport:{width,height:900},reducedMotion:'reduce'});
      page.setDefaultTimeout(24000);
      await page.goto('/account/login?returnUrl='+encodeURIComponent(route));
      await page.locator('input[type=email]').fill(user+'@ojunny.test');
      await page.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
      await page.getByRole('button',{name:/Iniciar sesi/}).click();
      await page.waitForURL(url=>[route,'/account/denied'].includes(url.pathname));
      await page.waitForTimeout(1600); return page;
    }
    const denied=await login('cashier',390);
    assert.equal(new URL(denied.url()).pathname,'/account/denied');
    await denied.close();
    const admin=await login('e2e-admin',1366);
    const section=p=>p.locator('section[aria-labelledby="replenishment-heading"]');
    const load=p=>p.getByRole('button',{name:'Calcular reposición',exact:true}).click();
    const suggestions=p=>section(p).getByRole('button',{name:/^Agregar sugerencia para /});
    const checkOverflow=async p=>assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
    await load(admin);
    const initial=suggestions(admin).first();
    await initial.waitFor().catch(async e=>{console.error(await section(admin).innerText(), await admin.locator("[role=alert]").allTextContents());throw e});
    const product=(await initial.getAttribute('aria-label')).replace(/^Agregar sugerencia para /,'');
    const qty=(await initial.locator('..').innerText()).match(/Sugerido (\d+)/)?.[1];
    assert(Number(qty)>0);
    await initial.click();
    await admin.waitForFunction(()=>document.querySelector("section[aria-labelledby=replenishment-heading] button[aria-label^=\"Agregar sugerencia para \"]")?.disabled);
    await checkOverflow(admin);
    await admin.screenshot({path:proof+'/replenishment1366.png',fullPage:true});
    const marker='Repositorio QA reposición '+Date.now();
    await admin.getByLabel(/Justificación/).fill(marker);
    await admin.getByRole('button',{name:'Guardar borrador',exact:true}).click();
    await admin.getByText(/Borrador de solicitud guardado/).waitFor();
    const row=admin.getByRole('row').filter({hasText:marker});
    await row.waitFor();
    assert((await row.innerText()).includes(product));
    assert((await row.innerText()).includes('× '+qty));
    assert((await row.innerText()).includes('Borrador'));
    await admin.close();
    const mobile=await login('e2e-admin',390);
    await load(mobile);
    await mobile.waitForFunction(()=>!document.querySelector('[aria-labelledby="replenishment-heading"] [role="status"]') || document.querySelector('[aria-labelledby="replenishment-heading"] [role="status"]').textContent.includes('No hay'));
    await mobile.waitForFunction(()=>document.querySelector('[aria-labelledby="replenishment-heading"]').textContent.includes('No hay productos')||document.querySelector('[aria-labelledby="replenishment-heading"] button[aria-label^="Agregar sugerencia para "]'));
    assert.equal(await section(mobile).getByRole('button',{name:'Agregar sugerencia para '+product,exact:true}).count(),0);
    await checkOverflow(mobile);
    await mobile.screenshot({path:proof+'/replenishment390.png',fullPage:true});
    console.log('PASS: permiso caja, sugerencia '+qty+', borrador persistente y supresión de sugerencia ya solicitada, 1366/390.');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1;});
