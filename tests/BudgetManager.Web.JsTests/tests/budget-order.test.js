import { afterEach, describe, expect, it, vi } from 'vitest';
import { loadScript } from './test-utils.js';

describe('budget-order.js', () => {
    afterEach(() => vi.unstubAllGlobals());

    function installMarkup() {
        document.body.innerHTML = `
            <div class="main-content">
            <form class="js-budget-action-form"><input name="__RequestVerificationToken" value="token"></form>
            <div id="order-status" class="visually-hidden"></div>
            <ol data-reorder-list="order-status" data-reorder-url="/reorder"
                data-reorder-field="TransactionIds" data-reorder-saved="Saved" data-reorder-error="Failed">
                <li data-reorder-item="first"><button data-reorder-handle>First</button></li>
                <li data-reorder-item="second"><button data-reorder-handle>Second</button></li>
            </ol></div>`;
        const list = document.querySelector('ol');
        list.getBoundingClientRect = () => ({ left: 0, right: 200, top: 0, bottom: 200 });
        [...list.children].forEach((item, index) => {
            item.getBoundingClientRect = () => {
                const top = [...list.children].indexOf(item) * 50;
                return { left: 0, right: 100, top, bottom: top + 50, width: 100, height: 50 };
            };
            Object.defineProperties(item, {
                offsetLeft: { value: 0 },
                offsetTop: { value: index * 50 },
                offsetWidth: { value: 100 },
                offsetHeight: { value: 50 }
            });
        });
        list.setPointerCapture = vi.fn();
        list.releasePointerCapture = vi.fn();
        list.hasPointerCapture = vi.fn(() => true);
        document.elementFromPoint = vi.fn(() => list);
        for (const item of list.children) item.scrollIntoView = vi.fn();
        for (const handle of list.querySelectorAll('[data-reorder-handle]')) handle.scrollIntoView = vi.fn();
        globalThis.matchMedia = window.matchMedia = vi.fn(() => ({ matches: true }));
        globalThis.animationFrames = [];
        globalThis.requestAnimationFrame = window.requestAnimationFrame = vi.fn(callback => {
            animationFrames.push(callback);
            return animationFrames.length;
        });
        globalThis.cancelAnimationFrame = window.cancelAnimationFrame = vi.fn();
        return list;
    }

    it('cancels a pointer reorder with Escape without sending a request', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const firstHandle = list.querySelector('[data-reorder-handle]');
        firstHandle.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, isPrimary: true, button: 0, pointerId: 1, clientX: 10, clientY: 10 }));
        firstHandle.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, isPrimary: true, pointerId: 1, clientX: 10, clientY: 20 }));
        list.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'Escape' }));
        expect(axios.post).not.toHaveBeenCalled();
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
    });

    it('restores keyboard order and handle state after a rejected request', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn().mockRejectedValue(new Error('offline')) };
        await loadScript('budget-order.js');
        const firstHandle = list.querySelector('[data-reorder-handle]');
        firstHandle.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' }));
        await vi.waitFor(() => expect(axios.post).toHaveBeenCalledOnce());
        await vi.waitFor(() => expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']));
        expect(firstHandle.hasAttribute('aria-disabled')).toBe(false);
        expect(document.querySelector('#order-status').textContent).toBe('Failed');
    });

    it('saves a keyboard move and announces the successful order', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn().mockResolvedValue({ data: { success: true } }) };
        await loadScript('budget-order.js');
        const firstHandle = list.querySelector('[data-reorder-handle]');

        firstHandle.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' }));

        await vi.waitFor(() => expect(axios.post).toHaveBeenCalledOnce());
        await vi.waitFor(() => expect(document.querySelector('#order-status').textContent).toBe('Saved'));
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['second', 'first']);
        expect(axios.post.mock.calls[0][1].getAll('TransactionIds')).toEqual(['second', 'first']);
    });

    it('restores a drag preview when the pointer is cancelled', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const firstHandle = list.querySelector('[data-reorder-handle]');
        const pointerEvent = (type, x, y) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary: true, button: 0, pointerId: 5, clientX: x, clientY: y });
            firstHandle.dispatchEvent(event);
        };

        pointerEvent('pointerdown', 10, 10);
        pointerEvent('pointermove', 10, 20);
        list.dispatchEvent(Object.assign(new Event('pointercancel'), { pointerId: 5 }));

        expect(axios.post).not.toHaveBeenCalled();
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
        expect(list.classList.contains('budget-reorder-active')).toBe(false);
    });

    it('saves a pointer drop when the server accepts the new order', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn().mockResolvedValue({ data: { success: true } }) };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const sendPointer = (target, type, y) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary: true, button: 0, pointerId: 7, clientX: 10, clientY: y });
            target.dispatchEvent(event);
        };

        sendPointer(handle, 'pointerdown', 10);
        sendPointer(handle, 'pointermove', 60);
        sendPointer(list, 'pointerup', 60);

        await vi.waitFor(() => expect(axios.post).toHaveBeenCalledOnce());
        await vi.waitFor(() => expect(document.querySelector('#order-status').textContent).toBe('Saved'));
        expect(list.classList.contains('budget-reorder-active')).toBe(false);
        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
    });

    it('restores a keyboard move when the server rejects the submitted order', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn().mockResolvedValue({ data: { success: false } }) };
        await loadScript('budget-order.js');
        const firstHandle = list.querySelector('[data-reorder-handle]');

        firstHandle.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' }));

        await vi.waitFor(() => expect(axios.post).toHaveBeenCalledOnce());
        await vi.waitFor(() => expect(document.querySelector('#order-status').textContent).toBe('Failed'));
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(firstHandle.hasAttribute('aria-disabled')).toBe(false);
    });

    it('announces the keyboard help without changing order when the handle is clicked', async () => {
        const list = installMarkup();
        list.querySelector('[data-reorder-handle]').setAttribute('aria-describedby', 'move-help');
        const help = document.createElement('span');
        help.id = 'move-help';
        help.textContent = 'Use arrows to reorder';
        document.body.append(help);
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');

        list.querySelector('[data-reorder-handle]').dispatchEvent(
            new MouseEvent('click', { bubbles: true, detail: 0 })
        );

        expect(document.querySelector('#order-status').textContent).toBe('Use arrows to reorder');
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('does not announce help for a pointer click', async () => {
        const list = installMarkup();
        list.querySelector('[data-reorder-handle]').setAttribute('aria-describedby', 'move-help');
        const help = document.createElement('span');
        help.id = 'move-help';
        help.textContent = 'Use arrows to reorder';
        document.body.append(help);
        await loadScript('budget-order.js');

        list.querySelector('[data-reorder-handle]').dispatchEvent(
            new MouseEvent('click', { bubbles: true, detail: 1 })
        );

        expect(document.querySelector('#order-status').textContent).toBe('');
    });

    it('returns a drag preview to its original position when dropped outside the list', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        document.elementFromPoint.mockReturnValue(document.body);
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const send = (target, type, y) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary: true, button: 0, pointerId: 9, clientX: 10, clientY: y });
            target.dispatchEvent(event);
        };

        send(handle, 'pointerdown', 10);
        send(handle, 'pointermove', 60);
        send(list, 'pointerup', 250);

        expect(axios.post).not.toHaveBeenCalled();
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
        expect(list.classList.contains('budget-reorder-active')).toBe(false);
    });

    it('moves an item up with the left arrow and ignores unrelated keys', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn().mockResolvedValue({ data: { success: true } }) };
        await loadScript('budget-order.js');
        const secondHandle = list.lastElementChild.querySelector('[data-reorder-handle]');
        const unrelated = new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key: 'Enter' });
        secondHandle.dispatchEvent(unrelated);
        expect(unrelated.defaultPrevented).toBe(false);
        expect(axios.post).not.toHaveBeenCalled();

        secondHandle.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowLeft' }));

        await vi.waitFor(() => expect(axios.post).toHaveBeenCalledOnce());
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['second', 'first']);
    });

    it('animates items that move when reduced motion is disabled', async () => {
        const list = installMarkup();
        window.matchMedia.mockReturnValue({ matches: false });
        globalThis.axios = { post: vi.fn().mockResolvedValue({ data: { success: true } }) };
        const firstItem = list.firstElementChild;
        const secondHandle = list.lastElementChild.querySelector('[data-reorder-handle]');
        const firstAnimation = { cancel: vi.fn() };
        firstItem.animate = vi.fn(() => firstAnimation);
        await loadScript('budget-order.js');

        secondHandle.dispatchEvent(
            new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowUp' })
        );

        expect(firstItem.animate).toHaveBeenCalledWith(
            [{ transform: 'translate(0px, -50px)' }, { transform: 'none' }],
            { duration: 160, easing: 'ease-out' }
        );
        await vi.waitFor(() => expect(document.querySelector('#order-status').textContent).toBe('Saved'));

        secondHandle.dispatchEvent(
            new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' })
        );
        expect(firstAnimation.cancel).toHaveBeenCalledOnce();
    });

    it('does not start an animation when the other item keeps the same position', async () => {
        const list = installMarkup();
        window.matchMedia.mockReturnValue({ matches: false });
        globalThis.axios = { post: vi.fn().mockResolvedValue({ data: { success: true } }) };
        const firstItem = list.firstElementChild;
        firstItem.getBoundingClientRect = () => ({ left: 0, top: 0, width: 100, height: 50 });
        firstItem.animate = vi.fn();
        await loadScript('budget-order.js');

        list.lastElementChild.querySelector('[data-reorder-handle]').dispatchEvent(
            new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowUp' })
        );

        expect(firstItem.animate).not.toHaveBeenCalled();
    });

    it('scrolls the content container while dragging near its lower edge', async () => {
        const list = installMarkup();
        const scrollContainer = list.closest('.main-content');
        scrollContainer.getBoundingClientRect = () => ({ left: 0, right: 200, top: 0, bottom: 100 });
        scrollContainer.scrollTop = 0;
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const move = (type, y) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary: true, button: 0, pointerId: 11, clientX: 10, clientY: y });
            handle.dispatchEvent(event);
        };

        move('pointerdown', 10);
        move('pointermove', 90);
        animationFrames[0]();

        expect(scrollContainer.scrollTop).toBe(12);
        expect(animationFrames).toHaveLength(2);

        scrollContainer.scrollTop = 12;
        move('pointermove', 10);
        animationFrames[1]();
        expect(scrollContainer.scrollTop).toBe(0);
    });

    it.each(['altKey', 'ctrlKey', 'metaKey'])('ignores keyboard reorders with %s held', async modifier => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const event = new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key: 'ArrowDown', [modifier]: true });

        handle.dispatchEvent(event);

        expect(event.defaultPrevented).toBe(false);
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('does not save keyboard moves beyond either end of the list', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const firstHandle = list.firstElementChild.querySelector('[data-reorder-handle]');
        const lastHandle = list.lastElementChild.querySelector('[data-reorder-handle]');
        const up = new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key: 'ArrowUp' });
        const down = new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key: 'ArrowDown' });

        firstHandle.dispatchEvent(up);
        lastHandle.dispatchEvent(down);

        expect(up.defaultPrevented).toBe(true);
        expect(down.defaultPrevented).toBe(true);
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('does not initialize lists without a reorder URL', async () => {
        const list = installMarkup();
        list.dataset.reorderUrl = '';
        await loadScript('budget-order.js');

        list.firstElementChild.querySelector('[data-reorder-handle]').dispatchEvent(
            new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' })
        );

        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
    });

    it('ignores a pointer from another pointer id and a non-primary pointer', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const pointer = (type, pointerId, isPrimary = true) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary, button: 0, pointerId, clientX: 10, clientY: 10 });
            handle.dispatchEvent(event);
        };

        pointer('pointerdown', 1, false);
        expect(list.setPointerCapture).not.toHaveBeenCalled();
        pointer('pointermove', 2);
        pointer('pointerup', 2);
        expect(axios.post).not.toHaveBeenCalled();
        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
    });

    it('does not release pointer capture on Escape when the list does not own it', async () => {
        const list = installMarkup();
        list.hasPointerCapture.mockReturnValue(false);
        globalThis.requestAnimationFrame = window.requestAnimationFrame = vi.fn(() => null);
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const down = new Event('pointerdown', { bubbles: true });
        Object.assign(down, { isPrimary: true, button: 0, pointerId: 14, clientX: 10, clientY: 10 });
        handle.dispatchEvent(down);
        const move = new Event('pointermove', { bubbles: true });
        Object.assign(move, { pointerId: 14, clientX: 10, clientY: 20 });
        handle.dispatchEvent(move);
        list.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'Escape' }));

        expect(list.releasePointerCapture).not.toHaveBeenCalled();
        expect(cancelAnimationFrame).not.toHaveBeenCalled();
        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
    });

    it('does nothing when a pointer movement stays below the drag threshold', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const pointer = (type, x, y) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary: true, button: 0, pointerId: 12, clientX: x, clientY: y });
            handle.dispatchEvent(event);
        };

        pointer('pointerdown', 10, 10);
        pointer('pointermove', 13, 13);
        list.dispatchEvent(Object.assign(new Event('pointercancel'), { pointerId: 12 }));

        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('does not auto-scroll away from the scroll container or inside its middle area', async () => {
        const list = installMarkup();
        const scrollContainer = list.closest('.main-content');
        scrollContainer.getBoundingClientRect = () => ({ left: 0, right: 200, top: 0, bottom: 100 });
        scrollContainer.scrollTop = 20;
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const move = (type, y) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary: true, button: 0, pointerId: 15, clientX: 10, clientY: y });
            handle.dispatchEvent(event);
        };

        move('pointerdown', 10);
        move('pointermove', 50);
        animationFrames[0]();
        expect(scrollContainer.scrollTop).toBe(20);
        move('pointermove', 150);
        animationFrames[1]();
        expect(scrollContainer.scrollTop).toBe(20);
    });

    it('keeps focus on the moved handle after a keyboard reorder', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn().mockResolvedValue({ data: { success: true } }) };
        await loadScript('budget-order.js');
        const handle = list.firstElementChild.querySelector('[data-reorder-handle]');
        handle.focus();

        handle.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' }));

        expect(document.activeElement).toBe(handle);
        expect(handle.closest('[data-reorder-item]').dataset.reorderItem).toBe('first');
    });

    it('leaves order unchanged when a pointer is dropped back in its original slot', async () => {
        const list = installMarkup();
        globalThis.axios = { post: vi.fn() };
        await loadScript('budget-order.js');
        const handle = list.querySelector('[data-reorder-handle]');
        const pointer = (type, y) => {
            const event = new Event(type, { bubbles: true });
            Object.assign(event, { isPrimary: true, button: 0, pointerId: 13, clientX: 10, clientY: y });
            handle.dispatchEvent(event);
        };

        pointer('pointerdown', 10);
        pointer('pointermove', 20);
        list.dispatchEvent(Object.assign(new Event('pointerup'), { pointerId: 13, clientX: 10, clientY: 20 }));

        expect(axios.post).not.toHaveBeenCalled();
        expect([...list.children].map(item => item.dataset.reorderItem)).toEqual(['first', 'second']);
        expect(document.querySelector('.budget-reorder-preview')).toBeNull();
    });
});
