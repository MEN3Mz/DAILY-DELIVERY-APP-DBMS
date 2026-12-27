document.addEventListener("error", event => {
    if (event.target instanceof HTMLImageElement && event.target.matches("[data-business-logo]")) {
        event.target.remove();
    }
}, true);

for (const logo of document.querySelectorAll("img[data-business-logo]")) {
    if (logo.complete && !logo.naturalWidth) logo.remove();
}
