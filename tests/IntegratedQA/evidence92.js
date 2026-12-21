const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5392',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const fs=require('node:fs'),route='/app/hr/recruitment';
 const a=await login('e2e-admin',route);
 const run=process.env.QA_EXISTING_RUN||Date.now(), job='QA Archivo '+run,name='Postulante QA '+run;
 const button=(p,label)=>p.getByRole('button',{name:label,exact:true});
 if(process.env.QA_EXISTING_RUN) await a.getByRole('button',{name:new RegExp('^'+job)}).click();
 else {
 await a.getByLabel('Puesto',{exact:true}).fill(job);
 await button(a,'Crear vacante').click();
 await a.getByRole('heading',{name:job,exact:true}).waitFor();
 await a.getByLabel('Nombre del candidato').fill(name);
 await a.getByLabel('Correo de contacto').fill('cv'+run+'@example.test');
 await button(a,'Registrar candidatura').click();
 }
 const panel=a.getByRole('region',{name:'Evidencias de selección'});
 await panel.waitFor();
 const tmp=await b.newPage();
 await tmp.setContent('<h1>Curriculum QA</h1><p>Sin datos personales.</p>');
 const pdf=await tmp.pdf();await tmp.close();
 const file=panel.locator('input[type=file]'),save=button(panel,'Guardar revisión');
 const upload=(name,mimeType,buffer)=>file.setInputFiles({name,mimeType,buffer});
 await upload('notas.txt','text/plain',Buffer.from('prueba'));
 await panel.getByText('Selecciona un archivo PDF válido.').waitFor();
 assert(await save.isDisabled());
 await upload('grande.pdf','application/pdf',Buffer.alloc(2097153));
 await panel.getByText('El PDF supera 2 MB.').waitFor();
 assert(await save.isDisabled());
 await upload('incompleto.pdf','application/pdf',pdf.subarray(0,100));
 await panel.getByLabel('Comentario de revisión').fill('Documento de prueba');
 await save.click();
 await panel.getByText('El archivo no contiene un PDF completo.').waitFor();
 console.log('type, size and incomplete PDF rejected');
 const links=panel.getByRole('link',{name:/Descargar evidencia/});
 for(const [kind,note] of [['Curriculum','CV recibido'],['Certificate','Constancia recibida']]){
   await upload('original QA.pdf','application/pdf',pdf);
   await panel.getByLabel('Tipo de documento').selectOption(kind);
   await panel.getByLabel('Comentario de revisión').fill(note);
   await save.click();await panel.getByText(note,{exact:true}).waitFor();
 }
 assert.equal(await links.count(),2);
 await a.reload();await a.waitForTimeout(1600);
 await a.getByRole('button',{name:new RegExp('^'+job)}).click();
 await panel.getByLabel('Filtrar expediente').selectOption('Portfolio');
 await panel.getByText('Sin documentos para este filtro.').waitFor();
 await panel.getByLabel('Filtrar expediente').selectOption('Curriculum');
 await panel.getByText('CV recibido',{exact:true}).waitFor();
 assert.equal(await links.count(),1);
 const href=await links.getAttribute('href');
 const [download]=await Promise.all([a.waitForEvent('download'),links.click()]);
 assert.match(download.suggestedFilename(),/^evidencia-[a-f0-9]{32}\.pdf$/);
 assert(fs.readFileSync(await download.path()).equals(pdf));
 const response=await a.request.get(href);
 assert.match(response.headers()['cache-control'],/no-store/);
 assert.equal(response.headers()['x-content-type-options'],'nosniff');
 console.log('persisted CV download matches, no-store, safe name');
 for(const width of [1366,390]){
   await a.setViewportSize({width,height:844});
   await panel.scrollIntoViewIfNeeded();
   await panel.screenshot({path:dir+'/cv'+width+'.png'});
   assert(await a.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
 }
 const second=await login('segunda',route);
 assert.equal(new URL(second.url()).pathname,route);
 assert.equal(await second.getByText(job,{exact:true}).count(),0);
 assert.equal((await second.request.get(href)).status(),404);
 const cashier=await login('cashier',route);
 assert.equal(new URL(cashier.url()).pathname,'/account/denied');
 assert.equal((await cashier.request.get(href,{maxRedirects:0})).status(),403);
 const guest=await b.newPage();
 assert([401,302].includes((await guest.request.get(new URL(href,a.url()).href,{maxRedirects:0})).status()));
 console.log('desktop, mobile, second tenant, cashier and anonymous ok',run);
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})