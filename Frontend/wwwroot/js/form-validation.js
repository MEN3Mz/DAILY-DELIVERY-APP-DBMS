const inlineFormWarnings = new WeakMap()

function showFormWarning(form, message) {
    let warning = inlineFormWarnings.get(form)
    if (!warning) {
        warning = document.createElement('p')
        warning.className = 'daily-form-warning'
        warning.tabIndex = -1
        warning.setAttribute('role', 'alert')
        form.append(warning)
        inlineFormWarnings.set(form, warning)
    }
    warning.textContent = message
    warning.hidden = false
    return warning
}

document.addEventListener('invalid', event => {
    const field = event.target
    if (!field.form || !field.validationMessage) return
    const label = field.labels?.[0]?.firstChild?.textContent.trim()
    if (field.form.querySelector('input:invalid, select:invalid, textarea:invalid') === field) {
        showFormWarning(field.form, label ? `${label}: ${field.validationMessage}` : field.validationMessage)
    }
}, true)

document.addEventListener('input', event => {
    const warning = inlineFormWarnings.get(event.target.form)
    if (warning) warning.hidden = true
})

window.addEventListener('submit', async event => {
    const form = event.target
    if (event.defaultPrevented || form.method !== 'post') return
    const url = new URL(event.submitter?.getAttribute('formaction') || form.action, location.href)
    const inlineRoute = /^\/(?:(?:admin|partner|rider)\/action|(?:admin\/)?login|register)\/?$/
    if (url.origin !== location.origin || !inlineRoute.test(url.pathname)) return

    event.preventDefault()
    if (form.dataset.inlineSubmitting === 'true') return
    form.dataset.inlineSubmitting = 'true'
    try {
        const response = await fetch(url, {
            method: 'POST',
            headers: { 'X-Daily-Form': 'inline' },
            body: new FormData(form, event.submitter)
        })
        if (response.redirected) {
            location.assign(response.url)
            return
        }
        const result = response.headers.get('Content-Type')?.includes('application/json') ? await response.json() : {}
        if (response.ok && result.redirect) {
            location.assign(result.redirect)
            return
        }
        showFormWarning(form, result.error || 'The change could not be saved. Check your entries and try again.').focus()
    } catch {
        showFormWarning(form, 'Could not connect. Check your connection before trying again.').focus()
    } finally {
        delete form.dataset.inlineSubmitting
    }
})
