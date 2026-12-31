const { test } = require('node:test');
const assert = require('node:assert/strict');
const {readFileSync, readdirSync} = require('node:fs');
const {resolve, join} = require('node:path');
const root = resolve(__dirname,'..','src');
const read = file => readFileSync(file,'utf8');
const icons = new Set([...read(join(root,'OJunnySyS.UI/Components/Shared/AppIcon.razor')).matchAll(/case "([^"]+)"/g)].map(m=>m[1]));
test('AppIcon cubre las opciones de navegación y los nombres literales de Web y POS',()=>{
  const menu=read(join(root,'OJunnySyS.Web/Navigation/ModuleNavigationCatalog.cs'));
  const options=[...menu.matchAll(/Item\("[^"]+", "[^"]+", "([^"]+)"/g)];
  assert.ok(options.length>40);
  for(const [,icon] of options) assert.ok(icons.has(icon),icon);
  for (const project of ['OJunnySyS.Web/Components','OJunnySyS.PosClient/Pages','OJunnySyS.UI/Components']) {
    const path=join(root,project);
    for (const file of readdirSync(path,{recursive:true}).filter(f=>f.endsWith('.razor'))) {
      for (const [,icon] of read(join(path,file)).matchAll(/<AppIcon\s+Name="([^@"\s]+)"/g)) assert.ok(icons.has(icon),file+' '+icon);
    }
  }
});
test('generar, descargar, imprimir y editar conservan nombres diferentes',()=>{
  for(const name of ['report','download','print','edit','save','add','filter']) assert.ok(icons.has(name));
  for(const name of ['Reports','ProductProfitabilityReport','CostCenterSalesReport']){
    const page = read(join(root,'OJunnySyS.Web/Components/Pages/'+name+'.razor'));
    assert.match(page,/<AppIcon Name="report" \/>[^<]{0,85}Generar reporte/);
  }
});

test('los componentes de formulario enlazan el evento after al parámetro Value',()=>{
  const path=join(root,'OJunnySyS.Web/Components');
  for(const f of readdirSync(path,{recursive:true}).filter(f=>f.endsWith('.razor'))) {
    assert.doesNotMatch(read(join(path,f)),/<[A-Z]\w+\s[^>]*?@bind:after=/,f);
  }
});

test('Los campos opcionales mantienen el título y el indicador en una sola celda de la etiqueta',()=>{
  const components=join(root,'OJunnySyS.Web/Components');
  const pages=join(components,'Pages');
  const caption=read(join(components,'Shared/OptionalFieldCaption.razor'));
  assert.match(caption,/<span[^>]*>@Text\s+<span[^>]*>Opcional<\/span><\/span>/);
  for(const file of readdirSync(pages,{recursive:true}).filter(f=>f.endsWith('.razor'))){
    const html=read(join(pages,file));
    assert.doesNotMatch(html,/<label\b[^>]*>[^<>]+<span\b[^>]*>Opcional<\/span>/i,file+' debe usar OptionalFieldCaption');
    assert.doesNotMatch(html,/<OptionalFieldCaption\s+Text="\s*"/i,file+' necesita un título');
  }
});

test('La base web no desvía enlaces de sección a la portada',()=>{
  const rootWeb=join(root,'OJunnySyS.Web/Components');
  for(const file of readdirSync(rootWeb,{recursive:true}).filter(f=>f.endsWith('.razor'))){
    assert.doesNotMatch(read(join(rootWeb,file)),/<a\b[^>]*\bhref="#[\w-]+"/i,file+' debe conservar ruta y consulta con SectionHref');
  }
});

test('Cartera aplica el mismo corte y desglose a clientes y proveedores',()=>{
  const pages=join(root,'OJunnySyS.Web/Components/Pages');
  for (const [file,route] of [['Receivables','receivables-aging'],['Payables','payables-aging']]) {
    const html=read(join(pages,file+'.razor'));
    assert.equal((html.match(/<LedgerCutoff\b/g)||[]).length,1,file);
    assert.equal((html.match(/<AgingOverview\b/g)||[]).length,1,file);
    assert.ok(html.includes('Route="'+route+'"'),file);
    assert.doesNotMatch(html,/<AgingDownload\b|<progress\b/,file+' debe usar los controles comunes');
    assert.match(html,/class="[^"]*\bledger-responsive\b/);
  }
  const customers=read(join(pages,'Receivables.razor'));
  assert.doesNotMatch(customers, /cutoff=\{_report\./, 'El enlace autorizado debe usar el corte de la fila aunque se esté recargando la cartera');
  assert.match(customers, /cutoff=\{report\.AsOfDate:yyyy-MM-dd\}/);
  const filter=read(join(pages,'LedgerCutoff.razor'));
  assert.match(filter,/<AgingDownload\b[^>]*Cutoff="Applied\.Value"/);
});

test('Ambos anticipos comparten búsqueda, selección y validación al confirmar el importe', () => {
  const pages = join(root, 'OJunnySyS.Web/Components/Pages');
  for (const file of ['CustomerAdvances.razor', 'SupplierAdvances.razor']) {
    const source = read(join(pages, file));
    for (const tag of ['AdvanceBalanceTable', 'AdvanceAllocation']) {
      assert.equal(source.split('<' + tag + ' ').length, 2, file + ' / ' + tag);
    }
    assert.ok(source.includes('AdvanceBalanceTable.Selection'), file);
    assert.ok(source.includes('AdvanceAllocation.ValidAmount(amount, Math.Min(AvailableCredit, DocumentDue))'), file);
  }
});

test('Los pares de acciones de posventa y atributos comparten el contrato de presentación', () => {
  const shared=join(root,'OJunnySyS.Web/Components/Shared');
  for (const [name,expected] of [['AfterSaleLinks',1],['ReceiptPrintQuickSettings',1],['CustomFieldsEditor',2]]) {
    const src=read(join(shared,name+'.razor'));
    assert.equal(src.split('class="action-pair').length-1,expected,name);
  }
  const style=read(join(root,'OJunnySyS.Web/wwwroot/workspace-ui.css'));
  assert.match(style,/\.action-pair > \.button:only-child/);
  assert.match(style,/min-height:var\(--pair-height\)/);
});

test('Los destinos de inventario y caja distinguen sus tareas en el menú',()=>{
  const catalog=read(join(root,'OJunnySyS.Web/Navigation/ModuleNavigationCatalog.cs'));
  const byPath=new Map([...catalog.matchAll(/Item\("([^"]+)", "[^"]+", "([^"]+)"/g)].map(([,path,icon])=>[path,icon]));
  for (const [path,expected] of Object.entries({
    '/app/inventory/kardex':'ledger','/app/inventory/production':'factory','/app/inventory/adjustments':'inventory',
    '/app/pos':'pos','/app/restaurant':'dining','/app/restaurant/recipes':'recipe',
    '/app/pos/registers':'terminal','/app/settings/payments':'card',
    '/app/receivables':'inbound','/app/payables':'outbound'
  })) assert.equal(byPath.get(path),expected,path);
});

const catalogSource = read(join(root, 'OJunnySyS.UI/Components/Shared/AppIcon.razor'));
const uiViews = ['OJunnySyS.UI/Components','OJunnySyS.Web/Components','OJunnySyS.PosClient','OJunnySyS.Web/Views']
  .flatMap(dir => readdirSync(join(root, dir), { recursive: true })
    .filter(name => /\.(cshtml|razor)$/.test(name) && !/(^|[\\/])(bin|obj)[\\/]/.test(name))
    .map(file => [file, read(join(root, dir, file))]));

test('El catálogo usa claves semánticas únicas y las vistas delegan el dibujo de sus iconos', () => {
  const keys = Array.from(catalogSource.matchAll(/case "([^"]+)"/g), m => m[1]);
  assert.equal(keys.length, icons.size);
  for (const key of keys) assert.match(key, /^[a-z][a-z0-9-]*$/);
  assert.match(catalogSource, /viewBox="0 0 24 24".+stroke="currentColor" stroke-width="1\.8"/);
  // Estas tres representaciones son datos, una regla de ancho o una ilustración de marca.
  const charts = new Map([['SalesTrend.razor','0 0 620 220'], ['PosPrintQuickSettings.razor','{_width} 4'],
    ['_AccountLayout.cshtml','account-route-mark']]);
  for (const [file, text] of uiViews) {
    const base = file.split(/[\\/]/).pop();
    if (base === 'AppIcon.razor') continue;
    const drawings = [...text.matchAll(/<svg\b[^>]*>/gi)];
    assert.equal(drawings.length, charts.has(base) ? 1 : 0, file);
    if (charts.has(base)) assert.ok(drawings[0][0].includes(charts.get(base)), file);
    assert.doesNotMatch(text, /[⌕⌂♧▦＄⌁↗◉▤↔↘◫♙⚙↕⚠↩◇◈▣▧▥％◷✓＋↓⌄⠿✉☎✎]|>\s*(?:×|&#215;|&times;)\s*<|\p{Emoji_Presentation}/u, file);
    for (const [, key] of text.matchAll(/\bIcon="([^"@]*)"/g)) assert.ok(icons.has(key), file + ' ' + key);
    for (const [, key] of text.matchAll(/<partial name="_AppIcon" model='@\("([^"]+)"\)'/g))
      assert.ok(icons.has(key), file + ' ' + key);
  }
  assert.match(read(join(root,'OJunnySyS.Web/Views/Shared/_AppIcon.cshtml')), /typeof\(OJunnySyS.UI.Components.Shared.AppIcon\)/);
});

test('Los controles de arrastre, las tareas y las actividades de CRM referencian el catálogo', () => {
  const pages = join(root, 'OJunnySyS.Web/Components/Pages');
  const designer = read(join(pages, 'ReportDesigner.razor'));
  const tasks = read(join(root,'OJunnySyS.UI/Components/Shared/TaskLinks.razor'));
  for (const source of [designer.split('[] Palette = ')[1].split(';')[0], tasks.split('[] Tasks =')[1]]) {
    const tuples = [...source.matchAll(/\("[^"]+", "[^"]+", "([^"]+)"\)/g)];
    assert.ok(tuples.length > 0);
    for (const [, key] of tuples) assert.ok(icons.has(key), key);
  }
  const activity = read(join(pages, 'CrmActivityIcon.cs'));
  for (const [, key] of activity.matchAll(/=> "([^"]+)"/g)) assert.ok(icons.has(key), key);
  for (const name of ['Crm','CustomerProfile']) assert.match(read(join(pages, name+'.razor')), /CrmActivityIcon\.For\(/);
  assert.match(designer, /<AppIcon Name="drag"/);
  assert.doesNotMatch(designer, /<span>@Palette\./);
});

test('La geometría de cada pictograma queda dentro del viewBox, también en conduces', async () => {
  const drawings = [...catalogSource.matchAll(/((?:case "[a-z0-9-]+":\s*)+)(<[\s\S]*?)\s*break;/g)];
  const entries = drawings.flatMap(([, names, body]) =>
    [...names.matchAll(/case "([^"]+)"/g)].map(([, name]) => [name, body]));
  assert.deepEqual(new Set(entries.map(([key]) => key)), icons);
  // Medir con el motor SVG. No es suficiente medir la caja CSS del componente.
  const browser = await require('playwright').chromium.launch({ executablePath: process.env.POS_TEST_CHROMIUM || undefined });
  try {
    const page = await browser.newPage({ offline: true });
    await page.setContent('<meta http-equiv="Content-Security-Policy" content="default-src \'none\'"><body></body>');
    const overflow = await page.evaluate(entries => {
      const invalid = [];
      for (const [key, markup] of entries) {
        const svg = document.createElementNS('http://www.w3.org/2000/svg','svg');
        svg.setAttribute('viewBox', '0 0 24 24');
        svg.innerHTML = markup;
        document.body.append(svg);
        const { x, y, width, height } = svg.getBBox();
        if ((!width && !height) || x < 0 || y < 0 || x + width > 24.01 || y + height > 24.01)
          invalid.push({key, x, y, width, height});
        svg.remove();
      }
      return invalid;
    }, entries);
    assert.deepEqual(overflow, []);
  } finally { await browser.close(); }
});
