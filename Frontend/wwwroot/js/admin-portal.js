for (const dialog of document.querySelectorAll(".admin-workspace td dialog")) {
    document.querySelector(".admin-workspace").append(dialog);
}

const loading = document.querySelector("[data-admin-loading]");
document.addEventListener("click", event => {
    if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const link = event.target.closest(".admin-sidebar a, .admin-tabs a");
    if (link && !link.hash) loading.hidden = false;
});
window.addEventListener("pageshow", () => { loading.hidden = true; });

if (!("commandForElement" in HTMLButtonElement.prototype)) {
    document.addEventListener("click", event => {
        const button = event.target.closest("button[command][commandfor]");
        const dialog = button && document.getElementById(button.getAttribute("commandfor"));
        if (!(dialog instanceof HTMLDialogElement)) return;
        if (button.getAttribute("command") === "show-modal") dialog.showModal();
        if (button.getAttribute("command") === "close") dialog.close();
    });
}

const error = document.querySelector("[data-admin-error]");
const failedId = error?.dataset.adminFailedDialog;
const failedDialog = failedId && [...document.querySelectorAll("[data-admin-error-key]")]
    .find(dialog => dialog.dataset.adminErrorKey === failedId);
if (failedDialog instanceof HTMLDialogElement) {
    const fields = failedDialog.querySelector("form").elements;
    for (const [name, value] of Object.entries(JSON.parse(error.dataset.adminFormValues || "{}"))) {
        const field = fields.namedItem(name);
        if (field) field.value = value;
    }
    failedDialog.querySelector("footer")?.before(error);
    failedDialog.showModal();
}

for (const form of document.querySelectorAll(".admin-dialog form")) {
    const role = form.elements.namedItem("Options.Type");
    const zone = form.elements.namedItem("Options.ZoneId");
    if (role && zone) {
        function showZone() {
            const usesZone = role.value === "Zone Admin";
            zone.disabled = !usesZone;
            zone.closest("[data-admin-zone-field]").hidden = !usesZone;
        }
        role.addEventListener("change", showZone);
        showZone();
    }

    const preview = form.querySelector("[data-admin-voucher-preview]");
    if (preview) {
        const dateFormat = new Intl.DateTimeFormat("en-GB", { day: "numeric", month: "short", year: "numeric", timeZone: "UTC" });
        function updateVoucherPreview() {
            const code = form.elements.namedItem("name").value.trim();
            const expiry = form.elements.namedItem("Options.Expiry").valueAsDate;
            const price = form.elements.namedItem("price").valueAsNumber;
            const percentage = form.elements.namedItem("available").value === "true";
            preview.hidden = !code || !expiry || !(price > 0);
            if (preview.hidden) return;
            preview.querySelector(".voucher-information strong").textContent = code;
            preview.querySelector(".voucher-information > span").textContent = `Expires ${dateFormat.format(expiry)}`;
            preview.querySelector(".voucher-discount strong").textContent = percentage ? `${price}%` : `EGP ${price.toFixed(2)}`;
        }
        form.addEventListener("input", updateVoucherPreview);
        updateVoucherPreview();
    }
}

const dateForm = document.querySelector("[data-admin-dates]");
if (dateForm) {
    const from = dateForm.elements.namedItem("from");
    const to = dateForm.elements.namedItem("to");
    function checkDates() {
        const reversed = from.value && to.value && from.value > to.value;
        to.setCustomValidity(reversed ? "Choose an end date on or after the start date." : "");
    }
    dateForm.addEventListener("input", checkDates);
    dateForm.addEventListener("change", () => {
        checkDates();
        dateForm.requestSubmit();
    });
    dateForm.addEventListener("submit", () => { loading.hidden = false; });
}

for (const section of document.querySelectorAll("[data-admin-table]")) {
    const body = section.querySelector("tbody");
    if (!body) continue;
    const rows = [...body.rows].map(row => {
        const cells = [...row.querySelectorAll("[data-column]")];
        return {
            row,
            values: new Map(cells.map(cell => [cell.dataset.column, cell.dataset.sortValue])),
            searchText: cells.map(cell => cell.textContent.trim()).join(" ").toLocaleLowerCase()
        };
    });
    const search = section.querySelector("[data-admin-search]");
    const filters = [...section.querySelectorAll("[data-admin-filter]")];
    const headings = [...section.querySelectorAll("[data-sort-column]")];
    const pagination = section.querySelector("[data-admin-pagination]");
    const previous = section.querySelector("[data-admin-prev]");
    const next = section.querySelector("[data-admin-next]");
    const label = section.querySelector("[data-admin-pagination-label]");
    const noMatch = section.querySelector("[data-admin-no-match]");
    const collator = new Intl.Collator(undefined, { numeric: true, sensitivity: "base" });
    const pageSize = 12;
    let page = 0;
    let sort = null;

    function render() {
        const query = search?.value.trim().toLocaleLowerCase() ?? "";
        const matching = rows.filter(item => item.searchText.includes(query) &&
            filters.every(filter => !filter.value || item.values.get(filter.dataset.adminFilter) === filter.value));
        if (sort) {
            matching.sort((a, b) => {
                const left = a.values.get(sort.column) ?? "";
                const right = b.values.get(sort.column) ?? "";
                return sort.direction * (sort.numeric ? Number(left) - Number(right) : collator.compare(left, right));
            });
        }
        const offset = page * pageSize;
        const visible = matching.slice(offset, offset + pageSize);
        for (const { row } of rows) row.hidden = true;
        for (const { row } of visible) {
            row.hidden = false;
            body.append(row);
        }
        noMatch.hidden = matching.length > 0;
        pagination.hidden = matching.length <= pageSize;
        previous.disabled = page === 0;
        next.disabled = offset + pageSize >= matching.length;
        label.textContent = matching.length ? `${offset + 1}–${offset + visible.length} of ${matching.length}` : "";
    }
    function restart() {
        page = 0;
        render();
    }
    search?.addEventListener("input", restart);
    for (const filter of filters) filter.addEventListener("change", restart);
    for (const button of headings) {
        button.addEventListener("click", () => {
            const column = button.dataset.sortColumn;
            const direction = sort?.column === column ? -sort.direction : 1;
            sort = { column, direction, numeric: button.dataset.sortNumber === "true" };
            for (const heading of headings) heading.closest("th").removeAttribute("aria-sort");
            button.closest("th").setAttribute("aria-sort", direction === 1 ? "ascending" : "descending");
            restart();
        });
    }
    previous.addEventListener("click", () => { page--; render(); });
    next.addEventListener("click", () => { page++; render(); });
    render();
}
