const pendingFavorites = new Set();
const favoriteChannel = typeof BroadcastChannel === 'function' ? new BroadcastChannel('local-loop-favorites') : null;
const favoriteError = document.querySelector('[data-favorite-error]');

function favoriteForms(key) {
    return document.querySelectorAll(`[data-favorite-form="${key}"]`);
}

function setHeart(key, active) {
    for (const form of favoriteForms(key)) {
        form.querySelector('button').setAttribute('aria-pressed', String(active));
    }
}

async function removeSavedCard(card) {
    if (card.dataset.removing === 'true') return;
    card.dataset.removing = 'true';
    const grid = card.parentElement;
    const next = card.nextElementSibling ?? card.previousElementSibling;
    const hadFocus = card.contains(document.activeElement);

    if (!matchMedia('(prefers-reduced-motion: reduce)').matches) {
        await card.animate([{opacity: 1}, {opacity: 0, transform: 'scale(.98)'}], {duration: 150, fill: 'forwards'}).finished;
    }
    card.remove();
    const empty = grid.previousElementSibling;
    if (empty?.matches('[data-favorites-empty]') && !grid.children.length) empty.hidden = false;
    if (hadFocus) (next?.querySelector('.favorite-button') ?? document.querySelector('.business-category-links [aria-current]'))?.focus();
}

function commitFavorite(key, active) {
    setHeart(key, active);
    for (const form of favoriteForms(key)) {
        const item = form.closest('[data-business], [data-product-favourite]');
        if (item?.hasAttribute('data-business')) item.dataset.favourite = String(active);
        if (item?.hasAttribute('data-product-favourite')) item.dataset.productFavourite = String(active);
        const savedCard = form.closest('[data-saved-card="true"]');
        if (!active && savedCard) void removeSavedCard(savedCard);
    }
    document.dispatchEvent(new Event('local-loop:favorite-changed'));
}

favoriteChannel?.addEventListener('message', ({data}) => {
    if (/^(business|product)-\d+$/.test(data?.key) && typeof data.active === 'boolean') {
        commitFavorite(data.key, data.active);
    }
});

document.addEventListener('submit', async event => {
    const form = event.target;
    if (!form.matches('[data-favorite-form]')) return;
    event.preventDefault();

    const key = form.dataset.favoriteForm;
    if (pendingFavorites.has(key)) return;
    const wasFavorite = form.querySelector('button').getAttribute('aria-pressed') === 'true';
    pendingFavorites.add(key);
    favoriteError.hidden = true;
    setHeart(key, !wasFavorite);

    try {
        const response = await fetch(form.action, {
            method: 'POST',
            headers: {Accept: 'application/json'},
            body: new FormData(form)
        });
        const result = await response.json();
        if (!response.ok || typeof result.isFavorite !== 'boolean') {
            throw new Error(result.error || 'Could not update your favorites. Try again.');
        }
        commitFavorite(key, result.isFavorite);
        favoriteChannel?.postMessage({key, active: result.isFavorite});
    } catch (error) {
        setHeart(key, wasFavorite);
        favoriteError.textContent = error instanceof SyntaxError
            ? 'Could not update your favorites. Try again.'
            : error.message;
        favoriteError.hidden = false;
    } finally {
        pendingFavorites.delete(key);
    }
});
