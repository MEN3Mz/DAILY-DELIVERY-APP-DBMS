const customerThemeKey = "daily.customerTheme";
const customerThemeRoot = document.documentElement;

try {
    if (localStorage.getItem(customerThemeKey) === "dark") customerThemeRoot.dataset.customerTheme = "dark";
} catch {
    // The toggle still works on the current page when browser storage is unavailable.
}

function syncCustomerTheme() {
    const toggle = document.querySelector("[data-customer-theme-toggle]");
    toggle?.setAttribute("aria-pressed", String(customerThemeRoot.dataset.customerTheme === "dark"));
}

document.addEventListener("DOMContentLoaded", syncCustomerTheme);
document.addEventListener("click", event => {
    if (!event.target.closest("[data-customer-theme-toggle]")) return;
    const dark = customerThemeRoot.dataset.customerTheme !== "dark";
    if (dark) customerThemeRoot.dataset.customerTheme = "dark";
    else delete customerThemeRoot.dataset.customerTheme;
    try {
        localStorage.setItem(customerThemeKey, dark ? "dark" : "light");
    } catch {
        // The current page already reflects the selection.
    }
    syncCustomerTheme();
});
