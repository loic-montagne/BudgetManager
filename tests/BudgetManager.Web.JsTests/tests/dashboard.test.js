import { beforeEach, afterEach, expect, it, vi } from 'vitest';
import { loadScript } from './test-utils.js';

const get = selector => document.querySelector(selector);
const ids = () => [...document.querySelectorAll('[data-scenario]')].map(card => card.dataset.scenario);
const order = () => [...document.querySelectorAll('[data-order]')].map(item => item.dataset.order);
const open = () => get('[data-open=customize]').click();
const submit = async () => {
    get('[type=submit]').click();
    await Promise.resolve();
};

beforeEach(() => {
    const card = id => `<article data-scenario="${id}"><header class="scenario-head">
        <button class="scenario-toggle" aria-expanded="true"><i class="dash-chevron"></i></button></header>
        <dl class="dash-totals"><dd>Totals</dd></dl>
        <div class="scenario-body"><div data-widget="Spending"></div><div data-widget="Savings" hidden></div></div></article>`;
    const item = (id, index) => `<li data-order="${id}" data-default-order="${index}">
        <details><summary><span data-count></span><span data-state data-opened="Open" data-closed="Closed"></span></summary>
        <input type="checkbox" name="widgets" value="Spending" data-flag="1" data-default="true" checked>
        <input type="checkbox" name="widgets" value="Savings" data-flag="16" data-default="false">
        <input type="checkbox" name="fold"></details>
        <button type="button" data-move="-1"></button>
        <button type="button" data-move="1"></button></li>`;
    document.body.innerHTML = `<div data-dashboard>
        <button data-open="customize"></button><div>${card('A')}${card('B')}</div>
        <dialog id="customize"><form id="preferences" action="/save" data-error="Error" data-conflict="Reload">
        <input type="hidden" name="__RequestVerificationToken" value="token">
        <ol>${item('A', 0)}${item('B', 1)}</ol>
        <p role="alert" tabindex="-1" hidden></p>
        <button type="reset"></button><button type="submit"></button>
        <button type="button" data-dismiss></button></form></dialog></div>`;
    const dialog = get('dialog');
    dialog.showModal = vi.fn(() => dialog.open = true);
    dialog.close = vi.fn(() => dialog.open = false);
    vi.stubGlobal('axios', { post: vi.fn().mockResolvedValue({ data: { A: 'first', B: 'second' } }) });
});

afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
});

it('preserves server disclosure and keeps manual changes temporary when saving other settings', async () => {
    get('[data-order=B] [name=fold]').defaultChecked = true;
    const card = get('[data-scenario=B]');
    const toggle = card.querySelector('.scenario-toggle');
    toggle.setAttribute('aria-expanded', 'false');
    card.querySelector('.scenario-body').hidden = true;
    await loadScript('dashboard.js');

    expect(card.querySelector('.scenario-body').hidden).toBe(true);
    toggle.click();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(card.querySelector('.scenario-body').hidden).toBe(false);
    expect(axios.post).not.toHaveBeenCalled();
    open();
    expect(get('[data-order=B] [data-state]').textContent).toBe('Closed');
    get('[value=Spending]').click();
    await submit();
    expect(axios.post.mock.calls[0][1][1].isCollapsed).toBe(true);
    expect(card.querySelector('.scenario-body').hidden).toBe(false);
    toggle.click();
    expect(card.querySelector('.scenario-body').hidden).toBe(true);
    expect(card.querySelector('.dash-totals').hidden).toBe(false);
    expect(axios.post).toHaveBeenCalledOnce();
});

it('saves per-card selections and order, then resets only on confirmation using the latest versions', async () => {
    await loadScript('dashboard.js');
    open();
    get('[value=Savings]').click();
    get('[name=fold]').click();
    expect(get('[data-count]').textContent).toBe('2/2');
    expect(get('[data-state]').textContent).toBe('Closed');
    get('[data-order=B] [value=Spending]').click();
    get('[data-move="1"]').click();
    await submit();
    expect(axios.post).toHaveBeenCalledWith(get('form').action, [
        { budgetId: 'B', visibleWidgets: 0, isCollapsed: false, rowVersion: null },
        { budgetId: 'A', visibleWidgets: 17, isCollapsed: true, rowVersion: null }
    ], { headers: { 'XSRF-TOKEN': 'token' } });
    expect(ids()).toEqual(['B', 'A']);
    expect(get('[data-scenario=B] [data-widget=Spending]').hidden).toBe(true);
    expect(get('[data-scenario=A] [data-widget=Savings]').hidden).toBe(false);
    expect(get('[data-scenario=A] .scenario-body').hidden).toBe(true);
    expect(get('[data-scenario=B] .scenario-body').hidden).toBe(false);
    open();
    get('[type=reset]').click();
    expect(order()).toEqual(['A', 'B']);
    get('[data-dismiss]').click();
    open();
    expect(order()).toEqual(['B', 'A']);
    expect(get('[data-order=A] [name=fold]').checked).toBe(true);
    expect(axios.post).toHaveBeenCalledOnce();
    get('[type=reset]').click();
    await submit();
    expect(axios.post.mock.calls[1][1]).toEqual([
        { budgetId: 'A', visibleWidgets: 1, isCollapsed: false, rowVersion: 'first' },
        { budgetId: 'B', visibleWidgets: 1, isCollapsed: false, rowVersion: 'second' }
    ]);
    expect(ids()).toEqual(['A', 'B']);
    expect([...document.querySelectorAll('.scenario-body')].every(body => !body.hidden)).toBe(true);
    expect(get('[data-widget=Savings]').hidden).toBe(true);
});

it.each([[409, 'Reload'], [500, 'Error']])('keeps edits on failure %i and prevents duplicate saves', async (status, message) => {
    await loadScript('dashboard.js');
    axios.post.mockRejectedValueOnce({ response: { status } });
    open();
    get('[data-move="1"]').click();
    get('[value=Savings]').click();
    get('[type=submit]').click();
    const cancel = new Event('cancel', { cancelable: true });
    get('dialog').dispatchEvent(cancel);
    expect(cancel.defaultPrevented).toBe(true);
    await submit();
    expect(axios.post).toHaveBeenCalledOnce();
    expect(get('dialog').close).not.toHaveBeenCalled();
    expect(get('[role=alert]').textContent).toBe(message);
    expect(get('[role=alert]').hidden).toBe(false);
    expect(document.activeElement).toBe(get('[role=alert]'));
    expect(get('[value=Savings]').checked).toBe(true);
    expect(get('[data-widget=Savings]').hidden).toBe(true);
    expect(ids()).toEqual(['A', 'B']);
    await submit();
    expect(get('dialog').close).toHaveBeenCalledOnce();
    expect(ids()).toEqual(['B', 'A']);
});

it('assigns stable colors beyond the predefined palette and reloads after following closes', async () => {
    const categoryMarkup = Array.from({ length: 9 }, (_, index) => `<span data-category="${index}"></span>`).join('');
    get('[data-dashboard]').insertAdjacentHTML('beforeend', categoryMarkup + '<span data-category="0"></span>'
        + '<dialog id="choose"></dialog><button data-follow-budget disabled></button>');
    const reload = vi.fn();
    vi.stubGlobal('location', { reload });
    await loadScript('dashboard.js');

    const slices = [...document.querySelectorAll('[data-category]')].map(item => item.style.getPropertyValue('--slice'));
    expect(slices[0]).toBe('#22b88e');
    expect(slices[8]).toMatch(/^hsl\(/);
    expect(slices[9]).toBe(slices[0]);
    document.dispatchEvent(new Event('budget-follow-finished'));
    expect(reload).not.toHaveBeenCalled();
    document.dispatchEvent(new Event('budget-follow-changed'));
    get('#choose').dispatchEvent(new Event('close'));
    expect(reload).not.toHaveBeenCalled();
    document.querySelector('[data-follow-budget]').disabled = false;
    document.dispatchEvent(new Event('budget-follow-finished'));
    expect(reload).toHaveBeenCalled();
});

it('opens the budget chooser and moves a budget in both directions', async () => {
    get('[data-dashboard]').insertAdjacentHTML('beforeend', '<dialog id="choose"></dialog><button data-open="choose"></button>');
    get('#preferences ol').insertAdjacentHTML('beforeend', `<li data-order="C"><button type="button" data-move="-1"></button>
        <button type="button" data-move="1"></button></li>`);
    get('#choose').showModal = vi.fn();
    await loadScript('dashboard.js');

    get('[data-open="choose"]').click();
    expect(get('#choose').showModal).toHaveBeenCalledOnce();
    get('li[data-order="B"] [data-move="-1"]').click();
    expect(order()).toEqual(['B', 'A', 'C']);
    get('li[data-order="B"] [data-move="1"]').click();
    expect(order()).toEqual(['A', 'B', 'C']);
    const enabledMove = get('li[data-order="A"] [data-move="1"]');
    enabledMove.disabled = false;
    enabledMove.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    expect(order()).toEqual(['B', 'A', 'C']);
});
