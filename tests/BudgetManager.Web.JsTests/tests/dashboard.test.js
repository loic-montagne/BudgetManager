import { beforeEach, afterEach, expect, it, vi } from 'vitest';
import { loadScript } from './test-utils.js';

const key = 'dashboard.v1.reader';
const get = selector => document.querySelector(selector);
const ids = () => [...document.querySelectorAll('[data-scenario]')].map(card => card.dataset.scenario);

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
