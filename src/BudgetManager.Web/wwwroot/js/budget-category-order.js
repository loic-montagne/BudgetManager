const grid = document.querySelector('.budget-categories[data-reorder-url]');

if (grid) {
    initializeCategoryOrder(grid);
}

function initializeCategoryOrder(grid) {
    const status = document.getElementById('budget-category-order-status');
    const help = document.getElementById('budget-category-order-help');
    const token = document.querySelector('.js-budget-action-form [name="__RequestVerificationToken"]').value;
    const scrollContainer = grid.closest('.main-content');
    const handles = grid.querySelectorAll('.budget-category-handle');
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const animations = new WeakMap();
    let saving = false;
    let drag = null;

    function announce(message, show = false) {
        status.classList.toggle('visually-hidden', !show);
        status.textContent = message;
    }

    function moveCard(card, before) {
        const focused = document.activeElement;
        grid.insertBefore(card, before);
        if (card.contains(focused)) focused.focus({ preventScroll: true });
    }

    function placeCard(card, target) {
        const cards = [...grid.children];
        const before = cards.indexOf(card) < cards.indexOf(target)
            ? target.nextElementSibling : target;
        const siblings = reducedMotion.matches ? [] : cards.filter(item => item !== card);
        const positions = siblings.map(item => item.getBoundingClientRect());
        moveCard(card, before);

        siblings.forEach((item, index) => {
            animations.get(item)?.cancel();
            const current = item.getBoundingClientRect();
            const x = positions[index].left - current.left;
            const y = positions[index].top - current.top;
            if (x || y) {
                animations.set(item, item.animate(
                    [{ transform: `translate(${x}px, ${y}px)` }, { transform: 'none' }],
                    { duration: 160, easing: 'ease-out' }
                ));
            }
        });
    }

    async function saveOrder(card, previousOrder, previousNext) {
        if (previousOrder[[...grid.children].indexOf(card)] === card) return;

        saving = true;
        handles.forEach(handle => handle.setAttribute('aria-disabled', 'true'));
        announce('');

        const form = new URLSearchParams();
        previousOrder.forEach(item => form.append('expectedCategoriesIds', item.dataset.categoryId));
        [...grid.children].forEach(item => form.append('categoriesIds', item.dataset.categoryId));

        try {
            const response = await axios.post(grid.dataset.reorderUrl, form, {
                headers: { 'XSRF-TOKEN': token }
            });
            if (response.data.success === true) {
                announce(grid.dataset.reorderSaved);
                return;
            }
        } catch {
            // A failed request and a rejected order both restore the previous layout.
        } finally {
            saving = false;
            handles.forEach(handle => handle.removeAttribute('aria-disabled'));
        }

        moveCard(card, previousNext);
        announce(grid.dataset.reorderError, true);
    }

    function isOverGrid() {
        const bounds = grid.getBoundingClientRect();
        return drag.x >= bounds.left && drag.x < bounds.right && drag.y >= bounds.top && drag.y < bounds.bottom &&
            document.elementFromPoint(drag.x, drag.y)?.closest('.budget-categories') === grid;
    }

    function previewOrder() {
        if (!isOverGrid()) return;

        const bounds = grid.getBoundingClientRect();
        const x = drag.x - bounds.left;
        const y = drag.y - bounds.top;
        if (drag.lastSlot?.contains(x, y)) return;
        drag.lastSlot = null;
        // Use the layout slots so that cards sliding into place cannot change the hit target.
        const target = [...grid.children].find(card =>
            x >= card.offsetLeft && x < card.offsetLeft + card.offsetWidth &&
            y >= card.offsetTop && y < card.offsetTop + card.offsetHeight);
        if (!target || target === drag.card) return;

        const { offsetLeft, offsetTop, offsetWidth, offsetHeight } = target;
        drag.lastSlot = {
            contains: (pointerX, pointerY) =>
                pointerX >= offsetLeft && pointerX < offsetLeft + offsetWidth &&
                pointerY >= offsetTop && pointerY < offsetTop + offsetHeight
        };
        placeCard(drag.card, target);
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

    grid.addEventListener('pointerdown', event => {
        const handle = event.target.closest('.budget-category-handle');
        if (!handle || saving || drag || !event.isPrimary || event.button !== 0) return;

        const card = handle.closest('.budget-category-card');
        grid.setPointerCapture(event.pointerId);
        drag = {
            card, pointerId: event.pointerId, x: event.clientX, y: event.clientY,
            previousOrder: [...grid.children], previousNext: card.nextElementSibling, preview: null, frame: null
        };
    });

    grid.addEventListener('pointermove', event => {
        if (drag?.pointerId !== event.pointerId) return;
        if (!drag.preview) {
            if (Math.hypot(event.clientX - drag.x, event.clientY - drag.y) < 5) return;
            const bounds = drag.card.getBoundingClientRect();
            const preview = drag.card.cloneNode(true);
            preview.classList.add('budget-category-drag-preview');
            preview.removeAttribute('data-category-id');
            preview.inert = true;
            preview.setAttribute('aria-hidden', 'true');
            preview.style.width = `${bounds.width}px`;
            document.body.append(preview);
            drag.preview = preview;
            drag.offsetX = drag.x - bounds.left;
            drag.offsetY = drag.y - bounds.top;
            drag.card.classList.add('budget-category-dragging');
            grid.classList.add('budget-categories-dragging');
            drag.frame = requestAnimationFrame(scrollDuringDrag);
        }
        drag.x = event.clientX;
        drag.y = event.clientY;
        movePreview();
        previewOrder();
    });

    function finishDrag(event) {
        if (drag?.pointerId !== event.pointerId) return;
        const { card, previousOrder, previousNext, frame, preview } = drag;
        let drop = false;
        if (event.type === 'pointerup' && preview) {
            if (drag.x !== event.clientX || drag.y !== event.clientY) {
                drag.x = event.clientX;
                drag.y = event.clientY;
                previewOrder();
            }
            drop = isOverGrid();
        }
        drag = null;
        if (!preview) return;

        if (frame !== null) cancelAnimationFrame(frame);
        grid.classList.remove('budget-categories-dragging');
        card.classList.remove('budget-category-dragging');
        preview.remove();
        if (drop) void saveOrder(card, previousOrder, previousNext);
        else moveCard(card, previousNext);
    }

    grid.addEventListener('pointerup', finishDrag);
    grid.addEventListener('pointercancel', finishDrag);
    grid.addEventListener('lostpointercapture', finishDrag);

    grid.addEventListener('keydown', event => {
        if (drag && event.key === 'Escape') {
            event.preventDefault();
            const { pointerId } = drag;
            finishDrag({ pointerId, type: 'pointercancel' });
            if (grid.hasPointerCapture(pointerId)) grid.releasePointerCapture(pointerId);
            return;
        }

        const handle = event.target.closest('.budget-category-handle');
        if (!handle || saving || drag || event.altKey || event.ctrlKey || event.metaKey) return;

        const card = handle.closest('.budget-category-card');
        let target;
        switch (event.key) {
            case 'ArrowUp':
            case 'ArrowLeft':
                target = card.previousElementSibling;
                break;
            case 'ArrowDown':
            case 'ArrowRight':
                target = card.nextElementSibling;
                break;
            default:
                return;
        }

        event.preventDefault();
        if (target) {
            const previousOrder = [...grid.children];
            const previousNext = card.nextElementSibling;
            placeCard(card, target);
            void saveOrder(card, previousOrder, previousNext);
            card.scrollIntoView({ block: 'nearest', inline: 'nearest' });
        }
    });

    grid.addEventListener('click', event => {
        if (event.detail === 0 && !saving && event.target.closest('.budget-category-handle')) {
            announce(help.textContent);
        }
    });
}
