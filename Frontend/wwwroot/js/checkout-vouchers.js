const voucherPaymentForm = document.getElementById("checkout-payment");
const voucherRemoveLinks = document.querySelectorAll("[data-voucher-remove]");

function paymentSelection() {
    const paymentMethod = voucherPaymentForm?.querySelector("input[name=paymentMethod]:checked")?.value ?? "";
    const cardId = paymentMethod === "Card"
        ? voucherPaymentForm.querySelector("input[name=cardId]:checked")?.value ?? ""
        : "";
    return { paymentMethod, cardId };
}

function updateVoucherRemoval() {
    const selection = Object.entries(paymentSelection());
    for (const link of voucherRemoveLinks) {
        const url = new URL(link.href);
        for (const [name, value] of selection) {
            if (value) url.searchParams.set(name, value);
            else url.searchParams.delete(name);
        }
        link.href = url.href;
    }
}

voucherPaymentForm?.addEventListener("change", updateVoucherRemoval);
window.addEventListener("pageshow", updateVoucherRemoval);
updateVoucherRemoval();

for (const form of document.querySelectorAll('[data-checkout-cart-action="true"] form')) {
    form.addEventListener("formdata", event => {
        for (const [name, value] of Object.entries(paymentSelection())) {
            if (value) event.formData.set(name, value);
        }
    });
}

for (const form of document.querySelectorAll("[data-voucher-submit]")) {
    function refresh() {
        const selected = form.querySelector("input[name=voucherId]:checked");
        const apply = form.querySelector("[data-voucher-apply]");
        const preview = form.querySelector("[data-voucher-selection]");
        if (apply) apply.disabled = !selected;
        if (preview) preview.textContent = selected
            ? `${selected.dataset.code} · Save EGP ${selected.dataset.savings}`
            : initialPreview;
    }

    const initialPreview = form.querySelector("[data-voucher-selection]")?.textContent ?? "";
    form.addEventListener("change", refresh);
    form.addEventListener("submit", event => {
        if (form.dataset.submitting === "true") {
            event.preventDefault();
            return;
        }
        for (const [name, value] of Object.entries(paymentSelection())) {
            form.elements[name].value = value;
        }
        form.dataset.submitting = "true";
        form.querySelector("button[type=submit]").disabled = true;
    });
    window.addEventListener("pageshow", () => {
        delete form.dataset.submitting;
        form.querySelector("button[type=submit]").disabled = false;
        refresh();
    });
    refresh();
}
