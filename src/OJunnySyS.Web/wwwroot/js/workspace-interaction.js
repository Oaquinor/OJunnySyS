// Keyboard behavior shared by server-rendered workspaces. Blazor owns all actions
// and authorization. Only existing controls are focused or invoked here.
const workspace = '.workspace-shell'
const dialogSelector = workspace + ' [role="dialog"][aria-modal="true"]'
const focusable = 'a[href], button, input, select, textarea, summary, [tabindex]'
const dialogOrigins = new WeakMap()
const visible = node => node && node.getClientRects().length && !node.closest('[hidden],[inert]') &&
    getComputedStyle(node).visibility !== 'hidden'
const stops = root => Array.from(root.querySelectorAll(focusable))
    .filter(node => node.tabIndex >= 0 && !node.matches(':disabled') && visible(node))
let current = null
let lastFocus = null
document.addEventListener('focusin', event => {
    if (!event.target.closest(dialogSelector)) lastFocus = event.target
    // A compact query may fill the whole screen. Move to the applied result
    // only when its heading receives focus, never on a background refresh.
    if (event.target.matches(workspace + ' [data-result-heading]')) {
        const bounds = event.target.getBoundingClientRect()
        if (matchMedia('(max-width: 49.99rem)').matches || bounds.top < 0 || bounds.bottom > innerHeight)
            event.target.scrollIntoView({block:'start', behavior:'instant'})
    }
})

function syncDialog() {
    const next = Array.from(document.querySelectorAll(dialogSelector)).filter(visible).at(-1)
    if (current === next) return
    const previous = current
    current = next
    if (previous && !previous.isConnected && (!document.activeElement || document.activeElement === document.body)) {
        const origin = dialogOrigins.get(previous)
        if (origin?.isConnected && visible(origin) && (!next || next.contains(origin))) {
            origin.focus({preventScroll:true})
        }
        dialogOrigins.delete(previous)
    }
    if (!next) return
    if (!dialogOrigins.has(next)) {
        const origin = document.activeElement
        dialogOrigins.set(next, next.contains(origin) || origin === document.body ? lastFocus : origin)
    }
    if (!next.contains(document.activeElement)) {
        // Never focus a destructive or a submit button by default.
        const target = stops(next).find(n => n.matches('[data-dialog-dismiss], input:not([type="submit"]), select, textarea, button[aria-label="Cerrar"]'))
        if (!target) next.tabIndex = -1
        ;(target || next).focus({preventScroll:true})
    }
}

new MutationObserver(records => {
    if (current?.isConnected === false || records.some(record =>
        Array.from(record.addedNodes).some(n => n.nodeType === 1 && (n.matches(dialogSelector) || n.querySelector(dialogSelector))))) syncDialog()
}).observe(document.body, {childList:true, subtree:true})
syncDialog()

document.addEventListener('keydown', event => {
    if (event.defaultPrevented || event.isComposing || event.altKey) return
    const menu = document.getElementById('module-switcher')
    const toggle = document.querySelector('.atelier-module-button[aria-keyshortcuts]')
    if (toggle && !current && !event.repeat && (event.ctrlKey || event.metaKey) &&
        !event.shiftKey && event.key.toLowerCase() === 'k') {
        event.preventDefault()
        if (menu) menu.querySelector('input[type="search"]')?.focus()
        else toggle.click()
        return
    }
    if (!menu && !current && event.key === 'Escape') {
        const sidebar = event.target.closest('.workspace-sidebar')
        const mobile = sidebar?.querySelector('#primary-navigation-toggle:checked')
        if (mobile && visible(mobile)) {
            event.preventDefault()
            mobile.checked = false
            mobile.focus({preventScroll:true})
            return
        }
    }
    const scope = current || menu
    if (!scope || !visible(scope)) return
    if (event.key === 'Escape' && current) {
        // Only explicit, non-destructive opt-ins. Never simulate backdrop clicks.
        const dismiss = current.querySelector('[data-dialog-dismiss]:not(:disabled)')
        if (dismiss && !current.querySelector('[aria-expanded="true"]')) {
            event.preventDefault()
            dismiss.click()
        }
    }
    if (event.key === 'Tab') {
        const items = stops(scope)
        const [first, last] = [items[0], items.at(-1)]
        if (!first || !items.includes(document.activeElement) || document.activeElement === (event.shiftKey ? first : last)) {
            event.preventDefault()
            ;(event.shiftKey ? last : first)?.focus()
        }
    }
})

// Native disclosure keeps the links in the tab order while open.
function closeReportTools(event) {
    const tools = document.querySelector('.report-tools[open]')
    if (tools && !tools.contains(event.target)) tools.open = false
}
document.addEventListener('focusin', closeReportTools)
document.addEventListener('pointerdown', closeReportTools)
document.addEventListener('keydown', event => {
    if (event.key !== 'Escape' || event.defaultPrevented) return
    const panel = event.target.closest('.report-tools[open]')
    if (panel) {
        event.preventDefault()
        panel.open = false
        panel.querySelector('summary')?.focus()
    }
})
