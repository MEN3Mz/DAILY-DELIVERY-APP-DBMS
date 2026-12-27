const tabs = [...document.querySelectorAll("[data-market-tab]")];
const panels = tabs.map(tab => document.getElementById(tab.dataset.marketTab));
const search = document.getElementById("business-query");
const searchForm = document.getElementById("business-search");
const recommendedToggles = document.querySelectorAll("[data-recommended-toggle]");
let activeIndex = 0;
let matches = null;
let searchRequest;
let searchTimer;

function applyFilters() {
    const panel = panels[activeIndex];
    const filters = [...panel.querySelectorAll("[data-category-filter]")]
        .map(picker => picker.value.toLowerCase())
        .filter(Boolean);
    const term = search.value.trim().toLowerCase();
    const recommendedOnly = panel.querySelector("[data-recommended-toggle]").checked;
    const favouritesOnly = panel.querySelector("[data-business-favourites]").checked;
    const hasFilters = recommendedOnly || Boolean(term) || filters.length > 0;
    const cards = panel.querySelectorAll(".market-listing [data-business]");
    let visible = 0;
    for (const card of cards) {
        const categories = JSON.parse(card.dataset.menuCategories || "[]").map(category => category.toLowerCase());
        const matchesSearch = matches
            ? matches.has(Number(card.dataset.business))
            : card.dataset.search.toLowerCase().includes(term) && filters.every(value => categories.includes(value));
        card.hidden = (recommendedOnly && card.dataset.recommended !== "true") ||
            (favouritesOnly && card.dataset.favourite !== "true") || !matchesSearch;
        visible += Number(!card.hidden);
    }
    const empty = panel.querySelector("[data-empty]");
    empty.hidden = visible !== 0;
    const qualifier = recommendedOnly ? "recommended " : "";
    empty.textContent = `No ${qualifier}${empty.dataset.group} match your selection.`;
    panel.querySelector("[data-list-title]").textContent = recommendedOnly ? `Recommended ${empty.dataset.group}`
        : term || filters.length ? `Matching ${empty.dataset.group}`
        : `All ${empty.dataset.group}`;
}

function refreshSearch(delay = 0) {
    clearTimeout(searchTimer);
    searchRequest?.abort();
    matches = null;
    applyFilters();
    const keyword = search.value.trim();
    const category = panels[activeIndex].querySelector("[data-category-filter]")?.value;
    if (!keyword && !category) return;
    const request = new AbortController();
    searchRequest = request;
    searchTimer = setTimeout(async () => {
        const url = new URL(searchForm.dataset.searchUrl, location.origin);
        if (keyword) url.searchParams.set("q", keyword);
        if (category) url.searchParams.set("category", category);
        try {
            const response = await fetch(url, { signal: request.signal });
            if (!response.ok) return;
            const ids = await response.json();
            if (request.signal.aborted) return;
            matches = new Set(ids);
            applyFilters();
        } catch {
            // Keep the local results when the request is cancelled or unavailable.
        }
    }, delay);
}

function selectPanel(index) {
    activeIndex = index;
    for (const [position, tab] of tabs.entries()) {
        panels[position].hidden = position !== index;
        if (position === index) {
            tab.setAttribute("aria-current", "page");
        } else {
            tab.removeAttribute("aria-current");
        }
    }
    refreshSearch();
}

for (const [index, tab] of tabs.entries()) {
    tab.addEventListener("click", event => {
        event.preventDefault();
        selectPanel(index);
    });

    const panel = panels[index];
    panel.querySelector("[data-business-favourites]").addEventListener("change", applyFilters);
    const pickers = panel.querySelectorAll("[data-category-filter]");
    for (const picker of pickers) {
        picker.addEventListener("change", () => refreshSearch());
    }
}

searchForm.addEventListener("submit", event => {
    event.preventDefault();
    refreshSearch();
});
search.addEventListener("input", () => refreshSearch(300));
document.addEventListener("local-loop:favorite-changed", applyFilters);

for (const toggle of recommendedToggles) {
    toggle.addEventListener("change", applyFilters);
}

selectPanel(location.hash === "#pharmacies" ? 1 : 0);
