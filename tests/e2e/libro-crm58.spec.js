const {test, expect} = require('@playwright/test');
const {randomUUID} = require('node:crypto');
const {openLocalWorkspace,waitForInteractiveRender}=require('./local-workspace');

const button=(root,name)=>root.getByRole('button',{name,exact:true});
const clickOutside=page=>page.locator('.modal-backdrop').click({position:{x:3,y:3}});
const token=()=>randomUUID().slice(0,9);

test('CRM mantiene los borradores al tocar el fondo y exige confirmar el descarte de una actividad',async({page,baseURL})=>{
  test.setTimeout(110000);
  await page.setViewportSize({width:390,height:844});
  await openLocalWorkspace(page,baseURL,'/app/crm');
  const draft='Visita '+token();
  const modal=page.getByRole('dialog');
  await button(page,'Nueva oportunidad').click();
  const title=modal.getByLabel('Nombre del negocio');
  await title.fill(draft);
  await clickOutside(page);
  await expect(title).toHaveValue(draft);
  await button(modal,'Cerrar').click();
  await expect(modal).toHaveCount(0);
  await expect(page.getByText(draft,{exact:true})).toHaveCount(0);

  await button(page.locator('#seguimiento'),'Registrar').click();
  const subject=modal.getByLabel('Asunto');
  await expect(subject).toBeEditable();
  await button(modal,'Cerrar').click();
  await expect(modal).toHaveCount(0);
  await button(page.locator('#seguimiento'),'Registrar').click();
  await subject.fill(draft);
  await subject.blur();
  await clickOutside(page);
  await expect(subject).toHaveValue(draft);
  await button(modal,'Cerrar').click();
  await button(modal,'Seguir editando').click();
  await expect(subject).toHaveValue(draft);
  await button(modal,'Cerrar').click();
  await button(modal,'Descartar cambios').click();
  await expect(modal).toHaveCount(0);
  await expect(page.getByText(draft,{exact:true})).toHaveCount(0);
});

test('CRM vuelve a las primeras veinticinco oportunidades sin perder el cliente',async({page,baseURL})=>{
  test.setTimeout(150000);
  await openLocalWorkspace(page,baseURL,'/app/crm');
  const key=token();
  const post=async(endpoint,data)=>{
    const result=await page.request.post('/api/v1/'+endpoint,{data});
    expect(result.status()).toBe(201);
    return result.json();
  };
  const customer=await post('customers',{firstName:'Alta '+key,lastName:'Prueba',email:key+'@example.test',phone:'8095550144'});
  for(let i=0;i<26;i++){
    await post('crm/opportunities',{customerId:customer.id,title:key+' caso '+i,expectedValue:250+i});
  }
  await Promise.all([waitForInteractiveRender(page),page.reload()]);
  const picker=page.getByLabel('Filtrar por cliente',{exact:true});
  await picker.selectOption(customer.id);
  const nav=page.getByRole('navigation',{name:'Paginación de oportunidades CRM'});
  const rows=page.locator('.crm-opportunity-head strong').filter({hasText:key});
  await expect(nav).toContainText('26 oportunidades · página 1 de 2');
  await expect(rows).toHaveCount(25);
  const first=await rows.allTextContents();
  await button(nav,'Siguiente').click();
  await expect(rows).toHaveCount(1);
  const last=await rows.first().textContent();
  expect(new Set(first.concat(last)).size).toBe(26);
  await button(nav,'Anterior').click();
  await expect(rows).toHaveText(first);
  await expect(nav).toContainText('página 1 de 2');
  await expect(picker).toHaveValue(customer.id);
});

test('Segmentación ofrece el alta vacía y protege la edición al tocar fuera',async({page,baseURL})=>{
  await openLocalWorkspace(page,baseURL,'/app/crm/segments');
  const create=button(page,'Crear segmento');
  await expect(create).toBeVisible();
  await create.click();
  const modal=page.getByRole('dialog',{name:'Crear segmento'});
  const name=modal.getByLabel('Nombre del segmento');
  const tmp='Provisional '+token();
  await name.fill(tmp);
  await clickOutside(page);
  await expect(name).toHaveValue(tmp);
  await button(modal,'Cancelar').click();
  await expect(modal).toHaveCount(0);
  await expect(create).toBeVisible();
  await expect(page.getByText(tmp,{exact:true})).toHaveCount(0);
});
