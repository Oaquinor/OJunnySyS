// El archivo, los encabezados y las filas permanecen en el navegador.
// Solo readContact devuelve un par nombre/correo al componente interactivo.
const sessions = new WeakMap()
const limit = 1024 * 1024
const normalize = value => value.normalize('NFD').replace(/\p{M}/gu, '').trim().toLowerCase().replace(/\s+/g, ' ')
const invalidText = /[\u0000-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]/u
const looksLikeFormula = /^[=+@-]/

class InvalidCsv extends Error {}

// El recorte de espacios se hace después de reconocer los campos entrecomillados.
export function parseResponses(text) {
    const input = text.replace(/^\uFEFF/, '')
    if (!input.trim()) throw new InvalidCsv('El archivo está vacío.')
    if (input.includes('\0')) throw new InvalidCsv('Guarda las respuestas como CSV UTF-8.')
    let separator = null
    let quoted = false
    for (let i = 0; i < input.length; i++) {
        const ch = input[i]
        if (ch === '"') quoted = !quoted
        if (!quoted && (ch === '\n' || ch === '\r')) break
        if (!quoted && (ch === ',' || ch === ';')) { separator = ch; break }
    }
    if (!separator) throw new InvalidCsv('Se necesitan al menos dos encabezados separados por coma o punto y coma.')

    let field = '', row = [], closed = false, headers = null
    const records = []
    quoted = false
    function pushField() {
        if (row.length >= 128 || field.length > 16384)
            throw new InvalidCsv('Reduce el archivo a 128 columnas y 16 384 caracteres por campo como máximo.')
        row.push(field.trim())
        field = ''
        closed = false
    }
    function pushRow() {
        pushField()
        const values = row
        row = []
        if (values.length === 1 && !values[0]) return
        if (!headers) {
            if (values.some(value => !value || value.length > 240 || invalidText.test(value)))
                throw new InvalidCsv('Cada columna necesita un título de una línea de hasta 240 caracteres.')
            if (new Set(values.map(normalize)).size !== values.length)
                throw new InvalidCsv('Hay títulos de columna repetidos. Asígnales nombres distintos antes de continuar.')
            headers = values
        } else {
            if (values.length !== headers.length)
                throw new InvalidCsv('Revisa el número de columnas de la respuesta ' + (records.length + 1) + '.')
            if (records.length >= 2000) throw new InvalidCsv('Selecciona un archivo con hasta 2 000 respuestas.')
            records.push(values)
        }
    }
    for (let i = 0; i < input.length; i++) {
        const ch = input[i]
        if (quoted) {
            if (ch !== '"') field += ch
            else if (input[i + 1] === '"') { field += '"'; i++ }
            else { quoted = false; closed = true }
        } else if (ch === separator) pushField()
        else if (ch === '\r' || ch === '\n') {
            pushRow()
            if (ch === '\r' && input[i + 1] === '\n') i++
        } else if (ch === '"' && !field && !closed) quoted = true
        else if (closed || ch === '"') throw new InvalidCsv('Revisa las comillas del CSV y vuelve a seleccionarlo.')
        else field += ch
    }
    if (quoted) throw new InvalidCsv('Hay un campo entre comillas sin cerrar.')
    if (field || row.length || closed) pushRow()
    if (!headers || !records.length) throw new InvalidCsv('El archivo necesita encabezados y al menos una respuesta.')
    return { headers, records }
}

export function validateContact(name, email) {
    if (!name || name.length > 120 || invalidText.test(name) || looksLikeFormula.test(name))
        return 'El nombre debe ocupar una línea, sin fórmulas y con un máximo de 120 caracteres.'
    if (email.length > 200 || invalidText.test(email) || looksLikeFormula.test(email) ||
        !/^[^\s@,;<>]+@[^\s@,;<>]+\.[^\s@,;<>.]+$/u.test(email))
        return 'Revisa el correo de la respuesta elegida. Solo se admite una dirección de hasta 200 caracteres.'
    return ''
}

export function connect(root) {
    const get = key => root.querySelector('[data-forms-' + key + ']')
    const file = get('file'), fields = get('fields'), message = get('message'), error = get('error')
    const name = get('name'), email = get('email'), row = get('row'), search = get('search')
    const preview = get('preview'), person = get('person'), contact = get('contact')
    let records = [], revision = 0

    function reset() {
        revision++
        file.value = search.value = ''
        fields.hidden = preview.hidden = true
        error.textContent = message.textContent = person.textContent = contact.textContent = ''
        for (const select of [name, email, row]) select.replaceChildren()
        records = []
    }

    function selected() {
        if (!records.length || name.value === '' || email.value === '' || name.value === email.value || row.value === '') return null
        const values = records[Number(row.value)]
        if (!values) return null
        return { name: values[Number(name.value)], email: values[Number(email.value)] }
    }

    function show() {
        const result = selected()
        preview.hidden = true
        person.textContent = contact.textContent = ''
        if (!result) return
        error.textContent = validateContact(result.name, result.email)
        if (error.textContent) return
        person.textContent = result.name
        const [user, domain] = result.email.split('@')
        contact.textContent = user.slice(0, 1) + '•••@' + domain
        preview.hidden = false
    }

    function list() {
        error.textContent = ''
        row.replaceChildren()
        if (name.value === '' || email.value === '' || name.value === email.value) {
            message.textContent = records.length + ' respuestas. Elige dos columnas distintas.'
            if (name.value !== '' && name.value === email.value) error.textContent = 'El nombre y el correo deben venir de columnas diferentes.'
        } else {
            const query = normalize(search.value)
            const options = document.createDocumentFragment()
            for (const [index, values] of records.entries()) {
                if (query && ![name.value, email.value].some(i => normalize(values[i]).includes(query))) continue
                options.append(new Option('Respuesta ' + (index + 1), String(index)))
            }
            row.append(options)
            message.textContent = row.length ? row.length + ' de ' + records.length + ' respuestas' : 'Sin coincidencias. Cambia la búsqueda.'
        }
        show()
    }

    function columns(select, headers, labels) {
        select.replaceChildren(new Option('Selecciona una columna', ''))
        headers.forEach((header, i) => select.add(new Option(header, String(i))))
        const matches = headers.map((header, i) => labels.includes(normalize(header)) ? i : -1).filter(i => i >= 0)
        if (matches.length === 1) select.value = String(matches[0])
    }

    file.addEventListener('change', async () => {
        const item = file.files[0]
        reset()
        if (!item) return
        const pending = revision
        try {
            if (!/\.csv$/i.test(item.name)) throw new InvalidCsv('Selecciona el CSV de respuestas. Si recibiste un ZIP, extráelo primero.')
            if (!item.size || item.size > limit) throw new InvalidCsv('El CSV debe contener datos y pesar como máximo 1 MiB.')
            message.textContent = 'Leyendo respuestas en este navegador…'
            const bytes = await item.arrayBuffer()
            if (revision !== pending || !root.isConnected) return
            const parsed = parseResponses(new TextDecoder('utf-8', { fatal: true }).decode(bytes))
            records = parsed.records
            columns(name, parsed.headers, ['nombre', 'nombre completo', 'nombre y apellido', 'nombres y apellidos', 'full name', 'name'])
            columns(email, parsed.headers, ['correo', 'correo electronico', 'direccion de correo electronico', 'email', 'e-mail', 'email address'])
            fields.hidden = false
            list()
        } catch (ex) {
            if (revision !== pending) return
            reset()
            error.textContent = ex instanceof InvalidCsv ? ex.message : 'No se pudo leer el archivo. Selecciona un CSV válido en UTF-8.'
        }
    })
    for (const control of [name, email]) control.addEventListener('change', list)
    search.addEventListener('input', list)
    row.addEventListener('change', show)
    get('clear').addEventListener('click', () => { reset(); file.focus() })
    root.addEventListener('toggle', () => { if (!root.open) reset() })
    sessions.set(root, { reset, selected })
    file.disabled = false
}

export function readContact(root) {
    const fields = root.parentElement?.querySelectorAll('[data-forms-draft] input')
    if (!fields || fields.length !== 2 || Array.from(fields).some(field => field.value)) return null
    const result = sessions.get(root)?.selected()
    if (!root.open || !result || validateContact(result.name, result.email)) return null
    return result
}

export function showError(root, message) {
    root.querySelector('[data-forms-error]').textContent = message
}

export function clear(root) {
    sessions.get(root)?.reset()
    root.open = false
}
