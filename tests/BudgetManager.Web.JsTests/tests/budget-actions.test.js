import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { installJQuery, loadScript } from './test-utils.js';

function createMarkup() {
    return `
<div class="budget-actions"
     data-budget-actions
     data-budget-id="42"
     data-budget-action-error="Une erreur est survenue"
     data-lock-url="/Budget/Lock"
     data-unlock-url="/Budget/Unlock"
     data-delete-url="/Budget/Delete">
    <div class="budget-action" data-action-priority="6">
        <button type="button" class="btn btn-primary btn-sm">
            <i class="fa-solid fa-plus"></i>
            <span class="budget-action-label">Ajouter une catégorie</span>
        </button>
    </div>

    <div class="budget-action" data-action-priority="5">
        <button type="button"
                class="btn btn-outline-primary btn-sm"
                data-budget-action="lock"
                data-budget-action-confirm
                data-budget-action-confirm-title="Verrouiller le budget"
                data-budget-action-confirmation="Êtes-vous sûr de vouloir verrouiller ce budget&nbsp;?">
            <i class="fa-solid fa-lock"></i>
            <span class="budget-action-label">Verrouiller</span>
        </button>
    </div>

    <div class="budget-action" data-action-priority="4">
        <button type="button" class="btn btn-outline-primary btn-sm">
            <i class="fa-solid fa-users"></i>
            <span class="budget-action-label">Gérer les permissions</span>
        </button>
    </div>

    <div class="budget-action" data-action-priority="3">
        <button type="button"
                class="btn btn-outline-primary btn-sm"
                data-budget-action="rename"
                data-budget-action-form
                data-budget-action-form-get-url="/Budget/GetEditPartial"
                data-budget-action-form-post-url="/Budget/Update"
                data-budget-action-form-title="Renommer le budget">
            <i class="fa-solid fa-pen"></i>
            <span class="budget-action-label">Renommer</span>
        </button>
    </div>

    <div class="budget-action" data-action-priority="2">
        <button type="button"
                class="btn btn-outline-primary btn-sm"
                data-budget-action="details"
                data-budget-action-form
                data-budget-action-form-readonly
                data-budget-action-form-get-url="/Budget/GetDetailsPartial"
                data-budget-action-form-title="Détails du budget">
            <i class="fa-solid fa-circle-info"></i>
            <span class="budget-action-label">Détails</span>
        </button>
    </div>

    <div class="budget-action" data-action-priority="1">
        <button type="button"
                class="btn btn-danger btn-sm"
                data-budget-action="delete"
                data-budget-action-confirm
                data-budget-action-confirm-title="Supprimer le budget"
                data-budget-action-confirmation="Êtes-vous sûr de vouloir supprimer ce budget&nbsp;?"
                data-budget-action-success-url="/Home/Index">
            <i class="fa-solid fa-trash"></i>
            <span class="budget-action-label">Supprimer</span>
        </button>
    </div>

    <div class="budget-actions-overflow dropdown" data-budget-actions-overflow hidden>
        <button type="button"
                class="btn btn-outline-primary btn-sm dropdown-toggle"
                data-bs-toggle="dropdown"
                aria-expanded="false">
            <i class="fa-solid fa-ellipsis-vertical"></i>
        </button>

        <ul class="dropdown-menu dropdown-menu-end"
            data-budget-actions-menu>
        </ul>
    </div>
</div>

<div class="modal fade js-budget-action-confirm-modal"
     aria-hidden="true">
    <div class="modal-dialog">
        <div class="modal-content">
            <div class="modal-header primary">
                <h5 class="modal-title"></h5>
                <button type="button"
                        class="btn-close"
                        data-bs-dismiss="modal"
                        aria-label="Close"></button>
            </div>

            <div class="modal-body"></div>

            <div class="modal-footer">
                <button type="button"
                        class="btn btn-danger js-budget-action-confirm">
                    Oui
                </button>

                <button type="button"
                        class="btn btn-secondary js-budget-action-confirm-cancel">
                    Non
                </button>
            </div>
        </div>
    </div>
</div>
<div class="modal fade js-budget-action-form-modal"
     aria-hidden="true">
    <div class="modal-dialog">
        <div class="modal-content">
            <div class="modal-header primary">
                <h5 class="modal-title"></h5>
                <button type="button"
                        class="btn-close"
                        data-bs-dismiss="modal"
                        aria-label="Close"></button>
            </div>

            <div class="modal-body">
                <form class="js-budget-action-form">
                    <input type="hidden" name="__RequestVerificationToken" value="budget-token">
                    <div class="js-budget-action-form-content"></div>
                </form>
            </div>

            <div class="modal-footer">
                <button type="button"
                        class="btn btn-primary js-budget-action-form-submit">
                    Enregistrer
                </button>

                <button type="button"
                        class="btn btn-secondary js-budget-action-form-cancel">
                    Annuler
                </button>

                <button type="button"
                        class="btn btn-secondary js-budget-action-form-close">
                    Fermer
                </button>
            </div>
        </div>
    </div>
</div>`;
}

function setDimensions(container, clientWidth) {
    let width = clientWidth;

    container.style.columnGap = '8px';

    Object.defineProperty(container, 'clientWidth', {
        configurable: true,
        get: () => width
    });

    container
        .querySelectorAll(':scope > .budget-action')
        .forEach(action => {
            Object.defineProperty(action, 'getBoundingClientRect', {
                configurable: true,
                value: () => ({
                    width: container.classList.contains(
                        'budget-actions-icons-only'
                    )
                        ? 40
                        : 100
                })
            });
        });

    const overflow = container.querySelector(
        '[data-budget-actions-overflow]'
    );

    if (overflow) {
        const button = overflow.querySelector('button');

        if (button) {
            Object.defineProperty(button, 'getBoundingClientRect', {
                configurable: true,
                value: () => ({
                    width: 40
                })
            });
        }
    }

    return {
        setWidth(value) {
            width = value;
        }
    };
}

describe('budget-actions.js', () => {
    afterEach(() => {
        vi.unstubAllGlobals();
    });

    beforeEach(async () => {
        document.body.innerHTML = `
        <div class="main-content"></div>
        <footer class="footer"></footer>
        ${createMarkup()}
    `;

        await installJQuery();

        globalThis.Swal = window.Swal = {
            mixin: vi.fn(() => ({
                fire: vi.fn()
            }))
        };

        const site = await loadScript('site.js');

        globalThis.validateForm = site.validateForm;
        globalThis.textToHtml = site.textToHtml;

        globalThis.requestAnimationFrame = window.requestAnimationFrame =
            callback => {
                callback();
                return 1;
            };
    });

    it('sets internal transfer requirements and restores the selected method when switching back', async () => {
        globalThis.axios = {
            get: vi.fn().mockResolvedValue({ data: `
                <div data-transaction-form data-account-id="source" data-type="-1"
                    data-transfer-method="3" data-internal-transfer-type="2" data-income-type="1"
                    data-account-label="Account" data-origin-label="Origin" data-destination-label="Destination"
                    data-select-account-label="Select account" data-external-account-label="External account">
                    <div data-transaction-method-field><select name="Method"><option value="2">Cash</option><option value="3">Transfer</option></select></div>
                    <select name="Type"><option value="-1">Expense</option><option value="2">Transfer</option></select>
                    <select name="AccountId"><option value="source">Source</option></select>
                    <label for="AccountId"></label>
                    <div data-transaction-transfer-account><label></label><select name="TransferAccountId"><option value="">External account</option><option value="source">Source</option><option value="destination">Destination</option></select></div>
                </div>` }),
            post: vi.fn()
        };
        const container = document.querySelector('[data-budget-actions]');
        setDimensions(container, 700);
        await loadScript('budget-actions.js');
        const modal = document.querySelector('.js-budget-action-form-modal');
        const shown = new Promise(resolve => modal.addEventListener('shown.bs.modal', resolve, { once: true }));
        container.querySelector('[data-budget-action="rename"]').click();
        await shown;

        const method = modal.querySelector('[name="Method"]');
        const type = modal.querySelector('[name="Type"]');
        const destination = modal.querySelector('[name="TransferAccountId"]');
        expect(method.value).toBe('2');
        type.value = '2';
        $(type).trigger('change');
        expect(method.value).toBe('3');
        expect(method.closest('[data-transaction-method-field]').hidden).toBe(true);
        expect(destination.getAttribute('aria-required')).toBe('true');
        expect(destination.options[0].textContent).toBe('Select account');

        type.value = '-1';
        $(type).trigger('change');
        expect(method.value).toBe('2');
        expect(destination.hasAttribute('aria-required')).toBe(false);
    });

    it('labels an external income transfer and prevents selecting its source account', async () => {
        globalThis.axios = {
            get: vi.fn().mockResolvedValue({ data: `
                <div data-transaction-form data-account-id="source" data-type="1"
                    data-transfer-method="3" data-internal-transfer-type="2" data-income-type="1"
                    data-account-label="Account" data-origin-label="Origin" data-destination-label="Destination"
                    data-select-account-label="Select account" data-external-account-label="External account">
                    <div data-transaction-method-field><select name="Method"><option value="2">Cash</option><option value="3" selected>Transfer</option></select></div>
                    <select name="Type"><option value="" selected>Use default</option><option value="1">Income</option><option value="2">Transfer</option></select>
                    <select name="AccountId"><option value="source" selected>Source</option></select>
                    <label for="AccountId"></label>
                    <div data-transaction-transfer-account><label></label><select name="TransferAccountId"><option value="">External account</option><option value="source" selected>Source</option><option value="destination">Destination</option></select></div>
                </div>` })
        };
        const container = document.querySelector('[data-budget-actions]');
        setDimensions(container, 700);
        await loadScript('budget-actions.js');
        const modal = document.querySelector('.js-budget-action-form-modal');
        const shown = new Promise(resolve => modal.addEventListener('shown.bs.modal', resolve, { once: true }));
        container.querySelector('[data-budget-action="rename"]').click();
        await shown;

        const account = modal.querySelector('[name="AccountId"]');
        const transferAccount = modal.querySelector('[name="TransferAccountId"]');
        expect(transferAccount.value).toBe('');
        expect(modal.querySelector('label[for="AccountId"]').textContent).toBe('Destination');
        expect(modal.querySelector('[data-transaction-transfer-account] label').textContent).toBe('Origin');
        expect(transferAccount.options[1].disabled).toBe(true);

        account.value = '';
        $(account).trigger('change');
        transferAccount.value = 'destination';
        $(transferAccount).trigger('change');
        expect(modal.querySelector('label[for="AccountId"]').textContent).toBe('Origin');
        expect(modal.querySelector('[data-transaction-transfer-account] label').textContent).toBe('Destination');
    });

    it('leaves a transaction form alone when it has no method selector', async () => {
        globalThis.axios = {
            get: vi.fn().mockResolvedValue({ data: '<div data-transaction-form><input name="Description"></div>' }),
            post: vi.fn()
        };
        const container = document.querySelector('[data-budget-actions]');
        setDimensions(container, 700);
        await loadScript('budget-actions.js');
        const modal = document.querySelector('.js-budget-action-form-modal');
        const shown = new Promise(resolve => modal.addEventListener('shown.bs.modal', resolve, { once: true }));
        container.querySelector('[data-budget-action="rename"]').click();
        await shown;

        expect(modal.querySelector('.js-budget-action-form-submit').disabled).toBe(false);
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('posts a budget transfer only from its confirmation step', async () => {
        const { member, next } = await openTransfer();

        member.click();
        next.click();
        expect(next.textContent).toBe('Transférer');
        next.click();

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/TransferOwnership',
            expect.any(String)
        );
    });

    it('does not post a transfer from an unconfirmed step', async () => {
        const { member, next } = await openTransfer();
        member.click();
        document.querySelector('.budget-transfer').dataset.transferStep = 'review';

        next.click();

        expect(globalThis.axios.post).not.toHaveBeenCalled();
    });

    it('includes a transaction id in a transaction action request', async () => {
        globalThis.axios = {
            post: vi.fn().mockResolvedValue({ data: { success: true } })
        };
        vi.stubGlobal('location', { reload: vi.fn() });
        const container = document.querySelector('[data-budget-actions]');
        const row = document.createElement('div');
        row.dataset.transactionId = 'transaction 3';
        row.innerHTML = '<button type="button" data-budget-action="archive" data-budget-action-post-url="/Transaction/Archive"></button>';
        container.appendChild(row);
        setDimensions(container, 700);
        await loadScript('budget-actions.js');

        row.querySelector('button').click();

        await vi.waitFor(() => expect(globalThis.axios.post).toHaveBeenCalledTimes(1));
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Transaction/Archive?id=42&transactionId=transaction%203',
            null,
            { headers: { 'XSRF-TOKEN': 'budget-token' } }
        );
    });

    it('initializes actions in the budget card action area', async () => {
        globalThis.Toast = { fire: vi.fn() };
        const card = document.createElement('div');
        card.dataset.budgetCardActions = '';
        card.innerHTML = '<button type="button" data-budget-action="delete" data-budget-action-blocked-message="Unavailable"></button>';
        document.body.appendChild(card);
        const container = document.querySelector('[data-budget-actions]');
        setDimensions(container, 700);
        await loadScript('budget-actions.js');

        card.querySelector('button').click();

        expect(globalThis.Toast.fire).toHaveBeenCalledWith({ icon: 'error', titleText: 'Unavailable' });
    });

    it('disables submission when the transaction form has no available accounts', async () => {
        globalThis.axios = {
            get: vi.fn().mockResolvedValue({ data: '<div data-transaction-form><p data-transaction-no-accounts>No accounts</p></div>' }),
            post: vi.fn()
        };
        const container = document.querySelector('[data-budget-actions]');
        setDimensions(container, 700);
        await loadScript('budget-actions.js');
        const modal = document.querySelector('.js-budget-action-form-modal');
        const shown = new Promise(resolve => modal.addEventListener('shown.bs.modal', resolve, { once: true }));

        container.querySelector('[data-budget-action="rename"]').click();
        await shown;

        const save = modal.querySelector('.js-budget-action-form-submit');
        expect(save.disabled).toBe(true);
        save.click();
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('renders plain confirmation text as text and blocks unavailable actions', async () => {
        globalThis.Toast = { fire: vi.fn() };
        globalThis.axios = { post: vi.fn() };
        const container = document.querySelector('[data-budget-actions]');
        const confirmation = container.querySelector('[data-budget-action="lock"]');
        confirmation.setAttribute('data-budget-action-confirmation-text', '<em>Confirm?</em>');
        const blocked = document.createElement('button');
        blocked.dataset.budgetAction = 'delete';
        blocked.dataset.budgetActionBlockedMessage = 'Action unavailable';
        container.append(blocked);
        await loadScript('budget-actions.js');

        confirmation.click();
        const body = document.querySelector('.js-budget-action-confirm-modal .modal-body');
        expect(body.textContent).toBe('<em>Confirm?</em>');
        expect(body.querySelector('em')).toBeNull();

        blocked.click();
        expect(Toast.fire).toHaveBeenCalledWith({ icon: 'error', titleText: 'Action unavailable' });
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('does nothing when no budget actions container exists', async () => {
        document.body.innerHTML = '';

        await loadScript('budget-actions.js');

        expect(document.body.innerHTML).toBe('');
    });

    it('recomputes labels after a navbar resize and font loading without a window resize', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const navbar = document.createElement('nav');
        navbar.className = 'navbar';
        document.body.append(navbar);
        navbar.append(container);
        const dimensions = setDimensions(container, 700);
        const fonts = Promise.withResolvers();
        const descriptor = Object.getOwnPropertyDescriptor(document, 'fonts');
        Object.defineProperty(document, 'fonts', { configurable: true, value: { ready: fonts.promise } });
        let resize;
        vi.stubGlobal('ResizeObserver', class {
            constructor(callback) { resize = callback; }
            observe(element) { expect(element).toBe(navbar); }
        });
        try {
            await loadScript('budget-actions.js');
            dimensions.setWidth(350);
            resize();
            expect(container.classList.contains('budget-actions-icons-only')).toBe(true);
            dimensions.setWidth(700);
            fonts.resolve();
            await fonts.promise;
            expect(container.classList.contains('budget-actions-icons-only')).toBe(false);
        } finally {
            if (descriptor) Object.defineProperty(document, 'fonts', descriptor);
            else delete document.fonts;
        }
    });

    it('moves all actions to the menu if even one icon cannot fit beside the dropdown', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const first = container.querySelector('.budget-action');
        first.removeAttribute('data-action-priority');
        setDimensions(container, 50);
        await loadScript('budget-actions.js');
        const menu = container.querySelector('[data-budget-actions-menu]');
        expect(menu.querySelectorAll('.budget-action')).toHaveLength(6);
        expect(menu.querySelector('.budget-action')).toBe(first);
        expect(container.querySelector('[data-budget-actions-overflow]').hidden).toBe(false);
    });

    it('ignores toolbar whitespace and a failed request superseded by another action', async () => {
        const first = Promise.withResolvers();
        globalThis.Toast = { fire: vi.fn() };
        globalThis.axios = { get: vi.fn().mockReturnValueOnce(first.promise).mockResolvedValueOnce({ data: 'Details' }) };
        await loadScript('budget-actions.js');
        document.querySelector('[data-budget-actions]').click();
        expect(axios.get).not.toHaveBeenCalled();
        document.querySelector('[data-budget-action="rename"]').click();
        document.querySelector('[data-budget-action="details"]').click();
        first.reject(new Error('offline'));
        await first.promise.catch(() => {});
        expect(Toast.fire).not.toHaveBeenCalled();
        expect(document.querySelector('.js-budget-action-form-content').textContent).toBe('Details');
    });

    it('keeps all actions with their labels when they fit', async () => {
        const container = document.querySelector('[data-budget-actions]');

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        expect(
            container.classList.contains('budget-actions-icons-only')
        ).toBe(false);

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(6);

        expect(
            container.querySelector('[data-budget-actions-overflow]').hidden
        ).toBe(true);

        expect(
            container.querySelectorAll('.budget-action-label')
        ).toHaveLength(6);
    });

    it('switches to icon-only mode before using the overflow menu', async () => {
        const container = document.querySelector('[data-budget-actions]');

        // 3 visible icons + overflow fit, but the labelled buttons do not.
        setDimensions(container, 220);

        await loadScript('budget-actions.js');

        expect(
            container.classList.contains('budget-actions-icons-only')
        ).toBe(true);

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(3);

        expect(
            container.querySelector('[data-budget-actions-overflow]').hidden
        ).toBe(false);

        expect(
            container.querySelectorAll('[data-budget-actions-menu] > li')
        ).toHaveLength(3);
    });

    it('moves the lowest-priority actions to the overflow menu when icon-only mode is not enough', async () => {
        const container = document.querySelector('[data-budget-actions]');

        // 4 visible icons + overflow do not fit.
        // 3 visible icons + overflow do fit.
        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        const menuActions = Array.from(
            container.querySelectorAll(
                '[data-budget-actions-menu] .budget-action'
            )
        );

        expect(
            container.classList.contains('budget-actions-icons-only')
        ).toBe(true);

        expect(
            container.querySelector('[data-budget-actions-overflow]').hidden
        ).toBe(false);

        expect(
            menuActions.map(action => action.dataset.actionPriority)
        ).toEqual(['1', '2', '3']);

        expect(
            Array.from(
                container.querySelectorAll(':scope > .budget-action')
            ).map(action => action.dataset.actionPriority)
        ).toEqual(['6', '5', '4']);
    });

    it('keeps the real action wrappers and buttons when moving them to overflow', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const deleteAction = container.querySelector(
            '[data-action-priority="1"]'
        );
        const deleteButton = deleteAction.querySelector('button');
        const originalClassName = deleteButton.className;

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        const menuAction = container.querySelector(
            '[data-budget-actions-menu] .budget-action[data-action-priority="1"]'
        );

        expect(menuAction).toBe(deleteAction);
        expect(menuAction.querySelector('button')).toBe(deleteButton);

        expect(deleteButton.className).toBe('dropdown-item');

        expect(
            container.querySelector(
                ':scope > .budget-action[data-action-priority="1"]'
            )
        ).toBeNull();

        expect(
            container.querySelector(
                '[data-budget-actions-menu] .budget-action[data-action-priority="1"]'
            )
        ).toBe(deleteAction);

        // The original button classes must be restored when the action
        // comes back to the toolbar.
        setDimensions(container, 700);
        window.dispatchEvent(new Event('resize'));

        expect(
            container.querySelector(
                ':scope > .budget-action[data-action-priority="1"]'
            )
        ).toBe(deleteAction);

        expect(deleteAction.querySelector('button')).toBe(deleteButton);
        expect(deleteButton.className).toBe(originalClassName);
    });

    it('preserves the original action order after restoring from overflow', async () => {
        const container = document.querySelector('[data-budget-actions]');

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            Array.from(
                container.querySelectorAll(
                    '[data-budget-actions-menu] .budget-action'
                )
            ).map(action => action.dataset.actionPriority)
        ).toEqual(['1', '2', '3']);

        setDimensions(container, 700);
        window.dispatchEvent(new Event('resize'));

        expect(
            Array.from(
                container.querySelectorAll(':scope > .budget-action')
            ).map(action => action.dataset.actionPriority)
        ).toEqual(['6', '5', '4', '3', '2', '1']);

        expect(
            container.querySelector('[data-budget-actions-overflow]').hidden
        ).toBe(true);

        expect(
            container.querySelectorAll('[data-budget-actions-menu] > li')
        ).toHaveLength(0);
    });

    it('recalculates the layout when the window is resized', async () => {
        const container = document.querySelector('[data-budget-actions]');

        const dimensions = setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            container.querySelectorAll(
                '[data-budget-actions-menu] .budget-action'
            )
        ).toHaveLength(3);

        dimensions.setWidth(700);

        window.dispatchEvent(new Event('resize'));

        expect(
            container.querySelectorAll(
                '[data-budget-actions-menu] .budget-action'
            )
        ).toHaveLength(0);

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(6);

        expect(
            container.classList.contains('budget-actions-icons-only')
        ).toBe(false);
    });

    it('does nothing when there are no actions', async () => {
        const container = document.querySelector('[data-budget-actions]');

        container
            .querySelectorAll(':scope > .budget-action')
            .forEach(action => action.remove());

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            container.classList.contains('budget-actions-icons-only')
        ).toBe(false);

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(0);
    });

    it('uses the dropdown toggle width when action buttons are wider', async () => {
        const container = document.querySelector('[data-budget-actions]');
        setDimensions(container, 215);
        const toggle = container.querySelector('.dropdown-toggle');
        vi.spyOn(toggle, 'getBoundingClientRect').mockReturnValue({ width: 70 });
        for (const button of container.querySelectorAll('.budget-action button')) {
            button.getBoundingClientRect = () => ({ width: 150 });
        }

        await loadScript('budget-actions.js');

        // Three icons (120), three gaps (24) and the toggle (70) fit.
        expect(container.querySelectorAll(':scope > .budget-action')).toHaveLength(3);
    });

    it('restores equal-priority actions, empty classes and new actions over repeated resizes', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const actions = Array.from(container.querySelectorAll(':scope > .budget-action'));
        const menu = container.querySelector('[data-budget-actions-menu]');
        actions[3].dataset.actionPriority = '2';
        actions[3].querySelector('button').className = '';
        const dimensions = setDimensions(container, 200);
        await loadScript('budget-actions.js');
        expect(Array.from(menu.querySelectorAll('.budget-action'))).toEqual([actions[5], actions[3], actions[4]]);

        const added = document.createElement('div');
        added.className = 'budget-action';
        added.dataset.actionPriority = '1';
        added.innerHTML = '<button class="btn btn-primary">Export</button>';
        added.getBoundingClientRect = () => ({ width: 40 });
        container.prepend(added);
        for (let cycle = 0; cycle < 2; cycle++) {
            dimensions.setWidth(700);
            window.dispatchEvent(new Event('resize'));
            expect(Array.from(container.querySelectorAll(':scope > .budget-action'))).toEqual([added, ...actions]);
            expect(actions[3].querySelector('button').className).toBe('');
            expect(added.querySelector('button').className).toBe('btn btn-primary');
            dimensions.setWidth(200);
            window.dispatchEvent(new Event('resize'));
            expect(menu.querySelector('.budget-action')).toBe(added);
            expect(added.querySelector('button').className).toBe('dropdown-item');
        }
    });

    it('handles an overflow container without a button', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const deleteButton = container.querySelector('[data-budget-action="delete"]');
        deleteButton.getBoundingClientRect = () => ({ width: 120 });

        container
            .querySelector('[data-budget-actions-overflow] button')
            .remove();

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(4);
    });

    it('handles a missing overflow container', async () => {
        const container = document.querySelector('[data-budget-actions]');

        container
            .querySelector('[data-budget-actions-overflow]')
            .remove();

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(6);
    });

    it('handles a missing overflow menu', async () => {
        const container = document.querySelector('[data-budget-actions]');

        container
            .querySelector('[data-budget-actions-menu]')
            .remove();

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(6);
    });

    it('ignores an action without a button when moving actions to overflow', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const actionWithoutButton = container.querySelector(
            '[data-action-priority="1"]'
        );

        actionWithoutButton.querySelector('button').remove();

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            container.querySelector(
                '[data-budget-actions-menu] .budget-action[data-action-priority="1"]'
            )
        ).toBeNull();

        expect(
            container.querySelector(
                ':scope > .budget-action[data-action-priority="1"]'
            )
        ).toBe(actionWithoutButton);

        expect(
            container.querySelectorAll(
                '[data-budget-actions-menu] .budget-action'
            )
        ).toHaveLength(3);
    });

    it('hides the overflow when no action can be moved into it', async () => {
        const container = document.querySelector('[data-budget-actions]');

        container
            .querySelectorAll(':scope > .budget-action button')
            .forEach(button => button.remove());

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        expect(
            container.querySelector('[data-budget-actions-overflow]').hidden
        ).toBe(true);

        expect(
            container.querySelectorAll(
                '[data-budget-actions-menu] > li'
            )
        ).toHaveLength(0);
    });

    it('removes invalid menu items when restoring actions', async () => {
        const container = document.querySelector('[data-budget-actions]');

        setDimensions(container, 200);

        await loadScript('budget-actions.js');

        const menu = container.querySelector('[data-budget-actions-menu]');

        const invalidItem = document.createElement('li');
        menu.appendChild(invalidItem);

        setDimensions(container, 700);
        window.dispatchEvent(new Event('resize'));

        expect(invalidItem.parentElement).toBeNull();

        expect(
            container.querySelectorAll(':scope > .budget-action')
        ).toHaveLength(6);
    });

    it('ignores a resize event while another resize is pending', async () => {
        const container = document.querySelector('[data-budget-actions]');

        setDimensions(container, 200);

        let animationFrameCallback;

        globalThis.requestAnimationFrame =
            window.requestAnimationFrame = callback => {
                animationFrameCallback = callback;
                return 1;
            };

        await loadScript('budget-actions.js');

        window.dispatchEvent(new Event('resize'));
        window.dispatchEvent(new Event('resize'));

        expect(animationFrameCallback).toBeDefined();

        animationFrameCallback();

        expect(
            container.querySelectorAll(
                '[data-budget-actions-menu] .budget-action'
            )
        ).toHaveLength(3);
    });

    it('keeps button event handlers when actions are moved to and restored from overflow', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const deleteButton = container.querySelector(
            '[data-action-priority="1"] button'
        );

        const handler = vi.fn();

        deleteButton.addEventListener('click', handler);

        const dimensions = setDimensions(container, 200);

        await loadScript('budget-actions.js');

        deleteButton.click();

        expect(handler).toHaveBeenCalledTimes(1);

        dimensions.setWidth(600);

        window.dispatchEvent(new Event('resize'));

        deleteButton.click();

        expect(handler).toHaveBeenCalledTimes(2);
    });

    it('opens the confirmation modal for a confirmable budget action', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const lockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        lockButton.click();

        await shown;

        expect(modal.classList.contains('show')).toBe(true);

        expect(
            modal.querySelector('.modal-title').textContent
        ).toBe('Verrouiller le budget');

        expect(
            modal.querySelector('.modal-body').textContent
        ).toBe('Êtes-vous sûr de vouloir verrouiller ce budget\u00A0?');
    });

    it('closes the confirmation modal without posting when the user cancels', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const lockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );
        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );
        const cancelButton = modal.querySelector(
            '.js-budget-action-confirm-cancel'
        );

        globalThis.axios = {
            post: vi.fn()
        };

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        lockButton.click();

        await shown;

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        cancelButton.click();

        await hidden;

        expect(globalThis.axios.post).not.toHaveBeenCalled();
        expect(modal.classList.contains('show')).toBe(false);
    });

    it('posts the lock action when the user confirms', async () => {
        globalThis.axios = {
            post: vi.fn(() => {
                return Promise.resolve({
                    data: {
                        success: false
                    }
                });
            })
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const lockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        lockButton.click();

        await shown;

        const confirmButton = modal.querySelector(
            '.js-budget-action-confirm'
        );
        const cancelButton = modal.querySelector(
            '.js-budget-action-confirm-cancel'
        );

        confirmButton.click();

        expect(confirmButton.disabled).toBe(true);
        expect(cancelButton.disabled).toBe(true);

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/Lock?id=42',
            null,
            { headers: { 'XSRF-TOKEN': 'budget-token' } }
        );

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        await hidden;

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('re-enables the confirmation buttons after the modal is closed', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const lockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );
        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );
        const confirmButton = modal.querySelector(
            '.js-budget-action-confirm'
        );
        const cancelButton = modal.querySelector(
            '.js-budget-action-confirm-cancel'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        lockButton.click();

        await shown;

        confirmButton.disabled = true;
        cancelButton.disabled = true;

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        $(modal).modal('hide');

        await hidden;

        expect(confirmButton.disabled).toBe(false);
        expect(cancelButton.disabled).toBe(false);
    });

    it('opens the confirmation modal for the unlock action', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const unlockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );

        unlockButton.dataset.budgetAction = 'unlock';
        unlockButton.dataset.budgetActionConfirmTitle =
            'Déverrouiller le budget';
        unlockButton.dataset.budgetActionConfirmation =
            'Êtes-vous sûr de vouloir déverrouiller ce budget&nbsp;?';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        unlockButton.click();

        await shown;

        expect(modal.classList.contains('show')).toBe(true);

        expect(
            modal.querySelector('.modal-title').textContent
        ).toBe('Déverrouiller le budget');

        expect(
            modal.querySelector('.modal-body').textContent
        ).toBe('Êtes-vous sûr de vouloir déverrouiller ce budget\u00A0?');
    });

    it('posts the unlock action when the user confirms', async () => {
        globalThis.axios = {
            post: vi.fn(() => {
                return Promise.resolve({
                    data: {
                        success: false
                    }
                });
            })
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const unlockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );

        unlockButton.dataset.budgetAction = 'unlock';
        unlockButton.dataset.budgetActionConfirmTitle =
            'Déverrouiller le budget';
        unlockButton.dataset.budgetActionConfirmation =
            'Êtes-vous sûr de vouloir déverrouiller ce budget&nbsp;?';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        unlockButton.click();

        await shown;

        const confirmButton = modal.querySelector(
            '.js-budget-action-confirm'
        );
        const cancelButton = modal.querySelector(
            '.js-budget-action-confirm-cancel'
        );

        confirmButton.click();

        expect(confirmButton.disabled).toBe(true);
        expect(cancelButton.disabled).toBe(true);

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/Unlock?id=42',
            null,
            { headers: { 'XSRF-TOKEN': 'budget-token' } }
        );

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        await hidden;

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('opens the confirmation modal for the delete action', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const deleteButton = container.querySelector(
            '[data-budget-action="delete"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        deleteButton.click();

        await shown;

        expect(modal.classList.contains('show')).toBe(true);

        expect(
            modal.querySelector('.modal-title').textContent
        ).toBe('Supprimer le budget');

        expect(
            modal.querySelector('.modal-body').textContent
        ).toBe('Êtes-vous sûr de vouloir supprimer ce budget\u00A0?');
    });

    it('posts the delete action when the user confirms', async () => {
        globalThis.axios = {
            post: vi.fn(() => {
                return Promise.resolve({
                    data: {
                        success: false
                    }
                });
            })
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const deleteButton = container.querySelector(
            '[data-budget-action="delete"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        deleteButton.click();

        await shown;

        const confirmButton = modal.querySelector(
            '.js-budget-action-confirm'
        );
        const cancelButton = modal.querySelector(
            '.js-budget-action-confirm-cancel'
        );

        confirmButton.click();

        expect(confirmButton.disabled).toBe(true);
        expect(cancelButton.disabled).toBe(true);

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/Delete?id=42',
            null,
            { headers: { 'XSRF-TOKEN': 'budget-token' } }
        );

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        await hidden;

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('displays a generic error toast when the budget action request fails', async () => {
        globalThis.axios = {
            post: vi.fn(() => Promise.reject(new Error('Network error')))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        container.dataset.budgetActionError = 'Une erreur est survenue';

        const lockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        lockButton.click();

        await shown;

        const confirmButton = modal.querySelector(
            '.js-budget-action-confirm'
        );

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        confirmButton.click();

        await vi.waitFor(() => {
            expect(globalThis.Toast.fire).toHaveBeenCalledTimes(1);
        });

        expect(globalThis.Toast.fire).toHaveBeenCalledWith({
            icon: 'error',
            title: 'Une erreur est survenue'
        });

        await hidden;

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('opens the form modal and loads the form partial for a form budget action', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="Budget actuel">
                <div class="invalid-feedback"></div>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        expect(globalThis.axios.get).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.get).toHaveBeenCalledWith(
            '/Budget/GetEditPartial?id=42'
        );

        await shown;

        expect(modal.classList.contains('show')).toBe(true);

        expect(
            modal.querySelector('.modal-title').textContent
        ).toBe('Renommer le budget');

        expect(
            modal.querySelector('[name="Id"]').value
        ).toBe('42');

        expect(
            modal.querySelector('[name="Name"]').value
        ).toBe('Budget actuel');
    });

    async function openSharing() {
        const button = document.querySelector('[data-budget-action="rename"]');
        button.dataset.budgetAction = 'share';
        button.dataset.budgetActionFormPostUrl = '/Budget/UpdateAccesses';
        button.closest('[data-budget-actions]').dataset.accessDenied = 'Accès refusé';
        button.closest('[data-budget-actions]').dataset.networkError = 'Connexion impossible';
        globalThis.axios = {
            get: vi.fn().mockResolvedValueOnce({ data: `
                <div class="budget-sharing" data-find-user-url="/lookup" data-lookup-error="Introuvable" data-duplicate-error="Doublon">
                    <input class="js-share-email"><button type="button" class="js-share-add"></button>
                    <div class="js-share-error"></div>
                    <span class="js-share-count">1</span>
                    <div class="js-share-list"><div data-share-user-id="owner"><input type="checkbox" disabled checked></div></div>
                </div>` }),
            post: vi.fn()
        };
        globalThis.Toast = { fire: vi.fn() };
        await loadScript('budget-actions.js');
        button.click();
        await vi.waitFor(() => expect(document.querySelector('.budget-sharing')).toBeTruthy());
        return {
            email: document.querySelector('.js-share-email'),
            add: document.querySelector('.js-share-add'),
            save: document.querySelector('.js-budget-action-form-submit')
        };
    }

    it('counts active recipients when adding, removing and restoring a nameless account', async () => {
        const { email, add } = await openSharing();
        const count = document.querySelector('.js-share-count');
        axios.get.mockResolvedValueOnce({ data: { id: 'guest', firstName: '', lastName: '', email: 'guest@example.test' } });
        email.value = 'guest@example.test';
        add.click();
        await vi.waitFor(() => expect(count.textContent).toBe('2'));
        const row = document.querySelector('[data-share-user-id="guest"]');
        expect(row.querySelector('strong').textContent).toBe('guest@example.test');
        row.querySelector('strong').click();
        expect(count.textContent).toBe('2');
        row.querySelector('.js-share-remove').click();
        expect(count.textContent).toBe('1');
        row.querySelector('.js-share-undo').click();
        expect(count.textContent).toBe('2');
    });

    it('rejects a lookup matching a recipient already rendered by the server', async () => {
        const { email, add } = await openSharing();
        axios.get.mockResolvedValueOnce({ data: { id: 'owner' } });
        email.value = 'owner@example.test';
        add.click();
        await vi.waitFor(() => expect(document.querySelector('.js-share-error').textContent).toBe('Doublon'));
        expect(document.querySelectorAll('[data-share-user-id]')).toHaveLength(1);
    });

    it('ignores a failed search after the address changes', async () => {
        const { email, add, save } = await openSharing();
        const pending = Promise.withResolvers();
        axios.get.mockReturnValueOnce(pending.promise);
        email.value = 'old@example.test';
        add.click();
        email.value = 'new@example.test';
        email.dispatchEvent(new Event('input'));
        pending.reject({ response: { status: 404 } });
        await pending.promise.catch(() => {});
        expect(document.querySelector('.js-share-error').textContent).toBe('');
        expect(save.disabled).toBe(false);
    });

    it.each(['validation', 'failure'])('ignores a late save %s after the form has closed', async outcome => {
        const { save } = await openSharing();
        const pending = Promise.withResolvers();
        axios.post.mockReturnValueOnce(pending.promise);
        save.click();
        $('.js-budget-action-form-modal').trigger('hidden.bs.modal');
        if (outcome === 'failure') pending.reject(new Error('offline'));
        else pending.resolve({ data: { success: false, error: 'Stale form', invalidControls: [] } });
        await pending.promise.catch(() => {});
        expect(Toast.fire).not.toHaveBeenCalled();
        expect(save.disabled).toBe(false);
    });

    it.each(['network', 'validation'])('restores only editable controls after a %s failure', async failure => {
        const { save, email } = await openSharing();
        if (failure === 'network') axios.post.mockRejectedValueOnce(new Error('offline'));
        else axios.post.mockResolvedValueOnce({ data: { success: false, error: 'Conflict', invalidControls: [] } });
        save.click();
        save.click();
        $(save).trigger('click');
        expect(axios.post).toHaveBeenCalledTimes(1);
        expect(email.disabled).toBe(true);
        await vi.waitFor(() => expect(save.disabled).toBe(false));
        expect(email.disabled).toBe(false);
        expect(document.querySelector('.js-share-list input').disabled).toBe(true);
    });

    it.each(['edit', 'close'])('ignores a pending share lookup after %s', async action => {
        const { save, email, add } = await openSharing();
        const lookup = Promise.withResolvers();
        axios.get.mockReturnValueOnce(lookup.promise);
        email.value = 'first@example.test';
        add.click();
        expect(save.disabled).toBe(true);
        const list = document.querySelector('.js-share-list');
        if (action === 'edit') {
            email.value = 'second@example.test';
            email.dispatchEvent(new Event('input'));
        } else {
            $('.js-budget-action-form-modal').trigger('hidden.bs.modal');
        }
        lookup.resolve({ data: { id: 'first' } });
        await lookup.promise;
        expect(Array.from(list.querySelectorAll('[data-share-user-id]'), row => row.dataset.shareUserId))
            .toEqual(['owner']);
        expect(save.disabled).toBe(false);
    });

    it.each([[403, 'Accès refusé'], [500, 'Une erreur est survenue'], [404, 'Introuvable'], [null, 'Connexion impossible']])(
        'distinguishes share lookup status %i', async (status, message) => {
            const { email, add } = await openSharing();
            axios.get.mockRejectedValueOnce(status ? { response: { status } } : { request: {} });
            email.value = 'first@example.test';
            add.click();
            await vi.waitFor(() => expect(document.querySelector('.js-share-error').textContent).toBe(message));
        });

    it('keeps the most recently requested form when responses arrive out of order', async () => {
        const first = Promise.withResolvers();
        globalThis.axios = { get: vi.fn().mockReturnValueOnce(first.promise).mockResolvedValueOnce({ data: 'Details' }) };
        await loadScript('budget-actions.js');
        document.querySelector('[data-budget-action="rename"]').click();
        document.querySelector('[data-budget-action="details"]').click();
        await vi.waitFor(() => expect(document.querySelector('.js-budget-action-form-content').textContent).toBe('Details'));
        first.resolve({ data: 'Rename' });
        await first.promise;
        expect(document.querySelector('.js-budget-action-form-content').textContent).toBe('Details');
    });

    async function openTransfer() {
        const button = document.querySelector('[data-budget-action="rename"]');
        button.dataset.budgetAction = 'transfer-ownership';
        button.dataset.budgetActionFormPostUrl = '/Budget/TransferOwnership';
        globalThis.axios = {
            get: vi.fn().mockResolvedValueOnce({ data: `
                <div class="budget-transfer" data-next-label="Continuer" data-back-label="Retour" data-selection-required-error="Choix requis"
                     data-submit-label="Transférer" data-budget-id="42" data-find-user-url="/lookup"
                     data-lookup-error="Introuvable" data-current-owner-error="Déjà propriétaire">
                    <input type="hidden" name="id" value="42">
                    <section class="js-transfer-select">
                        <input class="js-transfer-email"><button type="button" class="js-transfer-find"></button>
                        <div class="js-transfer-error"></div>
                        <section class="js-transfer-search-section" hidden><div class="js-transfer-search-results"></div></section>
                        <div class="js-transfer-members"><input class="js-transfer-member" type="radio"
                            name="userId" value="member" data-user-name="Jean" data-user-email="j@example.test"></div>
                    </section>
                    <section class="js-transfer-confirmation" hidden>
                        <strong class="js-transfer-confirm-name"></strong><span class="js-transfer-confirm-email"></span>
                    </section>
                </div>` }),
            post: vi.fn(() => new Promise(() => {}))
        };
        await loadScript('budget-actions.js');
        button.click();
        await vi.waitFor(() => expect(document.querySelector('.budget-transfer')).toBeTruthy());
        return {
            email: document.querySelector('.js-transfer-email'),
            member: document.querySelector('.js-transfer-member'),
            next: document.querySelector('.js-budget-action-form-submit'),
            back: document.querySelector('.js-budget-action-form-cancel')
        };
    }

    it.each([
        [{ firstName: '<b>Sam</b>', lastName: 'Test' }, '<b>Sam</b> Test'],
        [{}, 'guest@example.test']
    ])('confirms a searched non-member with safe display name %s', async (identity, expectedName) => {
        const { email, next, back } = await openTransfer();
        axios.get.mockResolvedValueOnce({ data: { ...identity, id: 'guest', email: 'guest@example.test' } });
        email.value = 'guest@example.test';
        email.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
        await vi.waitFor(() => expect(next.disabled).toBe(false));
        const results = document.querySelector('.js-transfer-search-results');
        expect(results.querySelector('strong').textContent).toBe(expectedName);
        expect(results.querySelector('b')).toBeNull();
        expect(document.querySelectorAll('.js-transfer-members input')).toHaveLength(1);
        next.click();
        expect(document.querySelector('.js-transfer-confirm-name').textContent).toBe(expectedName);
        back.click();
        expect(results.querySelector('input:checked').value).toBe('guest');
        next.click();
        next.click();
        expect(new URLSearchParams(axios.post.mock.calls[0][1]).getAll('userId')).toEqual(['guest']);
    });

    it('selects the original member when found by email without duplicating it', async () => {
        const { email, next, member } = await openTransfer();
        email.value = '   ';
        document.querySelector('.js-transfer-find').click();
        expect(axios.get).toHaveBeenCalledTimes(1);
        axios.get.mockResolvedValueOnce({ data: { id: 'member', email: 'j@example.test' } });
        email.value = ' j@example.test ';
        email.dispatchEvent(new Event('change', { bubbles: true }));
        document.querySelector('.js-transfer-find').click();
        await vi.waitFor(() => expect(member.checked).toBe(true));
        expect(axios.get).toHaveBeenLastCalledWith('/lookup', { params: { budgetId: '42', email: 'j@example.test' } });
        expect(document.querySelectorAll('.js-transfer-member')).toHaveLength(1);
        expect(email.value).toBe('');
        next.click();
        expect(document.querySelector('.js-transfer-confirm-name').textContent).toBe('Jean');
    });

    it('blocks confirmation when the selection has been cleared since the last change', async () => {
        const { member, next } = await openTransfer();
        member.click();
        member.checked = false;
        next.click();
        expect(document.querySelector('.js-transfer-error').textContent).toBe('Choix requis');
        expect(document.querySelector('.js-transfer-confirmation').hidden).toBe(true);
        expect(axios.post).not.toHaveBeenCalled();
    });

    it('ignores a late lookup failure after a member was selected', async () => {
        const { email, member, next } = await openTransfer();
        const lookup = Promise.withResolvers();
        axios.get.mockReturnValueOnce(lookup.promise);
        email.value = 'old@example.test';
        document.querySelector('.js-transfer-find').click();
        member.click();
        lookup.reject({ response: { status: 409 } });
        await lookup.promise.catch(() => {});
        expect(document.querySelector('.js-transfer-error').textContent).toBe('');
        expect(next.disabled).toBe(false);
        expect(member.checked).toBe(true);
    });

    it('confirms a member without a lookup and submits only once after going back', async () => {
        const { member, next, back } = await openTransfer();
        expect(next.disabled).toBe(true);
        expect(next.textContent).toBe('Continuer');
        member.click();
        next.click();
        expect(document.querySelector('.js-transfer-confirm-name').textContent).toBe('Jean');
        expect(back.textContent).toBe('Retour');
        back.click();
        expect(member.checked).toBe(true);
        next.click();
        expect(axios.post).not.toHaveBeenCalled();
        next.click();
        next.click();
        expect(axios.get).toHaveBeenCalledTimes(1);
        expect(axios.post).toHaveBeenCalledTimes(1);
        expect(axios.post).toHaveBeenCalledWith('/Budget/TransferOwnership', expect.stringContaining('userId=member'));
    });

    it.each([[404, 'Introuvable'], [409, 'Déjà propriétaire']])('recovers from lookup status %i', async (status, message) => {
        const { member, email, next } = await openTransfer();
        member.click();
        email.value = 'other@example.test';
        email.dispatchEvent(new Event('input', { bubbles: true }));
        axios.get.mockRejectedValueOnce({ response: { status } });
        email.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
        const error = document.querySelector('.js-transfer-error');
        await vi.waitFor(() => expect(error.textContent).toBe(message));
        expect(next.disabled).toBe(true);
        expect(member.checked).toBe(false);
        member.click();
        expect(error.textContent).toBe('');
        expect(next.disabled).toBe(false);
    });

    it('keeps the manually selected member when an earlier lookup finishes late', async () => {
        const { member, email, next } = await openTransfer();
        const lookup = Promise.withResolvers();
        axios.get.mockReturnValueOnce(lookup.promise);
        email.value = 'other@example.test';
        document.querySelector('.js-transfer-find').click();
        member.click();
        lookup.resolve({ data: { id: 'other', email: 'other@example.test' } });
        await lookup.promise;
        next.click();
        expect(document.querySelector('.js-transfer-confirm-email').textContent).toBe('j@example.test');
        expect(document.querySelector('.js-transfer-search-section').hidden).toBe(true);
    });

    it('looks up and appends a confirmed budget sharing recipient safely', async () => {
        const reload = vi.fn();
        vi.stubGlobal('location', { reload });
        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector('.fa-users').closest('button');
        button.dataset.budgetAction = 'share';
        button.dataset.budgetActionForm = '';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetAccessesPartial';
        button.dataset.budgetActionFormPostUrl = '/Budget/UpdateAccesses';
        button.dataset.budgetActionFormTitle = 'Partager le budget';
        globalThis.axios = {
            get: vi.fn((url, options) => {
                if (url.startsWith('/Budget/GetAccessesPartial')) {
                    return Promise.resolve({ data: `
                        <div class="budget-sharing" data-budget-id="42" data-find-user-url="/Budget/FindShareUser"
                             data-lookup-error="Adresse introuvable" data-duplicate-error="Déjà ajouté"
                             data-remove-label="Retirer" data-view-label="Consulter" data-edit-label="Modifier"
                             data-share-label="Partager" data-lock-label="Verrouiller"
                             data-current-user-permissions="7" data-is-owner="false">
                            <input class="js-share-email"><button type="button" class="js-share-add">Ajouter</button>
                            <div class="js-share-error"></div><div class="js-share-list"></div>
                        </div>` });
                }
                return Promise.resolve({ data: { id: 'target-id', email: '<script@example.test>', firstName: 'Sam', lastName: 'Test' } });
            }),
            post: vi.fn(() => Promise.resolve({ data: { success: true } }))
        };

        const content = document.createElement('section');
        content.className = 'content';
        content.append(
            document.querySelector('.js-budget-action-confirm-modal'),
            document.querySelector('.js-budget-action-form-modal')
        );
        document.body.appendChild(content);

        await loadScript('budget-actions.js');
        expect(document.querySelector('.js-budget-action-form-modal').parentElement).toBe(document.body);
        button.click();
        await vi.waitFor(() => expect(document.querySelector('.budget-sharing')).not.toBeNull());
        const root = document.querySelector('.budget-sharing');
        const email = root.querySelector('.js-share-email');
        email.value = 'sam@example.test';
        email.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));

        await vi.waitFor(() => expect(root.querySelector('[data-share-user-id="target-id"]')).not.toBeNull());
        const added = root.querySelector('[data-share-user-id="target-id"]');
        expect(added.querySelector('.budget-sharing-person strong').textContent).toBe('Sam Test');
        expect(added.querySelector('[name="Accesses[0].View"]')).toBeNull();
        expect(added.querySelector('[name="Accesses[0].Edit"]').checked).toBe(false);
        expect(document.querySelector('.js-budget-action-form-modal').classList.contains('show')).toBe(true);
        expect(globalThis.axios.post).not.toHaveBeenCalled();
        added.querySelector('.js-share-remove').click();
        expect(root.querySelector('[data-share-user-id="target-id"]')).toBe(added);
        expect(added.classList.contains('is-removed')).toBe(true);
        expect(added.querySelector('.js-share-removed').value).toBe('true');
        expect(added.querySelector('.js-share-pending').hidden).toBe(false);
        added.querySelector('.js-share-undo').click();
        expect(added.classList.contains('is-removed')).toBe(false);
        expect(added.querySelector('.js-share-removed').value).toBe('false');
        added.querySelector('[name="Accesses[0].Edit"][type="checkbox"]').checked = true;

        document.querySelector('.js-budget-action-form-submit').click();

        await vi.waitFor(() => expect(globalThis.axios.post).toHaveBeenCalledTimes(1));
        const [url, formData] = globalThis.axios.post.mock.calls[0];
        expect(url).toBe('/Budget/UpdateAccesses');
        expect(formData).toContain('Accesses%5B0%5D.UserId=target-id');
        expect(formData).toContain('Accesses%5B0%5D.Edit=true');
        expect(formData).toContain('Accesses%5B0%5D.IsRemoved=false');
        expect(reload).toHaveBeenCalledOnce();
        expect(globalThis.axios.get).toHaveBeenLastCalledWith('/Budget/FindShareUser', {
            params: { email: 'sam@example.test', budgetId: '42' }
        });
    });

    it('handles empty, duplicate, and failed budget sharing lookups', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector('.fa-users').closest('button');
        button.dataset.budgetAction = 'share';
        button.dataset.budgetActionForm = '';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetAccessesPartial';
        button.dataset.budgetActionFormTitle = 'Partager le budget';
        globalThis.axios = {
            get: vi.fn((url, options) => {
                if (url.startsWith('/Budget/GetAccessesPartial')) {
                    return Promise.resolve({ data: `
                        <div class="budget-sharing" data-budget-id="42" data-find-user-url="/Budget/FindShareUser"
                             data-lookup-error="Adresse introuvable" data-duplicate-error="Déjà ajouté"
                             data-remove-label="Retirer" data-view-label="Consulter" data-edit-label="Modifier"
                             data-share-label="Partager" data-lock-label="Verrouiller"
                             data-current-user-permissions="7" data-is-owner="false">
                            <input class="js-share-email"><button type="button" class="js-share-add">Ajouter</button>
                            <div class="js-share-error"></div><div class="js-share-list"></div>
                        </div>` });
                }
                if (options.params.email === 'missing@example.test') {
                    return Promise.reject({ response: { status: 404 } });
                }
                return Promise.resolve({ data: { id: 'target-id', email: 'sam@example.test', firstName: 'Sam', lastName: 'Test' } });
            })
        };

        const content = document.createElement('section');
        content.className = 'content';
        content.append(
            document.querySelector('.js-budget-action-confirm-modal'),
            document.querySelector('.js-budget-action-form-modal')
        );
        document.body.appendChild(content);

        await loadScript('budget-actions.js');
        button.click();
        await vi.waitFor(() => expect(document.querySelector('.budget-sharing')).not.toBeNull());

        const root = document.querySelector('.budget-sharing');
        const email = root.querySelector('.js-share-email');
        const add = root.querySelector('.js-share-add');
        add.click();
        expect(globalThis.axios.get).toHaveBeenCalledTimes(1);

        email.value = 'sam@example.test';
        add.click();
        await vi.waitFor(() => expect(root.querySelector('[data-share-user-id="target-id"]')).not.toBeNull());
        email.value = 'sam@example.test';
        add.click();
        await vi.waitFor(() => expect(root.querySelector('.js-share-error').textContent).toBe('Déjà ajouté'));
        expect(root.querySelectorAll('[data-share-user-id="target-id"]')).toHaveLength(1);

        globalThis.axios.get.mockRejectedValueOnce({ response: { status: 409 } });
        email.value = 'existing@example.test';
        add.click();
        await vi.waitFor(() => expect(root.querySelector('.js-share-error').textContent).toBe('Déjà ajouté'));
        expect(root.querySelectorAll('[data-share-user-id]')).toHaveLength(1);

        email.value = 'missing@example.test';
        add.click();
        await vi.waitFor(() => expect(root.querySelector('.js-share-error').textContent).toBe('Adresse introuvable'));
    });

    it('initializes the category select-all checkbox as unchecked when no category is selected', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <div class="budget-categories-form">
                <input type="checkbox" id="select-all-categories">
                <input type="checkbox" name="CategoriesIds" value="1">
                <input type="checkbox" name="CategoriesIds" value="2">
            </div>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector(
            '[data-budget-action="rename"]'
        );

        button.dataset.budgetAction = 'add-category';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetCategoriesPartial';
        button.dataset.budgetActionFormPostUrl = '/Budget/AssociateCategories';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        button.click();

        await shown;

        const selectAll = modal.querySelector('#select-all-categories');

        expect(selectAll.checked).toBe(false);
        expect(selectAll.indeterminate).toBe(false);
    });

    it('initializes the category select-all checkbox as checked when all categories are selected', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <div class="budget-categories-form">
                <input type="checkbox" id="select-all-categories">
                <input type="checkbox" name="CategoriesIds" value="1" checked>
                <input type="checkbox" name="CategoriesIds" value="2" checked>
            </div>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector(
            '[data-budget-action="rename"]'
        );

        button.dataset.budgetAction = 'add-category';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetCategoriesPartial';
        button.dataset.budgetActionFormPostUrl = '/Budget/AssociateCategories';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        button.click();

        await shown;

        const selectAll = modal.querySelector('#select-all-categories');

        expect(selectAll.checked).toBe(true);
        expect(selectAll.indeterminate).toBe(false);
    });

    it('initializes the category select-all checkbox as indeterminate when some categories are selected', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <div class="budget-categories-form">
                <input type="checkbox" id="select-all-categories">
                <input type="checkbox" name="CategoriesIds" value="1" checked>
                <input type="checkbox" name="CategoriesIds" value="2">
            </div>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector(
            '[data-budget-action="rename"]'
        );

        button.dataset.budgetAction = 'add-category';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetCategoriesPartial';
        button.dataset.budgetActionFormPostUrl = '/Budget/AssociateCategories';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        button.click();

        await shown;

        const selectAll = modal.querySelector('#select-all-categories');

        expect(selectAll.checked).toBe(false);
        expect(selectAll.indeterminate).toBe(true);
    });

    it('ignores disabled associated categories when updating the select-all state', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <div class="budget-categories-form">
                <input type="checkbox" id="select-all-categories">
                <input type="checkbox" name="CategoriesIds" value="1" checked disabled>
                <input type="checkbox" name="CategoriesIds" value="2">
                <input type="checkbox" name="CategoriesIds" value="3">
            </div>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector(
            '[data-budget-action="rename"]'
        );

        button.dataset.budgetAction = 'add-category';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetCategoriesPartial';
        button.dataset.budgetActionFormPostUrl = '/Budget/AssociateCategories';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        button.click();

        await shown;

        const selectAll = modal.querySelector('#select-all-categories');
        const availableCategories = modal.querySelectorAll(
            'input[name="CategoriesIds"]:not(:disabled)'
        );

        expect(selectAll.checked).toBe(false);
        expect(selectAll.indeterminate).toBe(false);

        availableCategories.forEach(category => {
            category.checked = true;
        });

        availableCategories[0].dispatchEvent(
            new Event('change', { bubbles: true })
        );

        expect(selectAll.checked).toBe(true);
        expect(selectAll.indeterminate).toBe(false);

        const associatedCategory = modal.querySelector(
            'input[name="CategoriesIds"][disabled]'
        );

        expect(associatedCategory.checked).toBe(true);
    });

    it('selects and deselects all available categories without changing associated categories', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <div class="budget-categories-form">
                <input type="checkbox" id="select-all-categories">
                <input type="checkbox" name="CategoriesIds" value="1" checked disabled>
                <input type="checkbox" name="CategoriesIds" value="2">
                <input type="checkbox" name="CategoriesIds" value="3">
            </div>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector(
            '[data-budget-action="rename"]'
        );

        button.dataset.budgetAction = 'add-category';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetCategoriesPartial';
        button.dataset.budgetActionFormPostUrl = '/Budget/AssociateCategories';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        button.click();

        await shown;

        const selectAll = modal.querySelector('#select-all-categories');
        const availableCategories = modal.querySelectorAll(
            'input[name="CategoriesIds"]:not(:disabled)'
        );
        const associatedCategory = modal.querySelector(
            'input[name="CategoriesIds"][disabled]'
        );

        selectAll.checked = true;
        selectAll.dispatchEvent(
            new Event('change', { bubbles: true })
        );

        availableCategories.forEach(category => {
            expect(category.checked).toBe(true);
        });

        expect(associatedCategory.checked).toBe(true);
        expect(selectAll.indeterminate).toBe(false);

        selectAll.checked = false;
        selectAll.dispatchEvent(
            new Event('change', { bubbles: true })
        );

        availableCategories.forEach(category => {
            expect(category.checked).toBe(false);
        });

        expect(associatedCategory.checked).toBe(true);
        expect(selectAll.checked).toBe(false);
        expect(selectAll.indeterminate).toBe(false);
    });

    it('updates the category select-all state when an individual category changes', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <div class="budget-categories-form">
                <input type="checkbox" id="select-all-categories">
                <input type="checkbox" name="CategoriesIds" value="1">
                <input type="checkbox" name="CategoriesIds" value="2">
            </div>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector(
            '[data-budget-action="rename"]'
        );

        button.dataset.budgetAction = 'add-category';
        button.dataset.budgetActionFormGetUrl = '/Budget/GetCategoriesPartial';
        button.dataset.budgetActionFormPostUrl = '/Budget/AssociateCategories';

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        button.click();

        await shown;

        const selectAll = modal.querySelector('#select-all-categories');
        const categories = modal.querySelectorAll(
            'input[name="CategoriesIds"]:not(:disabled)'
        );

        categories[0].checked = true;
        categories[0].dispatchEvent(
            new Event('change', { bubbles: true })
        );

        expect(selectAll.checked).toBe(false);
        expect(selectAll.indeterminate).toBe(true);

        categories[1].checked = true;
        categories[1].dispatchEvent(
            new Event('change', { bubbles: true })
        );

        expect(selectAll.checked).toBe(true);
        expect(selectAll.indeterminate).toBe(false);

        categories[0].checked = false;
        categories[0].dispatchEvent(
            new Event('change', { bubbles: true })
        );

        expect(selectAll.checked).toBe(false);
        expect(selectAll.indeterminate).toBe(true);
    });

    it('closes the form modal without posting when the user cancels', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="Budget actuel">
                <div class="invalid-feedback"></div>
            `
            })),
            post: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const cancelButton = modal.querySelector(
            '.js-budget-action-form-cancel'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        cancelButton.click();

        await hidden;

        expect(globalThis.axios.post).not.toHaveBeenCalled();
        expect(modal.classList.contains('show')).toBe(false);

        expect(
            modal.querySelector('.js-budget-action-form-content').innerHTML
        ).toBe('');
    });

    it('posts the form data when the user submits a form budget action', async () => {
        const reload = vi.fn();
        vi.stubGlobal('location', { reload });

        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="Nouveau budget">
                <div class="invalid-feedback"></div>
            `
            })),
            post: vi.fn(() => Promise.resolve({
                data: {
                    success: true
                }
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        const submitButton = modal.querySelector(
            '.js-budget-action-form-submit'
        );

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        submitButton.click();

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/Update',
            '__RequestVerificationToken=budget-token&Id=42&Name=Nouveau%20budget'
        );

        await hidden;

        expect(reload).toHaveBeenCalledTimes(1);
        expect(modal.classList.contains('show')).toBe(false);
    });

    it('displays field validation errors when the form action fails', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="">
                <div class="invalid-feedback"></div>
            `
            })),
            post: vi.fn(() => Promise.resolve({
                data: {
                    success: false,
                    invalidControls: [
                        {
                            name: 'Name',
                            text: 'Le nom du budget est obligatoire.'
                        }
                    ],
                    error: null
                }
            }))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        const form = modal.querySelector('.js-budget-action-form');
        const nameInput = form.querySelector('[name="Name"]');
        const submitButton = modal.querySelector(
            '.js-budget-action-form-submit'
        );

        submitButton.click();

        await vi.waitFor(() => {
            expect(nameInput.classList.contains('is-invalid')).toBe(true);
        });

        expect(
            nameInput.nextElementSibling.classList.contains('invalid-feedback')
        ).toBe(true);

        expect(
            nameInput.nextElementSibling.innerHTML
        ).toBe('Le nom du budget est obligatoire.');

        expect(globalThis.Toast.fire).not.toHaveBeenCalled();

        expect(modal.classList.contains('show')).toBe(true);

        expect(nameInput.disabled).toBe(false);
    });

    it('does nothing when a form action has no GET URL', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        delete renameButton.dataset.budgetActionFormGetUrl;

        globalThis.axios = {
            get: vi.fn()
        };

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        renameButton.click();

        expect(globalThis.axios.get).not.toHaveBeenCalled();

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('does nothing when a form action has no budget id', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        delete container.dataset.budgetId;

        globalThis.axios = {
            get: vi.fn()
        };

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        renameButton.click();

        expect(globalThis.axios.get).not.toHaveBeenCalled();

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('displays a generic error when loading the form fails', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.reject(new Error('Network error')))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        renameButton.click();

        await vi.waitFor(() => {
            expect(globalThis.Toast.fire).toHaveBeenCalledTimes(1);
        });

        expect(globalThis.Toast.fire).toHaveBeenCalledWith({
            icon: 'error',
            title: 'Une erreur est survenue'
        });

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('does nothing when a form action has no POST URL', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="Budget actuel">
                <div class="invalid-feedback"></div>
            ` })),
                post: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        delete renameButton.dataset.budgetActionFormPostUrl;

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        modal.querySelector('.js-budget-action-form-submit').click();

        expect(globalThis.axios.post).not.toHaveBeenCalled();

        expect(
            modal.querySelector('[name="Name"]').disabled
        ).toBe(false);
    });

    it('displays general and unmatched validation errors when the form action fails', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="">
                <div class="invalid-feedback"></div>
            ` })),
                post: vi.fn(() => Promise.resolve({
                    data: {
                        success: false,
                        invalidControls: [
                            {
                                name: 'Unknown',
                                text: 'Le champ est invalide.'
                            }
                        ],
                        error: 'Une erreur métier est survenue.'
                    }
                }))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        modal.querySelector('.js-budget-action-form-submit').click();

        await vi.waitFor(() => {
            expect(globalThis.Toast.fire).toHaveBeenCalledTimes(1);
        });

        expect(globalThis.Toast.fire).toHaveBeenCalledWith({
            icon: 'error',
            title: 'Une erreur métier est survenue.<br/>Le champ est invalide.'
        });

        expect(modal.classList.contains('show')).toBe(true);

        expect(
            modal.querySelector('[name="Name"]').disabled
        ).toBe(false);
    });

    it('re-enables the form when the server returns no form errors', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="Budget actuel">
                <div class="invalid-feedback"></div>
            ` })),
                post: vi.fn(() => Promise.resolve({
                    data: {
                        success: false,
                        invalidControls: [],
                        error: null
                    }
                }))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        const nameInput = modal.querySelector('[name="Name"]');

        modal.querySelector('.js-budget-action-form-submit').click();

        await vi.waitFor(() => {
            expect(nameInput.disabled).toBe(false);
        });

        expect(globalThis.Toast.fire).not.toHaveBeenCalled();
        expect(modal.classList.contains('show')).toBe(true);
    });

    it('displays a generic error when posting the form fails', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
                <input type="hidden" name="Id" value="42">
                <input type="text" name="Name" value="Budget actuel">
                <div class="invalid-feedback"></div>
            ` })),
                post: vi.fn(() => Promise.reject(new Error('Network error')))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        const nameInput = modal.querySelector('[name="Name"]');

        modal.querySelector('.js-budget-action-form-submit').click();

        await vi.waitFor(() => {
            expect(globalThis.Toast.fire).toHaveBeenCalledTimes(1);
        });

        expect(globalThis.Toast.fire).toHaveBeenCalledWith({
            icon: 'error',
            title: 'Une erreur est survenue'
        });

        expect(nameInput.disabled).toBe(false);
        expect(modal.classList.contains('show')).toBe(true);
    });

    it('closes the form modal when submitting without a pending form', async () => {
        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        setDimensions(
            document.querySelector('[data-budget-actions]'),
            600
        );

        await loadScript('budget-actions.js');

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        $(modal).modal('show');

        await shown;

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        modal.querySelector('.js-budget-action-form-submit').click();

        await hidden;

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('closes the confirmation modal when confirming without a pending confirmation', async () => {
        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        setDimensions(
            document.querySelector('[data-budget-actions]'),
            600
        );

        await loadScript('budget-actions.js');

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        $(modal).modal('show');

        await shown;

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        modal.querySelector('.js-budget-action-confirm').click();

        await hidden;

        expect(modal.classList.contains('show')).toBe(false);
    });

    it('does nothing when a regular budget action has no budget id', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const actionButton = document.createElement('button');

        actionButton.type = 'button';
        actionButton.dataset.budgetAction = 'lock';

        container.appendChild(actionButton);
        delete container.dataset.budgetId;

        globalThis.axios = {
            post: vi.fn()
        };

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        actionButton.click();

        expect(globalThis.axios.post).not.toHaveBeenCalled();
    });

    it('posts category actions with their category id and keeps cancel as the default focus', async () => {
        globalThis.axios = {
            post: vi.fn().mockResolvedValue({ data: { success: true } })
        };
        vi.stubGlobal('location', { reload: vi.fn() });

        const container = document.querySelector('[data-budget-actions]');
        const category = document.createElement('div');
        category.dataset.categoryId = 'category 7';
        category.innerHTML = '<button type="button" data-budget-action="dissociate-category" data-budget-action-confirm data-budget-action-confirm-title="Dissocier" data-budget-action-confirmation="Confirmer"></button>';
        category.querySelector('button').dataset.budgetActionPostUrl = '/Budget/Dissociate';
        container.appendChild(category);
        setDimensions(container, 700);
        await loadScript('budget-actions.js');

        const modal = document.querySelector('.js-budget-action-confirm-modal');
        const shown = new Promise(resolve => modal.addEventListener('shown.bs.modal', resolve, { once: true }));
        category.querySelector('button').click();
        await shown;

        expect(document.activeElement).toBe(modal.querySelector('.js-budget-action-confirm-cancel'));
        modal.querySelector('.js-budget-action-confirm').click();

        await vi.waitFor(() => expect(globalThis.axios.post).toHaveBeenCalledTimes(1));
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/Dissociate?id=42&categoryId=category%207',
            null,
            { headers: { 'XSRF-TOKEN': 'budget-token' } }
        );
    });

    it('displays action errors returned by the server', async () => {
        globalThis.axios = {
            post: vi.fn(() => Promise.resolve({
                data: {
                    success: false,
                    error: 'Impossible de verrouiller le budget.',
                    invalidControls: [
                        {
                            name: 'Id',
                            text: 'Le budget est invalide.'
                        }
                    ]
                }
            }))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const actionButton = document.createElement('button');

        actionButton.type = 'button';
        actionButton.dataset.budgetAction = 'lock';
        container.appendChild(actionButton);

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        actionButton.click();

        await vi.waitFor(() => {
            expect(globalThis.Toast.fire).toHaveBeenCalledTimes(1);
        });

        expect(globalThis.Toast.fire).toHaveBeenCalledWith({
            icon: 'error',
            title: 'Impossible de verrouiller le budget.<br/>Le budget est invalide.'
        });
    });

    it('redirects to the success URL when a budget action succeeds', async () => {
        globalThis.axios = {
            post: vi.fn(() => Promise.resolve({
                data: {
                    success: true
                }
            }))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        vi.stubGlobal('location', {
            href: ''
        });

        const container = document.querySelector('[data-budget-actions]');
        const deleteButton = container.querySelector(
            '[data-budget-action="delete"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        deleteButton.click();

        await shown;

        const confirmButton = modal.querySelector(
            '.js-budget-action-confirm'
        );

        confirmButton.click();

        await vi.waitFor(() => {
            expect(globalThis.location.href).toBe('/Home/Index');
        });

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/Delete?id=42',
            null,
            { headers: { 'XSRF-TOKEN': 'budget-token' } }
        );
    });

    it('reloads the page when a budget action succeeds without a success URL', async () => {
        globalThis.axios = {
            post: vi.fn(() => Promise.resolve({
                data: {
                    success: true
                }
            }))
        };

        globalThis.Toast = {
            fire: vi.fn()
        };

        vi.stubGlobal('location', {
            href: '',
            reload: vi.fn()
        });

        const container = document.querySelector('[data-budget-actions]');
        const lockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        lockButton.click();

        await shown;

        modal.querySelector('.js-budget-action-confirm').click();

        await vi.waitFor(() => {
            expect(globalThis.location.reload).toHaveBeenCalledTimes(1);
        });

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.post).toHaveBeenCalledWith(
            '/Budget/Lock?id=42',
            null,
            { headers: { 'XSRF-TOKEN': 'budget-token' } }
        );
    });

    it('clears the pending confirmation when the confirmation modal is closed', async () => {
        globalThis.axios = {
            post: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const lockButton = container.querySelector(
            '[data-budget-action="lock"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-confirm-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        lockButton.click();

        await shown;

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        $(modal).modal('hide');

        await hidden;

        modal.querySelector('.js-budget-action-confirm').click();

        expect(globalThis.axios.post).not.toHaveBeenCalled();
        expect(modal.classList.contains('show')).toBe(false);
    });

    it('opens the form modal in readonly mode for a readonly form budget action', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <input type="text" name="Name" value="Budget actuel" readonly>
            `
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const detailsButton = container.querySelector(
            '[data-budget-action="details"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        detailsButton.click();

        expect(globalThis.axios.get).toHaveBeenCalledTimes(1);
        expect(globalThis.axios.get).toHaveBeenCalledWith(
            '/Budget/GetDetailsPartial?id=42'
        );

        await shown;

        expect(modal.classList.contains('show')).toBe(true);

        expect(
            modal.querySelector('.modal-title').textContent
        ).toBe('Détails du budget');

        expect(
            modal.querySelector('[name="Id"]').value
        ).toBe('42');

        expect(
            modal.querySelector('[name="Name"]').value
        ).toBe('Budget actuel');

        expect(
            modal.querySelector('.js-budget-action-form-submit').hidden
        ).toBe(true);

        expect(
            modal.querySelector('.js-budget-action-form-cancel').hidden
        ).toBe(true);

        expect(
            modal.querySelector('.js-budget-action-form-close').hidden
        ).toBe(false);
    });

    it('closes the readonly form modal without posting', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <input type="text" name="Name" value="Budget actuel" readonly>
            `
            })),
            post: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const detailsButton = container.querySelector(
            '[data-budget-action="details"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        detailsButton.click();

        await shown;

        const closeButton = modal.querySelector(
            '.js-budget-action-form-close'
        );

        const hidden = new Promise(resolve => {
            modal.addEventListener('hidden.bs.modal', resolve, {
                once: true
            });
        });

        closeButton.click();

        await hidden;

        expect(globalThis.axios.post).not.toHaveBeenCalled();
        expect(modal.classList.contains('show')).toBe(false);

        expect(
            modal.querySelector('.js-budget-action-form-content').innerHTML
        ).toBe('');
    });

    it('focuses the first visible enabled input when the form modal is shown', async () => {
        const container = document.querySelector('[data-budget-actions]');
        const button = container.querySelector(
            '[data-budget-action="rename"]'
        );

        globalThis.axios = {
            get: vi.fn(() =>
                Promise.resolve({
                    data: `
                    <form class="js-budget-action-form">
                        <div class="js-budget-action-form-content">
                            <input name="Id" type="hidden" value="42">
                            <input name="First" type="text" value="Premier">
                            <input name="Second" type="text" value="Second">
                        </div>
                    </form>
                `
                })
            ),
            post: vi.fn()
        };

        setDimensions(container, 1000);

        const originalOffsetWidth = Object.getOwnPropertyDescriptor(
            HTMLElement.prototype,
            'offsetWidth'
        );
        const originalOffsetHeight = Object.getOwnPropertyDescriptor(
            HTMLElement.prototype,
            'offsetHeight'
        );

        Object.defineProperty(HTMLElement.prototype, 'offsetWidth', {
            configurable: true,
            get() {
                return this.matches('input[type="hidden"]') ? 0 : 100;
            }
        });

        Object.defineProperty(HTMLElement.prototype, 'offsetHeight', {
            configurable: true,
            get() {
                return this.matches('input[type="hidden"]') ? 0 : 20;
            }
        });

        try {
            await loadScript('budget-actions.js');

            const shown = new Promise(resolve => {
                $('.js-budget-action-form-modal').one(
                    'shown.bs.modal',
                    resolve
                );
            });

            button.click();

            await shown;

            const modal = document.querySelector(
                '.js-budget-action-form-modal'
            );

            const firstInput = modal.querySelector('[name="First"]');
            const secondInput = modal.querySelector('[name="Second"]');

            expect(document.activeElement).toBe(firstInput);
            expect(document.activeElement).not.toBe(secondInput);
        }
        finally {
            if (originalOffsetWidth) {
                Object.defineProperty(
                    HTMLElement.prototype,
                    'offsetWidth',
                    originalOffsetWidth
                );
            }
            else {
                delete HTMLElement.prototype.offsetWidth;
            }

            if (originalOffsetHeight) {
                Object.defineProperty(
                    HTMLElement.prototype,
                    'offsetHeight',
                    originalOffsetHeight
                );
            }
            else {
                delete HTMLElement.prototype.offsetHeight;
            }
        }
    });

    it('submits the form when Enter is pressed in a form input', async () => {
        const reload = vi.fn();
        vi.stubGlobal('location', { reload });

        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <input type="text" name="Name" value="Budget actuel">
            `
            })),
            post: vi.fn(() => Promise.resolve({
                data: {
                    success: true
                }
            }))
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        const input = modal.querySelector('[name="Name"]');

        input.dispatchEvent(
            new KeyboardEvent('keydown', {
                key: 'Enter',
                bubbles: true,
                cancelable: true
            })
        );

        expect(globalThis.axios.post).toHaveBeenCalledTimes(1);
        await vi.waitFor(() => {
            expect(reload).toHaveBeenCalledTimes(1);
        });
    });

    it('does not submit the form when Enter is pressed in a textarea', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <textarea name="Description">Description</textarea>
            `
            })),
            post: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        modal.querySelector('[name="Description"]').dispatchEvent(
            new KeyboardEvent('keydown', {
                key: 'Enter',
                bubbles: true,
                cancelable: true
            })
        );

        expect(globalThis.axios.post).not.toHaveBeenCalled();
    });

    it('does not submit the form when another key is pressed in a form input', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <input type="text" name="Name" value="Budget actuel">
            `
            })),
            post: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const renameButton = container.querySelector(
            '[data-budget-action="rename"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        renameButton.click();

        await shown;

        modal.querySelector('[name="Name"]').dispatchEvent(
            new KeyboardEvent('keydown', {
                key: 'Tab',
                bubbles: true,
                cancelable: true
            })
        );

        expect(globalThis.axios.post).not.toHaveBeenCalled();
    });

    it('does not submit the readonly form when Enter is pressed', async () => {
        globalThis.axios = {
            get: vi.fn(() => Promise.resolve({
                data: `
            <input type="hidden" name="Id" value="42">
            <input type="text" name="Name" value="Budget actuel" readonly>
            `
            })),
            post: vi.fn()
        };

        const container = document.querySelector('[data-budget-actions]');
        const detailsButton = container.querySelector(
            '[data-budget-action="details"]'
        );

        setDimensions(container, 700);

        await loadScript('budget-actions.js');

        const modal = document.querySelector(
            '.js-budget-action-form-modal'
        );

        const shown = new Promise(resolve => {
            modal.addEventListener('shown.bs.modal', resolve, {
                once: true
            });
        });

        detailsButton.click();

        await shown;

        modal.querySelector('[name="Name"]').dispatchEvent(
            new KeyboardEvent('keydown', {
                key: 'Enter',
                bubbles: true,
                cancelable: true
            })
        );

        expect(globalThis.axios.post).not.toHaveBeenCalled();
    });

});
