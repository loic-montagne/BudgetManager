import { installAnimatedDisclosure } from './card-disclosure.js';

const dashboard = document.querySelector('[data-dashboard]');
const storageKey = 'dashboard.v1.' + dashboard.dataset.dashboard;
const scenarios = [...dashboard.querySelectorAll('[data-scenario]')];
const orderItems = [...dashboard.querySelectorAll('[data-order]')];
const form = dashboard.querySelector('#preferences');
const choose = dashboard.querySelector('#choose');
const customize = dashboard.querySelector('#customize');
const palette = ['#22b88e', '#608fed', '#efa244', '#aa83e7', '#df7171', '#39b4c6', '#d671ae', '#9ca84b'];
const categories = new Map();
const scenarioDisclosures = new WeakMap();

dashboard.querySelectorAll('[data-category]').forEach(element => {
    const id = element.dataset.category;
    if (!categories.has(id)) {
        const index = categories.size;
        categories.set(id, palette[index] ?? 'hsl(' + (index * 137.5 % 360) + ' 57% 51%)');
    }
    element.style.setProperty('--slice', categories.get(id));
});

function readPreferences() {
    try {
        const value = JSON.parse(localStorage.getItem(storageKey));
        if (Array.isArray(value?.widgets) && Array.isArray(value.order)) return value;
    } catch {
        // Browsers can deny storage access or contain stale preferences.
    }
    return { widgets: ['Spending', 'Equilibrium'], order: [], fold: false };
}

let preferences = readPreferences();

function arrange(items, key, order) {
    const position = new Map(order.map((id, index) => [id, index]));
    const rank = item => position.get(item.dataset[key]) ?? order.length;
    const sorted = [...items].sort((a, b) => rank(a) - rank(b));
    sorted.forEach(item => item.parentNode.append(item));
}

function setScenarioExpanded(card, expanded) {
    const body = card.querySelector('.scenario-body');
    const button = card.querySelector('.scenario-toggle');
    button.setAttribute('aria-expanded', String(expanded));
    body.hidden = !expanded;
}

function applyPreferences(previous) {
    arrange(scenarios, 'scenario', preferences.order);
    scenarios.forEach(card => {
        card.querySelectorAll('[data-widget]').forEach(widget => {
            widget.hidden = !preferences.widgets.includes(widget.dataset.widget);
        });
        if (previous === undefined)
            setScenarioExpanded(card, preferences.fold !== true);
        else if (previous.fold !== preferences.fold)
            scenarioDisclosures.get(card).setExpanded(preferences.fold !== true);
    });
}

function updateArrows() {
    orderItems.forEach(item => {
        item.querySelector('[data-move="-1"]').disabled = !item.previousElementSibling;
        item.querySelector('[data-move="1"]').disabled = !item.nextElementSibling;
    });
}

function prepareForm() {
    form.querySelectorAll('[name=widgets]').forEach(input => {
        input.checked = preferences.widgets.includes(input.value);
    });
    form.elements.fold.checked = preferences.fold === true;
    arrange(orderItems, 'order', preferences.order);
    updateArrows();
}

applyPreferences();
scenarios.forEach(card => {
    const body = card.querySelector('.scenario-body');
    const button = card.querySelector('.scenario-toggle');
    scenarioDisclosures.set(card, installAnimatedDisclosure(button, body,
        () => button.getAttribute('aria-expanded') === 'true',
        expanded => setScenarioExpanded(card, expanded)));
});

dashboard.querySelectorAll('[data-open]').forEach(button => {
    button.addEventListener('click', () => {
        if (button.dataset.open === 'customize') prepareForm();
        dashboard.querySelector('#' + button.dataset.open).showModal();
    });
});

dashboard.querySelectorAll('[data-dismiss]').forEach(button => {
    button.addEventListener('click', () => button.closest('dialog').close());
});

form?.querySelectorAll('[data-move]').forEach(button => {
    button.addEventListener('click', () => {
        const item = button.closest('li');
        if (button.dataset.move === '-1') item.previousElementSibling?.before(item);
        else item.nextElementSibling?.after(item);
        updateArrows();
        (button.disabled ? item.querySelector('button:enabled') : button)?.focus();
    });
});

form?.addEventListener('reset', () => {
    arrange(orderItems, 'order', []);
    updateArrows();
});

form?.addEventListener('submit', event => {
    event.preventDefault();
    const previous = preferences;
    preferences = {
        widgets: new FormData(form).getAll('widgets'),
        order: [...form.querySelectorAll('[data-order]')].map(item => item.dataset.order),
        fold: form.elements.fold.checked
    };
    customize.close();
    applyPreferences(previous);
    try {
        localStorage.setItem(storageKey, JSON.stringify(preferences));
    } catch {
        Toast.fire({ icon: 'error', title: dashboard.dataset.storageError });
    }
});

// Let users follow several budgets before reloading the server-rendered figures.
let changed = false;
function refreshWhenReady() {
    if (changed && !choose?.open && !document.querySelector('[data-follow-budget]:disabled'))
        window.location.reload();
}
document.addEventListener('budget-follow-changed', () => {
    changed = true;
});
document.addEventListener('budget-follow-finished', refreshWhenReady);
choose?.addEventListener('close', refreshWhenReady);
