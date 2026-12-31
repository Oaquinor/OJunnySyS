// Keep field values, validation, submission and autofill in the native form.
(() => {
    const area = document.querySelector('.account-form-stage main');
    if (!area) return;
    const hideAll = [];
    for (const field of area.querySelectorAll('input[type="password"][id]')) {
        const wrapper = document.createElement('div');
        wrapper.className = 'account-private-field';
        const button = document.createElement('button');
        button.type = 'button';
        button.setAttribute('aria-controls', field.id);
        const show = visible => {
            field.type = visible ? 'text' : 'password';
            button.textContent = visible ? 'Ocultar' : 'Mostrar';
            button.setAttribute('aria-label', button.textContent + (field.id.startsWith('Confirm')
                ? ' confirmación' : field.autocomplete === 'current-password' ? ' clave actual' : ' clave nueva'));
        };
        const hide = () => { if (field.type !== 'password') show(false); };
        hideAll.push(hide);
        field.before(wrapper);
        wrapper.append(field, button);
        show(false);
        button.addEventListener('click', () => show(field.type === 'password'));
        wrapper.addEventListener('focusout', event => {
            if (!wrapper.contains(event.relatedTarget)) hide();
        });
        wrapper.addEventListener('keydown', event => {
            if (event.key === 'Escape') hide();
        });
        field.form?.addEventListener('submit', hide);
    }
    const mask = () => hideAll.forEach(hide => hide());
    window.addEventListener('pagehide', mask);
    window.addEventListener('blur', mask);
    document.addEventListener('visibilitychange', () => { if (document.hidden) mask(); });
    const firstError = area.querySelector('input.input-validation-error:not([type="hidden"]), .validation-summary-errors');
    if (firstError) {
        if (!firstError.matches('input')) firstError.tabIndex = -1;
        firstError.focus();
    }
})();
