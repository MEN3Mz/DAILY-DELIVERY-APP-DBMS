const accountPanels = {
    login: document.getElementById("login-panel"),
    register: document.getElementById("register-panel")
};
const accountLinks = document.querySelectorAll("[data-account-switch]");
const accountTabs = document.querySelectorAll(".account-tabs [data-account-switch]");

for (const link of accountLinks) {
    link.addEventListener("click", event => {
        if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) {
            return;
        }

        event.preventDefault();
        const active = link.dataset.accountSwitch;

        for (const [name, panel] of Object.entries(accountPanels)) {
            panel.hidden = name !== active;
        }

        for (const tab of accountTabs) {
            if (tab.dataset.accountSwitch === active) {
                tab.setAttribute("aria-current", "page");
                tab.focus();
            } else {
                tab.removeAttribute("aria-current");
            }
        }
    });
}
