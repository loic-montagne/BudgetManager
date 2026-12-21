for (const list of document.querySelectorAll('[data-reorder-list][data-reorder-url]')) {
    if (list.dataset.reorderUrl) initializeOrder(list);
}

function initializeOrder(list) {
    const status = document.getElementById(list.dataset.reorderList);
    const token = document.querySelector('.js-budget-action-form [name="__RequestVerificationToken"]').value;
    const scrollContainer = list.closest('.main-content');
    const handles = new Set([...list.querySelectorAll('[data-reorder-handle]')]
        .filter(handle => handle.closest('[data-reorder-list]') === list));
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const animations = new WeakMap();
    let saving = false;
    let drag = null;

    function announce(message, show = false) {
        status.classList.toggle('visually-hidden', !show);
        status.textContent = message;
    }

    function moveItem(item, before) {
        const focused = document.activeElement;
        list.insertBefore(item, before);
        if (item.contains(focused)) focused.focus({ preventScroll: true });
    }

    function placeItem(item, target) {
        const items = [...list.children];
        const before = items.indexOf(item) < items.indexOf(target)
            ? target.nextElementSibling : target;
        const siblings = reducedMotion.matches ? [] : items.filter(sibling => sibling !== item);
        const positions = siblings.map(sibling => sibling.getBoundingClientRect());
        moveItem(item, before);

        siblings.forEach((sibling, index) => {
            animations.get(sibling)?.cancel();
            const current = sibling.getBoundingClientRect();
            const x = positions[index].left - current.left;
            const y = positions[index].top - current.top;
            if (x || y) {
                animations.set(sibling, sibling.animate(
                    [{ transform: `translate(${x}px, ${y}px)` }, { transform: 'none' }],
                    { duration: 160, easing: 'ease-out' }
                ));
            }
        });
    }

    async function saveOrder(item, previousOrder, previousNext) {
        if (previousOrder[[...list.children].indexOf(item)] === item) return;

        saving = true;
        handles.forEach(handle => handle.setAttribute('aria-disabled', 'true'));
        announce('');

        const form = new URLSearchParams();
        const field = list.dataset.reorderField;
        previousOrder.forEach(item => form.append('Expected' + field, item.dataset.reorderItem));
        [...list.children].forEach(item => form.append(field, item.dataset.reorderItem));

        try {
            const response = await axios.post(list.dataset.reorderUrl, form, {
                headers: { 'XSRF-TOKEN': token }
            });
            if (response.data.success === true) {
                announce(list.dataset.reorderSaved);
                return;
            }
        } catch {
            // A failed request and a rejected order both restore the previous layout.
        } finally {
            saving = false;
            handles.forEach(handle => handle.removeAttribute('aria-disabled'));
        }

        moveItem(item, previousNext);
        announce(list.dataset.reorderError, true);
    }

    function isOverList() {
        const bounds = list.getBoundingClientRect();
        return drag.x >= bounds.left && drag.x < bounds.right && drag.y >= bounds.top && drag.y < bounds.bottom &&
            list.contains(document.elementFromPoint(drag.x, drag.y));
    }

    function previewOrder() {
        if (!isOverList()) return;

        const bounds = list.getBoundingClientRect();
        const x = drag.x - bounds.left;
        const y = drag.y - bounds.top;
        if (drag.lastSlot?.contains(x, y)) return;
        drag.lastSlot = null;
        // Use the layout slots so that items sliding into place cannot change the hit target.
        const target = [...list.children].find(item =>
            x >= item.offsetLeft && x < item.offsetLeft + item.offsetWidth &&
            y >= item.offsetTop && y < item.offsetTop + item.offsetHeight);
        if (!target || target === drag.item) return;

        const { offsetLeft, offsetTop, offsetWidth, offsetHeight } = target;
        drag.lastSlot = {
            contains: (pointerX, pointerY) =>
                pointerX >= offsetLeft && pointerX < offsetLeft + offsetWidth &&
                pointerY >= offsetTop && pointerY < offsetTop + offsetHeight
        };
        placeItem(drag.item, target);
    }

    function movePreview() {
        drag.preview.style.transform = `translate3d(${drag.x - drag.offsetX}px, ${drag.y - drag.offsetY}px, 0)`;
    }

    function scrollDuringDrag() {
        const bounds = scrollContainer?.getBoundingClientRect();
        if (bounds && drag.x >= bounds.left && drag.x <= bounds.right &&
            drag.y >= bounds.top && drag.y <= bounds.bottom) {
            const scrollEdge = 48;
            const previousScroll = scrollContainer.scrollTop;
            if (drag.y < bounds.top + scrollEdge) scrollContainer.scrollTop -= 12;
            else if (drag.y > bounds.bottom - scrollEdge) scrollContainer.scrollTop += 12;
            if (scrollContainer.scrollTop !== previousScroll) previewOrder();
        }
        drag.frame = requestAnimationFrame(scrollDuringDrag);
    }

    list.addEventListener('pointerdown', event => {
        const handle = event.target.closest('[data-reorder-handle]');
        if (!handles.has(handle) || saving || drag || !event.isPrimary || event.button !== 0) return;

        const item = handle.closest('[data-reorder-item]');
        list.setPointerCapture(event.pointerId);
        drag = {
            item, pointerId: event.pointerId, x: event.clientX, y: event.clientY,
            previousOrder: [...list.children], previousNext: item.nextElementSibling, preview: null, frame: null
        };
    });

    list.addEventListener('pointermove', event => {
        if (drag?.pointerId !== event.pointerId) return;
        if (!drag.preview) {
            if (Math.hypot(event.clientX - drag.x, event.clientY - drag.y) < 5) return;
            const bounds = drag.item.getBoundingClientRect();
            const preview = drag.item.cloneNode(true);
            preview.classList.add('budget-reorder-preview');
            for (const element of [preview, ...preview.querySelectorAll('[id], [data-transaction-id]')]) {
                element.removeAttribute('id');
                element.removeAttribute('data-category-id');
                element.removeAttribute('data-transaction-id');
            }
            preview.inert = true;
            preview.setAttribute('aria-hidden', 'true');
            preview.style.width = `${bounds.width}px`;
            document.body.append(preview);
            drag.preview = preview;
            drag.offsetX = drag.x - bounds.left;
            drag.offsetY = drag.y - bounds.top;
            drag.item.classList.add('budget-reorder-placeholder');
            list.classList.add('budget-reorder-active');
            drag.frame = requestAnimationFrame(scrollDuringDrag);
        }
        drag.x = event.clientX;
        drag.y = event.clientY;
        movePreview();
        previewOrder();
    });

    function finishDrag(event) {
        if (drag?.pointerId !== event.pointerId) return;
        const { item, previousOrder, previousNext, frame, preview } = drag;
        let drop = false;
        if (event.type === 'pointerup' && preview) {
            if (drag.x !== event.clientX || drag.y !== event.clientY) {
                drag.x = event.clientX;
                drag.y = event.clientY;
                previewOrder();
            }
            drop = isOverList();
        }
        drag = null;
        if (!preview) return;

        if (frame !== null) cancelAnimationFrame(frame);
        list.classList.remove('budget-reorder-active');
        item.classList.remove('budget-reorder-placeholder');
        preview.remove();
        if (drop) void saveOrder(item, previousOrder, previousNext);
        else moveItem(item, previousNext);
    }

    list.addEventListener('pointerup', finishDrag);
    list.addEventListener('pointercancel', finishDrag);
    list.addEventListener('lostpointercapture', finishDrag);

    list.addEventListener('keydown', event => {
        if (drag && event.key === 'Escape') {
            event.preventDefault();
            const { pointerId } = drag;
            finishDrag({ pointerId, type: 'pointercancel' });
            if (list.hasPointerCapture(pointerId)) list.releasePointerCapture(pointerId);
            return;
        }

        const handle = event.target.closest('[data-reorder-handle]');
        if (!handles.has(handle) || saving || drag || event.altKey || event.ctrlKey || event.metaKey) return;

        const item = handle.closest('[data-reorder-item]');
        let target;
        switch (event.key) {
            case 'ArrowUp':
            case 'ArrowLeft':
                target = item.previousElementSibling;
                break;
            case 'ArrowDown':
            case 'ArrowRight':
                target = item.nextElementSibling;
                break;
            default:
                return;
        }

        event.preventDefault();
        if (target) {
            const previousOrder = [...list.children];
            const previousNext = item.nextElementSibling;
            placeItem(item, target);
            void saveOrder(item, previousOrder, previousNext);
            item.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        }
    });

    list.addEventListener('click', event => {
        const handle = event.target.closest('[data-reorder-handle]');
        if (event.detail !== 0 || saving || !handles.has(handle)) return;

        const help = document.getElementById(handle.getAttribute('aria-describedby'));
        announce(help.textContent);
    });
}
