const {test,expect}=require('@playwright/test');
const path='/app/hr/recruitment';
let run,job,name,email;
test.skip(!process.env.QA_SELECTION_5350);
test.use({baseURL:"http://127.0.0.1:5350"});
test.beforeEach(()=>{run=Date.now().toString().slice(-7);
job='Coordinación de almacén '+run, name='Persona Ficticia '+run, email='prueba'+run+'@example.test';});
const out=process.env.REPORT_PROOF+'/';
async function login(page,user){
 await page.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await page.locator('input[type=email]').fill(user+'@ojunny.test');
 await page.locator('input[type=password]').fill(process.env['QA_PASSWORD_'+user.toUpperCase().replaceAll('-','_')]);
 await page.getByRole('button',{name:/Iniciar sesi/}).click();
 if(user==='cashier'){await expect(page).toHaveURL(/denied/);return;}
 await expect(page).toHaveURL(/hr\/recruitment/);
 await expect(page.getByText('Solicitudes de personal',{exact:true})).toBeVisible();
 await page.waitForTimeout(1800);
}
async function apply(page){
 await page.getByLabel('Nombre del candidato').fill(name);
 await page.getByLabel('Correo de contacto').fill(email);
 await page.getByRole('button',{name:'Registrar candidatura'}).click();
}
async function advance(page,button,note){
 await page.locator('article textarea').last().fill(note);
 await page.getByRole('button',{name:button}).click();
 await expect(page.locator('ol')).toContainText(note);
}
async function shot(page,n){
 await page.screenshot({path:out+n+'.png',fullPage:true});
 expect(await page.evaluate(()=>document.documentElement.scrollWidth)).toBe(page.viewportSize().width);
}

async function selectJob(page,title){
 await page.getByRole('button',{name:new RegExp(title+' .*cubiertas')}).first().click();
 await expect(page.getByRole('heading',{name:title})).toBeVisible();
}
test('entrevista realizada hasta borrador',async({page})=>{
 await login(page,'manager');

 await page.setViewportSize({width:390,height:820});
 const panel=page.getByRole('region',{name:'Solicitudes de personal'});
 await panel.locator('summary').filter({hasText:'Nueva solicitud'}).click();
 await panel.getByLabel('Responsable de selección').selectOption({label:'QA Manager'});
 await panel.getByLabel('Fecha requerida').fill(new Date(Date.now()+864000000).toISOString().slice(0,10));
 await panel.getByLabel('Justificación').fill('Cobertura sintética de dos puestos');
 await panel.getByLabel('Posición solicitada').fill(job);
 await panel.getByRole('button',{name:'Añadir posición'}).click();
 await expect(panel.getByLabel('Posición solicitada')).toHaveCount(2);
 const other='Auxiliar '+run;
 await panel.getByLabel('Posición solicitada').last().fill(other);
 await panel.getByLabel(/Requisito · Postulación/).fill('Constancia interna');
 await panel.getByLabel(/Exigir PDF · Postulación/).check();
 await panel.getByRole('button',{name:'Solicitar aprobación'}).click();
 await expect(panel.getByText('Solicitud registrada para aprobación.')).toBeVisible();
 await expect(panel.getByText('Aprobar y abrir vacante')).toHaveCount(0);
 await shot(page,'request');
 await page.context().clearCookies();await login(page,'e2e-admin');
 await page.setViewportSize({width:1366,height:768});
 for(const [title,accept] of [[job,true],[other,false]]){
 const row=panel.locator('details').filter({has:page.locator('summary').filter({hasText:title})});
 await row.locator('summary').click();
 await row.getByLabel('Motivo de la decisión').fill('Revisión de plazas QA');
 await row.getByRole('button',{name:accept?'Aprobar y abrir vacante':'Rechazar solicitud'}).click();
 await expect(row.locator('summary')).toContainText(accept?'Aprobada':'Rechazada');
 }
 await expect(page.getByRole('button',{name:new RegExp(other+' .*cubiertas')})).toHaveCount(0);
 await page.context().clearCookies();await login(page,'manager');await selectJob(page,job);
 await apply(page);
 await expect(page.locator('article')).toContainText(email);
 await page.getByLabel('Fecha y hora local').fill(new Date(Date.now()+3600000).toISOString().slice(0,16));
 await page.getByRole('combobox',{name:'Entrevistador'}).selectOption({label:'QA Manager'});
 await page.locator('article textarea').last().fill('Prueba sin evidencia');
 await page.getByRole('button',{name:'Programar entrevista',exact:true}).click();
 await expect(page.getByText(/Falta validar el requisito/)).toBeVisible();
 const evidence=page.getByRole('region',{name:'Evidencias de selección'});
 await evidence.getByLabel('Comentario de revisión').fill('Documento comprobado por gerencia');
 await evidence.getByLabel('Requisito comprobado').check();
 await evidence.getByRole('button',{name:'Guardar revisión'}).click();
 await expect(evidence.getByText(/exige un documento/)).toBeVisible();
 const temp=await page.context().newPage();await temp.setContent('<p>Constancia sintética '+run+'</p>');
 const pdf=await temp.pdf();await temp.close();
 await evidence.locator('input[type=file]').setInputFiles({name:'qa.pdf',mimeType:'application/pdf',buffer:pdf});
 await evidence.getByRole('button',{name:'Guardar revisión'}).click();
 const href=await evidence.getByRole('link',{name:'Descargar evidencia'}).getAttribute('href');
 const doc=await page.request.get(href);expect(doc.status()).toBe(200);expect((await doc.body()).equals(pdf)).toBeTruthy();
 await shot(page,'evidence');
 const time=Math.ceil((Date.now()+6000)/60000)*60000;
 const local=new Date(time-4*3600000).toISOString().slice(0,16);
 console.log(job,email,local);
 await page.getByLabel('Fecha y hora local').fill(local);
 await page.getByRole('combobox',{name:'Entrevistador'}).selectOption({label:'QA Manager'});
 await page.locator('article textarea').last().fill('Sesión de selección sintética');
 await page.getByRole('button',{name:'Programar entrevista',exact:true}).click();
 await expect(page.locator('[data-appointment="1"]')).toContainText('Programada');
 await page.waitForTimeout(Math.max(0,time-Date.now()+1200));
 await page.locator('article textarea').last().fill('Entrevista de prueba completada por gerencia');
 await page.getByRole('button',{name:'Marcar realizada'}).click();
 await expect(page.locator('[data-appointment="2"]')).toContainText('Realizada');
 await advance(page,'Guardar evaluación','Evaluación humana simulada sin puntuación');
 await advance(page,'Registrar oferta interna','Condiciones internas de prueba');
 await expect(page.getByRole('button',{name:'Confirmar contratación'})).toHaveCount(0);
 await page.context().clearCookies();
 await login(page,'e2e-admin');
 await selectJob(page,job);
 await advance(page,'Confirmar contratación','Aceptación registrada por administración QA');
 await page.reload();
 await expect(page.getByText('Borrador vinculado',{exact:false})).toBeVisible();
 await expect(page.locator('article ol li strong')).toHaveText(['Postulación','Entrevista','Evaluación','Oferta','Contratación']);
 await page.locator('summary').filter({hasText:'Borradores de empleados'}).click();
 await expect(page.locator('details p').filter({hasText:email})).toHaveCount(1);
 await expect(page.getByRole('button',{name:'Confirmar contratación'})).toHaveCount(0);
 await shot(page,'hired');
 await page.context().clearCookies();await login(page,'segunda');
 await expect(panel.getByText(/Sin solicitudes/)).toBeVisible();
 expect((await page.request.get(href)).status()).toBe(404);
});

test('versión explícita y cambio de requisitos',async({page})=>{
 await login(page,'manager');

 await page.setViewportSize({width:390,height:820});
 const panel=page.getByRole('region',{name:'Solicitudes de personal'});
 await panel.locator('summary').filter({hasText:'Nueva solicitud'}).click();
 await panel.getByLabel('Responsable de selección').selectOption({label:'QA Manager'});
 await panel.getByLabel('Fecha requerida').fill(new Date(Date.now()+864000000).toISOString().slice(0,10));
 await panel.getByLabel('Justificación').fill('Cobertura sintética de dos puestos');
 await panel.getByLabel('Posición solicitada').fill(job);
 await panel.getByRole('button',{name:'Añadir posición'}).click();
 await expect(panel.getByLabel('Posición solicitada')).toHaveCount(2);
 const other='Auxiliar '+run;
 await panel.getByLabel('Posición solicitada').last().fill(other);
 await panel.getByLabel(/Requisito · Postulación/).fill('Constancia interna');
 await panel.getByLabel(/Exigir PDF · Postulación/).check();
 await panel.getByRole('button',{name:'Solicitar aprobación'}).click();
 await expect(panel.getByText('Solicitud registrada para aprobación.')).toBeVisible();
 await expect(panel.getByText('Aprobar y abrir vacante')).toHaveCount(0);
 await shot(page,'request');
 await page.context().clearCookies();await login(page,'e2e-admin');
 await page.setViewportSize({width:1366,height:768});
 for(const [title,accept] of [[job,true],[other,false]]){
 const row=panel.locator('details').filter({has:page.locator('summary').filter({hasText:title})});
 await row.locator('summary').click();
 await row.getByLabel('Motivo de la decisión').fill('Revisión de plazas QA');
 await row.getByRole('button',{name:accept?'Aprobar y abrir vacante':'Rechazar solicitud'}).click();
 await expect(row.locator('summary')).toContainText(accept?'Aprobada':'Rechazada');
 }
 await expect(page.getByRole('button',{name:new RegExp(other+' .*cubiertas')})).toHaveCount(0);
 await page.context().clearCookies();await login(page,'manager');await selectJob(page,job);
 await apply(page);
 await expect(page.locator('article')).toContainText(email);
 await expect(page.getByText(/Configurar flujo/)).toHaveCount(0);
 await page.context().clearCookies();await login(page,'e2e-admin');await selectJob(page,job);
 const h=page.getByRole('heading',{name:/Evidencias de selección/});
 await expect(h).toHaveText('Evidencias de selección · v0');
 const config=page.locator('summary').filter({hasText:'Configurar flujo'});
 const old=await config.innerText();
 await config.click();
 await page.getByLabel('Revisión · Postulación').fill('Revisión actualizada');
 await page.getByLabel('Motivo de la versión').fill('Ajuste de requisito interno QA');
 await page.getByRole('button',{name:/Publicar versión/}).click();
 await expect(config).not.toHaveText(old);
 await page.locator('summary').filter({hasText:'Comparar con versión'}).click();
 await page.getByLabel('Motivo del cambio').fill('Confirmación humana de cambio QA');
 await page.getByRole('button',{name:'Confirmar cambio de flujo'}).click();
 await expect(page.getByText(/Cambio de versión/).first()).toBeVisible();
 await page.reload();await selectJob(page,job);
 await expect(page.getByText(/Cambio de versión/).first()).toBeVisible();
 await expect(h).toHaveText('Evidencias de selección · v1');
 await shot(page,'version');
 await page.locator('summary').filter({hasText:'Informe de selección'}).click();
 await page.getByLabel('Vacante del informe').selectOption({label:job});
 await expect(page.locator('[data-report-count]')).toHaveAttribute('data-report-count','1');
 await expect(page.locator('[data-count]').filter({hasText:job})).toContainText('Postulación');
 await page.locator('details').filter({has:page.locator('[data-report-count]')}).last().getByRole('combobox',{name:/Etapa actual/}).selectOption({label:'Contratación'});
 await expect(page.locator('[data-report-count]')).toHaveAttribute('data-report-count','0');
});
