const categoryLinks = document.querySelectorAll("[data-menu-category]");
const menuGroups = document.querySelectorAll("[data-menu-group]");
const menuSearch = document.querySelector("[data-menu-search]");
const favoritesOnly = document.querySelector("[data-product-favourites]");
const recommendedToggle = document.querySelector("[data-recommended-toggle]");
const menuEmpty = document.querySelector("[data-menu-empty]");
const priceFormat = new Intl.NumberFormat("en-EG", { style: "currency", currency: "EGP", currencyDisplay: "code" });
let selectedCategory = "";
let cartRequestPending = false;

document.addEventListener("submit", async event => {
    const form = event.target;
    const summary = form.closest("#menu-cart-summary");
    if (!summary) return;
    event.preventDefault();
    if (cartRequestPending) return;

    const submitter = event.submitter;
    const noteError = form.querySelector("[data-menu-note-error]");
    const error = noteError ?? summary.querySelector("[data-menu-cart-error]");
    const noteDialog = noteError?.closest("dialog");
    cartRequestPending = true;
    error.hidden = true;
    summary.setAttribute("aria-busy", "true");
    try {
        const response = await fetch(form.action, { method: "POST", body: new FormData(form, submitter) });
        if (!response.ok) throw new Error("Cart request failed");

        const page = new DOMParser().parseFromString(await response.text(), "text/html");
        const updatedSummary = page.getElementById("menu-cart-summary");
        const updatedCart = page.querySelector(".market-cart");
        if (!updatedSummary || !updatedCart) throw new Error("Cart response was incomplete");
        const updatedError = updatedSummary.querySelector("[data-menu-cart-error]");
        if (noteError && !updatedError.hidden) {
            noteError.textContent = updatedError.textContent;
            noteError.hidden = false;
            return;
        }

        if (noteDialog?.open) noteDialog.close();
        document.querySelector(".market-cart").replaceWith(updatedCart);
        summary.replaceWith(updatedSummary);
        const label = submitter?.getAttribute("aria-label");
        const matchingButton = [...updatedSummary.querySelectorAll("button:not(:disabled)")]
            .find(button => button.getAttribute("aria-label") === label);
        const noteTrigger = noteDialog && updatedSummary.querySelector(`[commandfor="${CSS.escape(noteDialog.id)}"]`);
        (noteTrigger || matchingButton || updatedSummary.querySelector("button:not(:disabled), a"))?.focus({ preventScroll: true });
    } catch {
        error.textContent = "The cart update could not be confirmed. Refresh to check your cart.";
        error.hidden = false;
    } finally {
        cartRequestPending = false;
        summary.removeAttribute("aria-busy");
    }
});

function filterMenu() {
    const query = menuSearch.value.trim().toLowerCase();
    const recommendedOnly = recommendedToggle.checked;
    let visible = 0;
    for (const group of menuGroups) {
        let groupCount = 0;
        for (const item of group.querySelectorAll("[data-menu-text]")) {
            item.hidden = (favoritesOnly.checked && item.dataset.productFavourite !== "true") ||
                (recommendedOnly && item.dataset.productRecommended !== "true") ||
                !item.dataset.menuText.toLowerCase().includes(query);
            if (!item.hidden) groupCount++;
        }
        group.hidden = groupCount === 0 || (selectedCategory !== "" && group.dataset.menuGroup !== selectedCategory);
        if (!group.hidden) visible += groupCount;
    }
    menuEmpty.hidden = visible > 0;
    if (menuGroups.length > 0 || recommendedOnly) {
        menuEmpty.textContent = recommendedOnly && !query && !selectedCategory
            ? "No recommended products on this menu yet."
            : "No products match your selection.";
    }
}

for (const link of categoryLinks) {
    link.addEventListener("click", event => {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        selectedCategory = link.dataset.menuCategory;
        categoryLinks.forEach(item => item.removeAttribute("aria-current"));
        link.setAttribute("aria-current", "true");
        filterMenu();
    });
}
menuSearch.addEventListener("input", filterMenu);
favoritesOnly.addEventListener("change", () => {
    if (favoritesOnly.checked) recommendedToggle.checked = false;
    filterMenu();
});
recommendedToggle.addEventListener("change", () => {
    if (recommendedToggle.checked) favoritesOnly.checked = false;
    filterMenu();
});
document.addEventListener("local-loop:favorite-changed", filterMenu);

function bindQuantityForm(form) {
    const quantity = form.elements.quantity;
    const minus = form.querySelector("[data-quantity-minus]");
    const plus = form.querySelector("[data-quantity-plus]");
    const submit = form.querySelector("[data-cart-submit]");
    const total = form.querySelector("[data-cart-total]");
    const feedback = form.querySelector("[data-modal-feedback]");
    const dialog = form.closest("dialog");

    function updateButtons() {
        const valid = quantity.validity.valid;
        minus.disabled = !quantity.value || quantity.valueAsNumber <= Number(quantity.min);
        plus.disabled = quantity.valueAsNumber >= Number(quantity.max);
        submit.disabled = cartRequestPending || !valid;
        total.textContent = valid ? priceFormat.format(Number(form.dataset.unitPrice) * quantity.valueAsNumber) : "—";
    }

    minus.addEventListener("click", () => {
        quantity.stepDown();
        updateButtons();
    });
    plus.addEventListener("click", () => {
        if (!quantity.value) quantity.value = quantity.min;
        else quantity.stepUp();
        updateButtons();
    });
    quantity.addEventListener("input", updateButtons);
    updateButtons();

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (cartRequestPending || !form.reportValidity()) return;

        const card = form.closest(".menu-product");
        cartRequestPending = true;
        feedback.hidden = true;
        updateButtons();
        try {
            const response = await fetch(form.action, { method: "POST", body: new FormData(form) });
            if (!response.ok) throw new Error("Cart request failed");

            const page = new DOMParser().parseFromString(await response.text(), "text/html");
            const updatedCard = page.getElementById(card.id);
            const updatedCart = page.querySelector(".market-cart");
            const updatedSummary = page.getElementById("menu-cart-summary");
            const notice = updatedCard?.querySelector("[data-cart-added]");
            if (!notice || !updatedCart || !updatedSummary) throw new Error("Cart response was incomplete");

            document.querySelector(".market-cart").replaceWith(updatedCart);
            document.getElementById("menu-cart-summary").replaceWith(updatedSummary);
            if (notice.dataset.cartAdded !== "true") {
                feedback.textContent = notice.textContent;
                feedback.hidden = false;
                return;
            }

            const favorite = card.querySelector(".favorite-button").getAttribute("aria-pressed");
            updatedCard.querySelector(".favorite-button").setAttribute("aria-pressed", favorite);
            updatedCard.dataset.productFavourite = card.dataset.productFavourite;
            if (dialog.open) dialog.close();
            card.replaceWith(updatedCard);
            cartRequestPending = false;
            const updatedForm = updatedCard.querySelector(".product-cart-form");
            if (updatedForm) bindQuantityForm(updatedForm);
            filterMenu();
            (updatedCard.querySelector(".menu-add") ?? updatedCard.querySelector(".favorite-button")).focus({ preventScroll: true });
        } catch {
            feedback.textContent = "The cart update could not be confirmed. Refresh to check your cart.";
            feedback.hidden = false;
        } finally {
            cartRequestPending = false;
            updateButtons();
        }
    });
}

document.querySelectorAll(".product-cart-form").forEach(bindQuantityForm);
