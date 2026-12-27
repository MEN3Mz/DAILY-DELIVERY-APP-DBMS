for (const toggle of document.querySelectorAll("[data-password-toggle]")) {
    const field = document.getElementById(toggle.getAttribute("aria-controls"));
    const label = toggle.getAttribute("aria-label").slice("Show ".length);
    toggle.hidden = false;
    toggle.addEventListener("click", () => {
        const visible = field.type === "password";
        field.type = visible ? "text" : "password";
        toggle.setAttribute("aria-pressed", String(visible));
        toggle.setAttribute("aria-label", `${visible ? "Hide" : "Show"} ${label}`);
    });
}
