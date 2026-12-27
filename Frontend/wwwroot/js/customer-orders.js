const orderTabs = document.querySelectorAll('[data-orders-tab]');

function showOrderGroup() {
    const current = location.hash === '#past-orders' ? '#past-orders' : '#active-orders';

    for (const link of orderTabs) {
        const selected = link.hash === current;
        document.getElementById(link.hash.slice(1)).hidden = !selected;
        if (selected) {
            link.setAttribute('aria-current', 'location');
        } else {
            link.removeAttribute('aria-current');
        }
    }

}

for (const link of orderTabs) {
    link.addEventListener('click', event => {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (location.hash !== link.hash) history.pushState(null, '', link.hash);
        showOrderGroup();
    });
}
window.addEventListener('hashchange', showOrderGroup);
window.addEventListener('popstate', showOrderGroup);
showOrderGroup();
