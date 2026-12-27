const workspace = document.querySelector('.partner-layout')
const desktopEditor = window.matchMedia('(min-width: 1000px)')
let openEditor
let editorTrigger

document.querySelector('.partner-editor-rail').addEventListener('close', event => {
    if (event.target.open || event.target !== openEditor) return
    workspace.classList.remove('has-editor')
    if (!document.activeElement || document.activeElement === document.body) editorTrigger?.focus()
    openEditor = null
}, true)

function presentEditor(dialog) {
    if (desktopEditor.matches) {
        workspace.classList.add('has-editor')
        dialog.show()
    } else {
        workspace.classList.remove('has-editor')
        dialog.showModal()
    }
    dialog.querySelector('input:not([type="hidden"]), select, textarea')?.focus()
}

desktopEditor.addEventListener('change', () => {
    if (!openEditor?.open) return
    openEditor.close()
    presentEditor(openEditor)
})

document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && desktopEditor.matches && openEditor?.open) {
        openEditor.close()
    }
})

document.addEventListener('click', event => {
    const opener = event.target.closest('[data-open-dialog]')
    const dialog = opener && document.getElementById(opener.dataset.openDialog)
    if (dialog && !dialog.open) {
        openEditor?.close()
        openEditor = dialog
        editorTrigger = opener
        presentEditor(dialog)
    }
    event.target.closest('[data-close-dialog]')?.closest('dialog')?.close()
})

const editorWithError = document.querySelector('[data-reopen-editor="true"]')
if (editorWithError) {
    document.querySelector(`[data-open-dialog="${editorWithError.id}"]`)?.click()
}

const productRows = document.querySelector('[data-product-rows]')
if (productRows) {
    const rows = [...productRows.rows]
    const search = document.querySelector('[data-product-search]')
    const category = document.querySelector('[data-product-category]')
    const status = document.querySelector('[data-product-status]')
    const sort = document.querySelector('[data-product-sort]')
    const empty = document.querySelector('[data-no-results]')
    const compare = {
        newest: (a, b) => Number(b.dataset.productId) - Number(a.dataset.productId),
        name: (a, b) => a.dataset.name.localeCompare(b.dataset.name),
        price: (a, b) => Number(a.dataset.price) - Number(b.dataset.price)
    }
    function filterProducts() {
        const query = search.value.trim().toLocaleLowerCase()
        const selectedCategory = category.value.toLocaleLowerCase()
        let visible = 0
        for (const row of rows.sort(compare[sort.value])) {
            row.hidden = !row.dataset.name.toLocaleLowerCase().includes(query) ||
                Boolean(selectedCategory && selectedCategory !== row.dataset.category.toLocaleLowerCase()) ||
                Boolean(status.value && status.value !== row.dataset.status)
            visible += Number(!row.hidden)
            productRows.append(row)
        }
        empty.hidden = visible > 0
    }
    search.addEventListener('input', filterProducts)
    for (const select of [category, status, sort]) {
        select.addEventListener('change', filterProducts)
    }
}
