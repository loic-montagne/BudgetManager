import { afterEach, expect, it, vi } from 'vitest';
import { installAnimatedDisclosure } from '../../../src/BudgetManager.Web/wwwroot/js/card-disclosure.js';

afterEach(() => vi.unstubAllGlobals());

it('updates state immediately when reduced motion is enabled', () => {
    document.body.innerHTML = '<button></button><div></div>';
    vi.stubGlobal('matchMedia', () => ({ matches: true }));
    const [trigger, content] = document.body.children;
    let expanded = false;
    const setExpanded = vi.fn(value => { expanded = value; });
    const disclosure = installAnimatedDisclosure(trigger, content, () => expanded, setExpanded);

    trigger.click();
    expect(setExpanded).toHaveBeenLastCalledWith(true);
    expect(content.style.height).toBe('');
    disclosure.setExpanded(false);
    expect(setExpanded).toHaveBeenLastCalledWith(false);
});

it('cancels the previous animation when a transition is reversed', () => {
    document.body.innerHTML = '<button></button><div></div>';
    const animations = [];
    document.querySelector('div').animate = vi.fn(() => {
        const animation = { cancel: vi.fn(), onfinish: undefined };
        animations.push(animation);
        return animation;
    });
    const [trigger, content] = document.body.children;
    let expanded = false;
    installAnimatedDisclosure(trigger, content, () => expanded, value => { expanded = value; });

    trigger.click();
    trigger.click();
    expect(animations).toHaveLength(2);
    expect(animations[0].cancel).toHaveBeenCalledOnce();
    animations[0].onfinish();
    expect(expanded).toBe(true);
    animations[1].onfinish();
    expect(expanded).toBe(false);
    expect(content.style.height).toBe('');
});

it('ignores requests for the current state and completes animated opening and closing', () => {
    document.body.innerHTML = '<button></button><div></div>';
    vi.stubGlobal('matchMedia', undefined);
    const [trigger, content] = document.body.children;
    content.getBoundingClientRect = () => ({ height: 72 });
    Object.defineProperty(content, 'scrollHeight', { value: 144 });
    const animations = [];
    content.animate = vi.fn((frames, options) => {
        const animation = { onfinish: undefined };
        animations.push({ animation, frames, options });
        return animation;
    });
    let expanded = false;
    const setExpanded = vi.fn(value => { expanded = value; });
    const disclosure = installAnimatedDisclosure(trigger, content, () => expanded, setExpanded);

    disclosure.setExpanded(false);
    expect(content.animate).not.toHaveBeenCalled();
    trigger.click();
    expect(expanded).toBe(true);
    expect(animations[0].frames).toEqual([
        { height: '0px', opacity: 0 },
        { height: '144px', opacity: 1 }
    ]);
    expect(animations[0].options).toEqual({ duration: 240, easing: 'ease', fill: 'both' });
    animations[0].animation.onfinish();
    expect(expanded).toBe(true);
    expect(content.style.height).toBe('');

    disclosure.setExpanded(true);
    expect(content.animate).toHaveBeenCalledOnce();
    disclosure.setExpanded(false);
    expect(animations[1].frames).toEqual([
        { height: '72px', opacity: 1 },
        { height: '0px', opacity: 0 }
    ]);
    animations[1].animation.onfinish();
    expect(expanded).toBe(false);
    expect(content.style.opacity).toBe('');
});

it('updates immediately when animation is unavailable', () => {
    document.body.innerHTML = '<button></button><div></div>';
    vi.stubGlobal('matchMedia', undefined);
    const [trigger, content] = document.body.children;
    let expanded = false;
    const setExpanded = vi.fn(value => { expanded = value; });
    const disclosure = installAnimatedDisclosure(trigger, content, () => expanded, setExpanded);

    trigger.click();
    expect(expanded).toBe(true);
    disclosure.setExpanded(false);
    expect(expanded).toBe(false);
    expect(setExpanded).toHaveBeenCalledTimes(3);
    expect(content.style.height).toBe('');
    expect(content.style.opacity).toBe('');
});
