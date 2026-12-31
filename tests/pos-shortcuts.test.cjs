// Run separately with node --test tests/pos-shortcuts.test.cjs. No ERP, HTTP server or database.
const { test, before, after } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { chromium } = require('playwright');
const source = (...path) => readFileSync(join(__dirname, '..', 'src', ...path), 'utf8');
const script = source('OJunnySyS.Web', 'wwwroot', 'js', 'pos-shortcuts.js');
let browser;
before(async () => {
    browser = await chromium.launch({ executablePath: process.env.POS_TEST_CHROMIUM || undefined });
});
after(async () => browser?.close());

async function setup(t, width = 1280) {
    const page = await browser.newPage({ viewport: { width, height: 740 }, hasTouch: width < 1024 });
    t.after(() => page.close());
    page.setDefaultTimeout(3000);
    await page.setContent(`
        <style>
            @media (max-width:1023px) {
                #pos-order-panel:not([data-pos-return]), #pos-order-open[aria-expanded=true] { display:none }
            }
            @media (min-width:1024px) {
                #pos-order-open, #pos-order-panel [data-pos-close], label[for=primary-navigation-toggle] { display:none }
            }
        </style>
        <div class="pos-ui-shell">
            <input id="primary-navigation-toggle" type="checkbox"><label for="primary-navigation-toggle">Menú</label>
            <button id="pos-modules-open">Módulos</button>
            <button id="pos-print-open">Impresión</button>
            <input id="pos-search" aria-keyshortcuts="F2">
            <button id="pos-order-open">Ver venta</button>
            <aside id="pos-order-panel">
                <button id="close" data-pos-close>Cerrar</button>
                <input id="pos-customer-search" aria-keyshortcuts="F3">
                <select id="seller" aria-keyshortcuts="F4"></select>
                <select id="sale-mode"></select>
                <select id="locked" aria-keyshortcuts="F6" disabled></select>
                <select id="tender" aria-keyshortcuts="F6"></select>
                <input type="number" id="amount" min="0" step="0.01" data-pos-commit="change">
                <button id="pos-checkout" aria-keyshortcuts="F9">Cobrar</button>
            </aside>
        </div>
        <script>
            const byId = id => document.getElementById(id);
            const order = byId("pos-order-panel");
            const toggle = byId("pos-order-open");
            toggle.onclick = () => { order.dataset.posReturn = toggle.id; toggle.ariaExpanded = "true"; };
            byId("close").onclick = () => { delete order.dataset.posReturn; toggle.ariaExpanded = "false"; };
            window.checkoutCount = 0;
            byId("pos-checkout").onclick = () => window.checkoutCount++;
            byId("pos-modules-open").onclick = () => {
                const menu = byId("module-switcher");
                if (menu) menu.remove();
                else {
                    const nav = document.createElement("nav");
                    nav.id = "module-switcher";
                    nav.dataset.posReturn = "pos-modules-open";
                    nav.innerHTML = '<button id="menu-close">Cerrar</button><a href="#" id="reports">Reportes</a>';
                    document.body.append(nav);
                    byId("menu-close").onclick = () => nav.remove();
                }
            };
            window.openTestDialog = trigger => {
                const modal = document.createElement("dialog");
                modal.dataset.posReturn = trigger;
                modal.innerHTML = '<input id="initial"><button data-pos-close>Volver</button>';
                modal.querySelector("button").onclick = () => modal.remove();
                document.body.append(modal);
            };
            byId("pos-print-open").onclick = () => window.openTestDialog("pos-print-open");
        </script>`);
    await page.evaluate(async url => {
        window.shortcuts = await import(url);
        window.shortcuts.register();
    }, 'data:text/javascript;base64,' + Buffer.from(script).toString('base64'));
    return page;
}

async function focused(page, id) {
    assert.equal(await page.evaluate(() => document.activeElement.id), id);
}

test('Razor binds shortcuts, focus triggers and dialogs to their real controls', () => {
    const razor = name => source('OJunnySyS.PosClient', 'Pages', name + '.razor');
    const pos = razor('PosClientPage');
    assert.match(razor('CustomerSearchLookup'), /id="pos-customer-search" aria-keyshortcuts="F3"/);
    assert.match(pos, /<select aria-label="Medio de pago" aria-keyshortcuts="F6"/);
    assert.match(pos, /<button id="pos-checkout" aria-keyshortcuts="F9"[^>]+disabled="@\(!CanCheckout\)"/);
    assert.match(pos, /<InputNumber aria-label="Importe del medio de pago" data-pos-commit="change"/);
    assert.equal(pos.match(/data-pos-commit="change"/g).length, 4);
    assert.match(pos, /<dialog [^>]*data-pos-return="pos-checkout"/);
    assert.match(razor('PosPrintQuickSettings'), /<dialog [^>]*data-pos-return="pos-print-open"/);
});

test('F3 searches customers and F6 picks the first editable tender without changing sale mode', async t => {
    const page = await setup(t);
    for (const [key, id] of [['F2', 'pos-search'], ['F3', 'pos-customer-search'], ['F4', 'seller'], ['F6', 'tender']]) {
        await page.keyboard.press(key);
        await focused(page, id);
    }
    await page.evaluate(() => document.querySelector('#tender').remove());
    await page.keyboard.press('F4');
    await page.keyboard.press('F6');
    await focused(page, 'seller');
});

test('F9 requires an enabled and uncovered checkout with a committed amount and no modifiers', async t => {
    const page = await setup(t);
    const press = key => page.keyboard.press(key);
    await press('Shift+F9');
    await press('Control+F9');
    await page.keyboard.down('F9');
    await page.keyboard.down('F9');
    await page.keyboard.up('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 1);
    await page.evaluate(() => document.querySelector('#pos-checkout').disabled = true);
    await press('F9');
    await page.evaluate(() => {
        document.querySelector('#pos-checkout').disabled = false;
        document.body.insertAdjacentHTML('beforeend', '<div id="cover" style="position:fixed;inset:0"></div>');
    });
    await press('F9');
    await page.evaluate(() => document.querySelector('#cover').remove());
    await page.locator('#amount').pressSequentially('25');
    await press('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 1);
    await press('Tab');
    await press('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 2);
});

test('mobile F3 and F6 expose the sheet, F9 never clicks a hidden button, Tab wraps and Escape restores focus', async t => {
    const page = await setup(t, 390);
    await page.keyboard.press('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 0);
    await page.keyboard.press('F3');
    await focused(page, 'pos-customer-search');
    await page.keyboard.press('F6');
    await focused(page, 'tender');
    await page.locator('#pos-checkout').focus();
    await page.keyboard.press('Tab');
    await focused(page, 'close');
    await page.keyboard.press('Shift+Tab');
    await focused(page, 'pos-checkout');
    await page.keyboard.press('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 1);
    await page.evaluate(() => window.openTestDialog('pos-checkout'));
    await page.keyboard.press('F9');
    await page.keyboard.press('Escape');
    await focused(page, 'pos-checkout');
    await page.keyboard.press('Escape');
    await focused(page, 'pos-order-open');
    await page.keyboard.press('F6');
    await focused(page, 'tender');
    await page.keyboard.press('F2');
    await focused(page, 'pos-search');
    assert.equal(await page.locator('#pos-order-panel').isVisible(), false);
    assert.equal(await page.evaluate(() => window.checkoutCount), 1);
});

test('printing and module overlays block shortcuts and return focus even after a busy dismissal', async t => {
    const page = await setup(t);
    await page.click('#pos-print-open');
    await focused(page, 'initial');
    await page.evaluate(() => document.querySelector('dialog button').disabled = true);
    await page.keyboard.press('Escape');
    assert.equal(await page.locator('dialog').isVisible(), true);
    await page.keyboard.press('F3');
    await page.keyboard.press('F9');
    await focused(page, 'initial');
    await page.evaluate(() => document.querySelector('dialog button').disabled = false);
    await page.keyboard.press('Escape');
    await focused(page, 'pos-print-open');
    await page.click('#pos-modules-open');
    await focused(page, 'menu-close');
    await page.keyboard.press('F6');
    await page.keyboard.press('F9');
    await focused(page, 'menu-close');
    await page.keyboard.press('Escape');
    await focused(page, 'pos-modules-open');
    assert.equal(await page.evaluate(() => window.checkoutCount), 0);
});

test('repeated registration never duplicates a checkout and unregister removes listeners', async t => {
    const page = await setup(t);
    await page.evaluate(() => window.shortcuts.register());
    await page.keyboard.press('F9');
    await page.evaluate(() => window.shortcuts.unregister());
    await page.keyboard.press('F9');
    await page.evaluate(() => window.shortcuts.unregister());
    await page.keyboard.press('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 2);
});

test('F9 ignores invalid inputs, transparent controls and an expanded mobile navigation', async t => {
    const page = await setup(t, 390);
    await page.click('#pos-order-open');
    await page.locator('#primary-navigation-toggle').evaluate(control => control.checked = true);
    await page.keyboard.press('F9');
    await page.locator('#primary-navigation-toggle').evaluate(control => control.checked = false);
    await page.locator('#amount').fill('-1');
    await page.keyboard.press('Tab');
    await page.keyboard.press('F9');
    await page.locator('#amount').fill('5');
    await page.keyboard.press('Tab');
    await page.locator('#pos-checkout').evaluate(button => button.style.opacity = '0');
    await page.keyboard.press('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 0);
    await page.locator('#pos-checkout').evaluate(button => button.style.opacity = '1');
    await page.keyboard.press('F9');
    assert.equal(await page.evaluate(() => window.checkoutCount), 1);
});

test('mobile order puts focus on close before a cash link and restores it through rotation', async t => {
    const page = await setup(t, 320);
    await page.locator('#close').evaluate(close => close.insertAdjacentHTML('beforebegin', '<a id="cash" href="#cash">Administrar caja</a>'));
    await page.locator('#pos-order-open').tap();
    await focused(page, 'close');
    await page.keyboard.press('Shift+Tab');
    await focused(page, 'cash');
    await page.keyboard.press('Shift+Tab');
    await focused(page, 'pos-checkout');
    await page.keyboard.press('Tab');
    await focused(page, 'cash');
    await page.keyboard.press('Tab');
    await focused(page, 'close');
    await page.setViewportSize({ width: 1100, height: 680 });
    await page.waitForFunction(() => document.activeElement.id === 'pos-search');
    await page.setViewportSize({ width: 820, height: 380 });
    await page.waitForFunction(() => document.activeElement.id === 'close');
    await page.locator('#close').tap();
    await focused(page, 'pos-order-open');
    assert.equal(await page.evaluate(() => window.checkoutCount), 0);
});

test('order restores focus on field replacement, keeps an editable field across rotation and never charges', async t => {
    const page = await setup(t, 390);
    await page.locator('#pos-order-open').tap();
    await page.locator('#amount').focus();
    await page.locator('#amount').evaluate(field => field.replaceWith(field.cloneNode()));
    await focused(page, 'amount');
    await page.setViewportSize({ width: 1200, height: 760 });
    await page.evaluate(() => window.dispatchEvent(new Event('resize')));
    await focused(page, 'amount');
    await page.keyboard.press('Escape');
    await focused(page, 'amount');
    assert.equal(await page.evaluate(() => window.checkoutCount), 0);
});

test('keyboard reduces usable height only on the open sheet and never overrides pinch zoom', async t => {
    const page = await setup(t, 390);
    const panel = page.locator('#pos-order-panel');
    await page.keyboard.press('F3');
    await page.evaluate(() => {
        const view = window.visualViewport;
        Object.defineProperties(view, {
            height: { value: 340, configurable: true },
            offsetTop: { value: 20, configurable: true },
            scale: { value: 1, configurable: true }
        });
        view.dispatchEvent(new Event('resize'));
    });
    assert.deepEqual(await panel.evaluate(p => [p.style.maxHeight, p.style.bottom]), ['340px', '380px']);
    await page.evaluate(() => {
        Object.defineProperty(window.visualViewport, 'scale', { value: 2 });
        window.visualViewport.dispatchEvent(new Event('resize'));
    });
    assert.deepEqual(await panel.evaluate(p => [p.style.maxHeight, p.style.bottom]), ['', '']);
    await page.evaluate(() => {
        Object.defineProperty(window.visualViewport, 'scale', { value: 1 });
        window.visualViewport.dispatchEvent(new Event('resize'));
    });
    await page.keyboard.press('Escape');
    assert.deepEqual(await panel.evaluate(p => [p.style.maxHeight, p.style.bottom]), ['', '']);
    await focused(page, 'pos-order-open');
});

test('mobile markup has one accessible order close action, readable feedback and named quantity controls', () => {
    const pos = source('OJunnySyS.PosClient', 'Pages', 'PosClientPage.razor');
    assert.equal(pos.match(/aria-label="Cerrar panel de venta"/g).length, 1);
    assert.match(pos, /@if \(!_mobileOrderOpen\) \{ @OrderFeedback \}/);
    assert.match(pos, /@if \(_mobileOrderOpen && [^\n]+[\s\S]*?@OrderFeedback/);
    assert.equal(pos.match(/>@_error<\/div>/g).length, 1);
    assert.match(pos, /size-11[^>]*aria-label="Cerrar panel de venta"/);
    assert.match(pos, /aria-label="Quitar uno de @product.Name"/);
    assert.match(pos, /aria-label="Agregar uno de @product.Name"/);
    assert.match(pos, /id="pos-quantity-@product.Id" inputmode="decimal"/);
    assert.match(pos, /max-lg:landscape:max-h-/);
    assert.match(pos, /env\(safe-area-inset-bottom\)/);
});
