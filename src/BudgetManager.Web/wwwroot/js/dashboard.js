import { installAnimatedDisclosure } from './card-disclosure.js';

const dashboard = document.querySelector('[data-dashboard]');
const scenarios = [...dashboard.querySelectorAll('[data-scenario]')];
let orderItems = [...dashboard.querySelectorAll('[data-order]')];
const form = dashboard.querySelector('#preferences');
const choose = dashboard.querySelector('#choose');
const customize = dashboard.querySelector('#customize');
const chooseModal = choose && bootstrap.Modal.getOrCreateInstance(choose);
const customizeModal = customize && bootstrap.Modal.getOrCreateInstance(customize);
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

function setScenarioExpanded(card, expanded) {
    const body = card.querySelector('.scenario-body');
    const button = card.querySelector('.scenario-toggle');
    button.setAttribute('aria-expanded', String(expanded));
    body.hidden = !expanded;
}

function updateSummary(item) {
    const state = item.querySelector('[data-state]');
    state.textContent = item.querySelector('[name=fold]').checked ? state.dataset.closed : state.dataset.opened;
    const widgets = item.querySelectorAll('[name=widgets]');
    item.querySelector('[data-count]').textContent = item.querySelectorAll('[name=widgets]:checked').length + '/' + widgets.length;
}

function applyPreferences(items, versions) {
    orderItems = items;
    items.forEach(item => {
        const card = scenarios.find(card => card.dataset.scenario === item.dataset.order);
        card.parentNode.append(card);
        item.dataset.version = versions[item.dataset.order];
        const fold = item.querySelector('[name=fold]');
        if (fold.checked !== fold.defaultChecked)
            scenarioDisclosures.get(card).setExpanded(!fold.checked);

        item.querySelectorAll('[name=widgets]').forEach(input => {
            const widget = card.querySelector('[data-widget="' + input.value + '"]');
            if (widget) widget.hidden = !input.checked;
        });
        item.querySelectorAll('input').forEach(input => input.defaultChecked = input.checked);
    });
}

function updateArrows() {
    orderItems.forEach(item => {
        item.querySelector('[data-move="-1"]').disabled = !item.previousElementSibling;
        item.querySelector('[data-move="1"]').disabled = !item.nextElementSibling;
    });
}

function prepareForm() {
    form.querySelector('[role=alert]').hidden = true;
    orderItems.forEach(item => {
        item.parentNode.append(item);
        item.querySelectorAll('input').forEach(input => input.checked = input.defaultChecked);
        updateSummary(item);
    });
    updateArrows();
}

scenarios.forEach(card => {
    const body = card.querySelector('.scenario-body');
    const button = card.querySelector('.scenario-toggle');
    scenarioDisclosures.set(card, installAnimatedDisclosure(button, body,
        () => button.getAttribute('aria-expanded') === 'true',
        expanded => setScenarioExpanded(card, expanded)));
});

form?.querySelectorAll('.dash-order details').forEach(details => {
    const summary = details.querySelector('summary');
    const content = details.querySelector('.dash-preferences-content');
    if (!content) return;
    installAnimatedDisclosure(summary, content,
        () => details.open,
        expanded => { details.open = expanded; });
});

dashboard.querySelectorAll('[data-open]').forEach(button => {
    button.addEventListener('click', () => {
        if (button.dataset.open === 'customize') prepareForm();
        (button.dataset.open === 'customize' ? customizeModal : chooseModal).show();
    });
});

dashboard.querySelectorAll('[data-dismiss]').forEach(button => {
    button.addEventListener('click', () => bootstrap.Modal.getInstance(button.closest('.modal')).hide());
});

// Keep Bootstrap modals outside the mobile content stacking context.
dashboard.querySelectorAll('.modal').forEach(modal => document.body.append(modal));

form?.querySelectorAll('[data-move]').forEach(button => {
    button.addEventListener('click', () => {
        const item = button.closest('li');
        if (button.dataset.move === '-1') item.previousElementSibling?.before(item);
        else item.nextElementSibling?.after(item);
        updateArrows();
        (button.disabled ? item.querySelector('button:enabled') : button)?.focus();
    });
});

form?.addEventListener('change', event => updateSummary(event.target.closest('[data-order]')));

form?.addEventListener('reset', event => {
    event.preventDefault();
    [...orderItems].sort((a, b) => a.dataset.defaultOrder - b.dataset.defaultOrder).forEach(item => {
        item.parentNode.append(item);
        item.querySelectorAll('input').forEach(input => input.checked = input.dataset.default === 'true');
        updateSummary(item);
    });
    updateArrows();
});

customize?.addEventListener('hide.bs.modal', event => {
    if (form.inert) event.preventDefault();
});

form?.addEventListener('submit', async event => {
    event.preventDefault();
    if (form.inert) return;

    const items = [...form.querySelectorAll('[data-order]')];
    const cards = items.map(item => ({
        budgetId: item.dataset.order,
        visibleWidgets: [...item.querySelectorAll('[name=widgets]:checked')]
            .reduce((flags, input) => flags | Number(input.dataset.flag), 0),
        isCollapsed: item.querySelector('[name=fold]').checked,
        rowVersion: item.dataset.version || null
    }));
    const alert = form.querySelector('[role=alert]');
    alert.hidden = true;
    form.inert = true;
    try {
        const token = form.querySelector('[name=__RequestVerificationToken]').value;
        const { data } = await axios.post(form.action, cards, { headers: { 'XSRF-TOKEN': token } });
        if (!cards.every(card => data[card.budgetId])) throw new Error('Missing dashboard versions.');
        applyPreferences(items, data);
        form.inert = false;
        customizeModal.hide();
    } catch (error) {
        alert.textContent = error.response?.status === 409 ? form.dataset.conflict : form.dataset.error;
        alert.hidden = false;
    } finally {
        form.inert = false;
        if (!alert.hidden) alert.focus();
    }
});

// Let users follow several budgets before reloading the server-rendered figures.
let changed = false;
function refreshWhenReady() {
    if (changed && !choose?.classList.contains('show') && !document.querySelector('[data-follow-budget]:disabled'))
        window.location.reload();
}
document.addEventListener('budget-follow-changed', () => {
    changed = true;
});
document.addEventListener('budget-follow-finished', refreshWhenReady);
choose?.addEventListener('hidden.bs.modal', refreshWhenReady);
