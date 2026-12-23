import { beforeEach, afterEach, expect, it, vi } from 'vitest';
import { loadScript } from './test-utils.js';

const key = 'dashboard.v1.reader';
const get = selector => document.querySelector(selector);
const ids = () => [...document.querySelectorAll('[data-scenario]')].map(card => card.dataset.scenario);
const order = () => [...document.querySelectorAll('[data-order]')].map(item => item.dataset.order);

beforeEach(() => {
    localStorage.clear();
    const card = id => `<article data-scenario="${id}"><header class="scenario-head">
        <button class="scenario-toggle" aria-expanded="true"><i class="dash-chevron"></i></button></header>
        <dl class="dash-totals"><dd>Totals</dd></dl>
        <div class="scenario-body"><div data-widget="Spending"></div><div data-widget="Savings"></div></div></article>`;
    const item = id => `<li data-order="${id}"><button type="button" data-move="-1"></button>
        <button type="button" data-move="1"></button></li>`;
    document.body.innerHTML = `<div data-dashboard="reader" data-storage-error="Error">
        <button data-open="customize"></button><div>${card('A')}${card('B')}</div>
        <dialog id="customize"><form id="preferences">
        <input type="checkbox" name="widgets" value="Spending" checked>
        <input type="checkbox" name="widgets" value="Savings">
        <input type="checkbox" name="fold"><ol>${item('A')}${item('B')}</ol>
        <button type="reset"></button><button type="submit"></button>
        <button type="button" data-dismiss></button></form></dialog></div>`;
    get('dialog').showModal = vi.fn();
    get('dialog').close = vi.fn();
});

afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    localStorage.clear();
});

it('ignores stale IDs, appends new budgets and folds each card independently', async () => {
    localStorage.setItem(key, JSON.stringify({ order: ['removed', 'B'], widgets: ['Savings'], fold: true }));
    await loadScript('dashboard.js');
    expect(ids()).toEqual(['B', 'A']);
    expect(get('[data-widget=Spending]').hidden).toBe(true);
    expect(get('[data-widget=Savings]').hidden).toBe(false);
    const card = get('[data-scenario=B]');
    const toggle = card.querySelector('.scenario-toggle');
    expect(card.querySelector('.scenario-body').hidden).toBe(true);
    toggle.click();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(card.querySelector('.dash-totals').hidden).toBe(false);
    expect(card.querySelector('.scenario-body').hidden).toBe(false);
    toggle.click();
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(card.querySelector('.dash-totals').hidden).toBe(false);
    expect(card.querySelector('.scenario-body').hidden).toBe(true);
    expect(get('[data-scenario=A] .scenario-body').hidden).toBe(true);
});

it('cancels unsaved changes and stores the selected widgets and order for this user only', async () => {
    localStorage.setItem('dashboard.v1.other', 'other');
    await loadScript('dashboard.js');
    get('[data-open]').click();
    get('[value=Savings]').click();
    get('[data-dismiss]').click();
    get('[data-open]').click();
    expect(get('[value=Savings]').checked).toBe(false);
    get('[value=Savings]').click();
    get('[data-move="1"]').click();
    get('[name=fold]').click();
    get('[type=submit]').click();
    expect(JSON.parse(localStorage.getItem(key))).toEqual({
        order: ['B','A'], widgets: ['Spending','Savings'], fold: true
    });
    expect(ids()).toEqual(['B', 'A']);
    expect([...document.querySelectorAll('.scenario-body')].every(body => body.hidden)).toBe(true);
    expect(localStorage.getItem('dashboard.v1.other')).toBe('other');
    get('[data-open]').click();
    get('[type=reset]').click();
    get('[type=submit]').click();
    expect(ids()).toEqual(['A', 'B']);
    expect([...document.querySelectorAll('.scenario-body')].every(body => !body.hidden)).toBe(true);
    expect(get('[data-widget=Savings]').hidden).toBe(true);
});

it('keeps the page usable with corrupt or unavailable storage', async () => {
    localStorage.setItem(key, '{');
    vi.stubGlobal('Toast', { fire: vi.fn() });
    await loadScript('dashboard.js');
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => { throw new Error(); });
    get('[data-open]').click();
    get('[type=submit]').click();
    expect(Toast.fire).toHaveBeenCalledWith({ icon: 'error', title: 'Error' });
    expect(get('[data-widget=Spending]').hidden).toBe(false);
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

it('keeps disclosure state when saving unchanged fold preferences', async () => {
    await loadScript('dashboard.js');

    get('[data-open="customize"]').click();
    get('[type="submit"]').click();

    expect([...document.querySelectorAll('.scenario-body')].every(body => !body.hidden)).toBe(true);
    expect([...document.querySelectorAll('.scenario-toggle')]
        .every(button => button.getAttribute('aria-expanded') === 'true')).toBe(true);
});
