const availabilityForm = document.querySelector(".rider-availability");
if (availabilityForm) {
    const toggle = availabilityForm.querySelector("[role=switch]");
    const label = availabilityForm.querySelector("[data-availability-label]");
    const status = availabilityForm.querySelector("[data-availability-status]");
    const errorMessage = availabilityForm.querySelector(".rider-availability-error");

    function renderAvailability(available) {
        toggle.setAttribute("aria-checked", String(available));
        label.textContent = available ? "Available" : "Unavailable";
        status.textContent = available ? "Accepting orders" : "Not accepting orders";
        availabilityForm.elements.available.value = String(!available);
    }

    availabilityForm.addEventListener("submit", async event => {
        event.preventDefault();
        if (toggle.getAttribute("aria-disabled") === "true") return;

        const previous = toggle.getAttribute("aria-checked") === "true";
        const data = new FormData(availabilityForm, toggle);
        toggle.setAttribute("aria-disabled", "true");
        errorMessage.hidden = true;
        renderAvailability(!previous);

        try {
            const response = await fetch(availabilityForm.getAttribute("action"), {
                method: "POST",
                headers: { Accept: "application/json" },
                body: data
            });
            const result = await response.json();
            if (!response.ok || typeof result.available !== "boolean") {
                throw new Error(result.error || "Availability could not be saved. Try again.");
            }
            renderAvailability(result.available);
        } catch (error) {
            renderAvailability(previous);
            errorMessage.textContent = error instanceof SyntaxError
                ? "Availability could not be saved. Try again."
                : error.message;
            errorMessage.hidden = false;
        } finally {
            toggle.removeAttribute("aria-disabled");
        }
    });
}
