const quantityForms = [...document.querySelectorAll("[data-cart-quantity]")];
const placeOrder = document.querySelector("[data-checkout-submit]");
const quantityHint = document.querySelector("[data-quantity-checkout-hint]");
let checkoutDraft = null;
let checkoutSaveTimer;

for (const form of quantityForms) {
    const quantity = form.elements.quantity;
    const original = Number(form.elements.previousQuantity.value);
    const minus = form.querySelector("[data-quantity-minus]");
    const plus = form.querySelector("[data-quantity-plus]");
    const update = form.querySelector("[data-quantity-update]");
    const automatic = form.closest("[data-checkout-cart-action]") !== null;

    function refreshButtons() {
        const value = quantity.valueAsNumber;
        const valid = quantity.validity.valid;
        minus.disabled = !valid || value <= Number(quantity.min);
        plus.disabled = !valid || value >= Number(quantity.max);
        update.disabled = !valid || value === original;
        if (placeOrder && quantityHint) {
            form.dataset.quantityDirty = String(value !== original);
            const hasDraft = quantityForms.some(item => item.dataset.quantityDirty === "true");
            placeOrder.disabled = hasDraft;
            quantityHint.hidden = !hasDraft;
        }
    }

    function saveCheckoutQuantity() {
        if (!automatic) return;
        clearTimeout(checkoutSaveTimer);
        const changed = quantity.valueAsNumber !== original;
        checkoutDraft = changed ? form : null;
        for (const other of quantityForms) {
            if (other === form) continue;
            for (const control of other.querySelectorAll("button, input[type=number]")) {
                if (checkoutDraft && !control.disabled) {
                    control.dataset.checkoutLocked = "true";
                    control.disabled = true;
                } else if (!checkoutDraft && control.dataset.checkoutLocked === "true") {
                    control.disabled = false;
                    delete control.dataset.checkoutLocked;
                }
            }
        }
        if (changed && quantity.validity.valid) {
            checkoutSaveTimer = setTimeout(() => form.requestSubmit(), 400);
        }
    }

    if (automatic) {
        update.hidden = true;
        form.addEventListener("submit", event => {
            if (form.dataset.saving === "true") event.preventDefault();
            else {
                clearTimeout(checkoutSaveTimer);
                form.dataset.saving = "true";
            }
        });
    }

    minus.addEventListener("click", () => {
        quantity.stepDown();
        refreshButtons();
        saveCheckoutQuantity();
    });
    plus.addEventListener("click", () => {
        quantity.stepUp();
        refreshButtons();
        saveCheckoutQuantity();
    });
    quantity.addEventListener("input", () => {
        refreshButtons();
        saveCheckoutQuantity();
    });
    minus.hidden = false;
    plus.hidden = false;
    refreshButtons();
}

const checkoutPayment = document.getElementById("checkout-payment");
if (checkoutPayment) {
    function syncSavedCardSelection() {
        const payByCard = checkoutPayment.elements.paymentMethod.value === "Card";
        for (const card of checkoutPayment.querySelectorAll("input[name=cardId]")) {
            card.required = payByCard;
            card.disabled = !payByCard;
        }
    }
    checkoutPayment.addEventListener("change", syncSavedCardSelection);
    syncSavedCardSelection();
}
