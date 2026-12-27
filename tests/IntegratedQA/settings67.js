const {chromium}=require('playwright'),assert=require('node:assert/strict');
const dir=process.env.REPORT_PROOF,mode=process.argv[2];
(async()=>{
const b=await chromium.launch();
try{
async function login(email,port,path){
 const p=await b.newPage({baseURL:'http://127.0.0.1:'+port,viewport:{width:mode==='reopen'?390:1366,height:820},reducedMotion:'reduce'});
 p.setDefaultTimeout(12000);
 await p.goto('/account/login?returnUrl='+encodeURIComponent(path));
 await p.locator('input[type=email]').fill(email+'@ojunny.test');
 await p.locator('input[type=password]').fill(process.env.QA_LOGIN_5361);
 await p.getByRole('button',{name:/Iniciar sesi/}).click();
 console.log(email,new URL(p.url()).pathname);await p.waitForURL(email==='cashier'?/denied/i:'**'+path);await p.waitForTimeout(1700);return p
}

const p=await login('e2e-admin',5367,'/app/settings');
const field=p.getByLabel('Mensaje al pie');
const old=await field.inputValue(),mark='QA5367 configuración temporal';
async function save(text){
 await field.fill(text);await p.getByRole('button',{name:/Guardar configura/}).click();
 await p.getByText(/La configuración se guardó correctamente/).waitFor();
 await p.reload();await p.waitForTimeout(1500);assert.equal(await field.inputValue(),text)
}
try{
 await save(mark);console.log('save OK');
 for(const width of [1366,390]){
 await p.setViewportSize({width,height:820});assert(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
 await p.screenshot({path:dir+'/settings'+width+'.png',fullPage:true})}
 const s=await login('segunda',5367,'/app/settings');assert.notEqual(await s.getByLabel('Mensaje al pie').inputValue(),mark);console.log('second OK')
}finally{if(await field.inputValue()===mark)await save(old)}
await login('cashier',5367,'/app/settings');console.log('cashier denied');
}finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
