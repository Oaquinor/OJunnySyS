const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF;
(async()=>{
 const b=await chromium.launch();
 try{
 async function login(email,path='/app/audit'){
 const p=await b.newPage({baseURL:'http://127.0.0.1:5387',viewport:{width:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(30000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 await p.waitForURL(url=>[path,'/account/denied'].includes(url.pathname));await p.waitForTimeout(1300);return p
 }



 const route='/app/training', title='Finanzas para adultos '+Date.now();
 const btn=(p,name)=>p.getByRole('button',{name,exact:true});
 async function create(p){
   await p.getByLabel('Nombre del curso').fill(title);
   await btn(p,'Crear curso').click();
   await p.getByText('Curso registrado.').waitFor();
 }
 const a=await login('e2e-admin',route);
 await create(a);
 await a.getByText('Nueva cohorte').click();
 for(const [name,val] of Object.entries({'Grupo':'Turno A','Cupo':'2','Fecha de inicio':'2030-02-01','Fecha de fin':'2030-03-01'}))
   await a.getByLabel(name,{exact:true}).fill(val);
 await btn(a,'Abrir cohorte').click();
 await a.getByText('Cohorte abierta.').waitFor();
 console.log('cohort',title);
 const m=await login('manager5370',route);
 await m.setViewportSize({width:390,height:844});
 const choose=async p=>{await p.getByRole('button',{name:new RegExp(title)}).click();await p.getByText('Turno A',{exact:true}).waitFor()};
 await choose(m);
 async function prepare(p,index){
   const sel=p.locator('article select');
   await sel.selectOption({index});
   const add=btn(p,'Inscribir cliente');
   assert(await add.isDisabled());
   await p.getByLabel(/Confirmo que/).check();
   return add;
 }
 async function race(index,expected){
   const pages=[a,m];
   const actions=await Promise.all([prepare(a,1),prepare(m,index)]);
   await Promise.all(actions.map(x=>x.click()));
   await Promise.all(pages.map(p=>p.getByText(expected).waitFor()));
   return Promise.all(pages.map(p=>p.locator('body').innerText()));
 }
 const first=await race(1,'1 de 2 plazas ocupadas');
 assert.equal(first.filter(x=>x.includes('ya estaba inscrito')).length,1);
 console.log('duplicate ok');
 const last=await race(2,'Cupo completo');
 assert.equal(last.filter(x=>x.includes('No quedan plazas')).length,1);
 console.log('last seat ok');
 for(const p of [a,m]){
   await p.reload();await p.waitForTimeout(1400);await choose(p);
   await p.getByText('2 de 2 plazas ocupadas').waitFor();
   await p.screenshot({path:dir+'/course'+p.viewportSize().width+'.png',fullPage:true});
   assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
 }
 const second=await login('segunda',route);
 await second.getByLabel('Nombre del curso').waitFor();
 assert.equal(await second.getByText(title).count(),0);
 await create(second);
 assert.equal(await second.getByText('Turno A').count(),0);
 const denied=await login('cashier',route);
 assert.equal(new URL(denied.url()).pathname,'/account/denied');
 console.log('isolation, permissions, reload and widths ok');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})