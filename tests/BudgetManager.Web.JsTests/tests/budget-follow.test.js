import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { loadScript } from './test-utils.js';

beforeEach(async () => {
    const button = id => `<button data-follow-budget="${id}" data-follow-url="/follow/${id}"
        aria-pressed="false" data-follow-label="Follow" data-unfollow-label="Unfollow"
        data-follow-error="Failed"><i class="fa-regular fa-star"></i></button>`;
    document.body.innerHTML = '<input name="__RequestVerificationToken" value="token">'
        + button('one') + button('one') + button('two');
    vi.stubGlobal('axios', { post: vi.fn() });
    vi.stubGlobal('Toast', { fire: vi.fn() });
    await loadScript('budget-follow.js');
});

afterEach(() => vi.unstubAllGlobals());

it('synchronizes both stars only after a successful save', async () => {
    const [menu, title, other] = document.querySelectorAll('button');
    axios.post.mockResolvedValue({ data: { success: true } });
    menu.click();
    title.click();
    expect(axios.post).toHaveBeenCalledOnce();
    expect(axios.post.mock.calls[0][0]).toBe('/follow/one');
    expect(axios.post.mock.calls[0][1].get('isFollowed')).toBe('true');
    expect(axios.post.mock.calls[0][2].headers['XSRF-TOKEN']).toBe('token');
    expect(title.disabled).toBe(true);
    await vi.waitFor(() => expect(title.disabled).toBe(false));
    expect(title.title).toBe('Unfollow');
    expect(menu.querySelector('.fa-solid')).not.toBeNull();
    expect(other.getAttribute('aria-pressed')).toBe('false');
    title.click();
    await vi.waitFor(() => expect(menu.title).toBe('Follow'));
    expect(menu.getAttribute('aria-pressed')).toBe('false');
});

it.each(['network', 'denied'])('preserves the previous state on %s failure', async failure => {
    if (failure === 'network') axios.post.mockRejectedValue(new Error());
    else axios.post.mockResolvedValue({ data: { success: false } });
    const button = document.querySelector('button');
    button.click();
    await vi.waitFor(() => expect(Toast.fire).toHaveBeenCalledWith({ icon: 'error', title: 'Failed' }));
    expect(button.disabled).toBe(false);
    expect(button.getAttribute('aria-pressed')).toBe('false');
});

it('shows save failures inside the dialog and always dispatches completion', async () => {
    document.body.innerHTML = '<input name="__RequestVerificationToken" value="token">'
        + '<dialog><div role="alert" hidden></div><button data-follow-budget="one" data-follow-url="/follow/one" '
        + 'data-follow-label="Follow" data-unfollow-label="Unfollow" data-follow-error="Failed" '
        + 'aria-pressed="false"><i class="fa-regular"></i></button></dialog>';
    vi.stubGlobal('axios', { post: vi.fn().mockResolvedValue({ data: { success: false } }) });
    const finished = vi.fn();
    document.addEventListener('budget-follow-finished', finished);
    await loadScript('budget-follow.js');

    document.querySelector('button').click();
    await vi.waitFor(() => expect(document.querySelector('[role=alert]').hidden).toBe(false));
    expect(document.querySelector('[role=alert]').textContent).toBe('Failed');
    expect(Toast.fire).not.toHaveBeenCalled();
    expect(finished).toHaveBeenCalledOnce();
});

it('reports a missing verification token through the global toast', async () => {
    document.querySelector('input').remove();
    const button = document.querySelector('button');
    button.dataset.followBudget = 'two';
    await loadScript('budget-follow.js');

    button.click();
    await vi.waitFor(() => expect(Toast.fire).toHaveBeenCalledWith({ icon: 'error', title: 'Failed' }));
    expect(button.disabled).toBe(false);
});
