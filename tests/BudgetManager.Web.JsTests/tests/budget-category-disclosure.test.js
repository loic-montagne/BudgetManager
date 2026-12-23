import { afterEach, expect, it, vi } from 'vitest';
import { loadScript } from './test-utils.js';

afterEach(() => vi.unstubAllGlobals());

it('keeps category disclosure state and accessible labels in sync', async () => {
    document.body.innerHTML = `<details class="budget-category">
        <summary class="budget-category-header"><span>Food</span></summary>
        <div class="budget-category-body">Items</div>
    </details>`;
    const category = document.querySelector('.budget-category');
    const header = category.querySelector('.budget-category-header');
    const body = category.querySelector('.budget-category-body');
    vi.stubGlobal('matchMedia', () => ({ matches: true }));
    await loadScript('budget-category-disclosure.js');

    expect(header.getAttribute('aria-expanded')).toBe('false');
    header.click();
    expect(category.open).toBe(true);
    expect(header.getAttribute('aria-expanded')).toBe('true');
    expect(body.style.height).toBe('');
    header.click();
    expect(category.open).toBe(false);
    expect(header.getAttribute('aria-expanded')).toBe('false');
});

it('supports multiple categories independently', async () => {
    document.body.innerHTML = Array.from({ length: 2 }, (_, index) => `<details class="budget-category" ${index ? 'open' : ''}>
        <summary class="budget-category-header">Category ${index}</summary><div class="budget-category-body"></div>
    </details>`).join('');
    await loadScript('budget-category-disclosure.js');

    const [closed, open] = document.querySelectorAll('.budget-category');
    expect(closed.querySelector('summary').getAttribute('aria-expanded')).toBe('false');
    expect(open.querySelector('summary').getAttribute('aria-expanded')).toBe('true');
    closed.querySelector('summary').click();
    expect(closed.open).toBe(true);
    expect(open.open).toBe(true);
});
