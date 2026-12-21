import { initializeShareManagement } from './budget-sharing.js';
import { initializeOwnershipTransfer } from './budget-ownership-transfer.js';

(function () {
    const containers = document.querySelectorAll('[data-budget-actions]');

    if (containers.length === 0) {
        return;
    }

    const movedActions = new WeakMap();

    const confirmModal = $('.js-budget-action-confirm-modal');
    const confirmButton = confirmModal.find('.js-budget-action-confirm');
    const confirmCancelButton = confirmModal.find('.js-budget-action-confirm-cancel');
    const formModal = $('.js-budget-action-form-modal');
    const formModalForm = formModal.find('.js-budget-action-form');
    const formModalContent = formModal.find('.js-budget-action-form-content');
    const formSaveButton = formModal.find('.js-budget-action-form-submit');
    const formCancelButton = formModal.find('.js-budget-action-form-cancel');
    const formCloseButton = formModal.find('.js-budget-action-form-close');
    const saveLabel = formSaveButton.text();
    const cancelLabel = formCancelButton.text();

    // Keep Bootstrap modals outside the mobile content stacking context.
    confirmModal.appendTo(document.body);
    formModal.appendTo(document.body);

    let pendingConfirmation = null;
    let pendingForm = null;
    let formVersion = 0;

    function showConfirmation(container, button) {
        pendingConfirmation = {
            container: container,
            action: button.dataset.budgetAction,
            button: button
        };

        confirmModal.find('.modal-title').text(
            button.dataset.budgetActionConfirmTitle
        );

        const body = confirmModal.find('.modal-body');
        if (button.dataset.budgetActionConfirmationText !== undefined) {
            body.text(button.dataset.budgetActionConfirmationText);
        }
        else {
            body.html(button.dataset.budgetActionConfirmation);
        }

        confirmModal.modal('show');
    }

    function showForm(container, button) {
        const url = button.dataset.budgetActionFormGetUrl;
        if (!url) {
            return;
        }

        const budgetId = container.dataset.budgetId;
        if (!budgetId) {
            return;
        }

        const version = ++formVersion;
        const isReadonly = button.hasAttribute('data-budget-action-form-readonly');

        formSaveButton.prop('hidden', isReadonly);
        formCancelButton.prop('hidden', isReadonly);
        formCloseButton.prop('hidden', !isReadonly);

        if (isReadonly) {
            pendingForm = null;
        }
        else {
            pendingForm = {
                container: container,
                button: button
            };
        }

        formModal.find('.modal-title').text(
            button.dataset.budgetActionFormTitle
        );

        formModalContent.empty();

        axios.get(url + actionQuery(budgetId, button))
            .then(function (response) {
                if (version !== formVersion) return;
                formModalContent.html(response.data);
                function lookupError(failure, conflict, missing) {
                    if (failure?.request && !failure.response) return container.dataset.networkError;
                    switch (failure?.response?.status) {
                        case 409: return conflict;
                        case 404: return missing;
                        case 403: return container.dataset.accessDenied;
                        default: return container.dataset.budgetActionError;
                    }
                }
                initializeShareManagement(formModalContent, formSaveButton, lookupError);
                initializeOwnershipTransfer(formModalContent, formSaveButton, formCancelButton, cancelLabel, lookupError);
                initializeCategoriesSelection();
                initializeTransactionForm();
                formModal.modal('show');
            })
            .catch(function () {
                if (version !== formVersion) return;
                pendingForm = null;
                Toast.fire({
                    icon: 'error',
                    title: container.dataset.budgetActionError
                });
            });
    }

    function initializeTransactionForm() {
        const form = formModalContent.find('[data-transaction-form]');
        if (!form.length) return;
        if (form.find('[data-transaction-no-accounts]').length) {
            formSaveButton.prop('disabled', true);
            return;
        }

        const method = form.find('[name="Method"]');
        if (!method.length) return;
        const methodField = form.find('[data-transaction-method-field]');
        const account = form.find('[name="AccountId"]');
        const type = form.find('[name="Type"]');
        const accountLabel = form.find('label[for="AccountId"]');
        const transferField = form.find('[data-transaction-transfer-account]');
        const transferLabel = transferField.find('label');
        const transferAccount = transferField.find('select');
        const labels = form[0].dataset;
        const emptyTransferAccount = transferAccount.find('option[value=""]');
        let previousMethod = method.val();
        let wasInternalTransfer = false;

        function updateTransferAccount() {
            const transactionType = type.val() || labels.type;
            const isInternalTransfer = transactionType === labels.internalTransferType;
            if (isInternalTransfer && !wasInternalTransfer) {
                previousMethod = method.val();
                method.val(labels.transferMethod);
            } else if (!isInternalTransfer && wasInternalTransfer) {
                method.val(previousMethod);
            }
            wasInternalTransfer = isInternalTransfer;
            methodField.prop('hidden', isInternalTransfer);
            emptyTransferAccount.text(isInternalTransfer ? labels.selectAccountLabel : labels.externalAccountLabel);
            transferAccount.attr('aria-required', isInternalTransfer ? 'true' : null);

            const isTransfer = method.val() === labels.transferMethod;
            const sourceId = account.val() || labels.accountId;
            transferField.prop('hidden', !isTransfer);
            transferAccount.prop('disabled', !isTransfer);
            if (sourceId && transferAccount.val() === sourceId) transferAccount.val('');
            transferAccount.find('option').each(function () {
                this.disabled = this.value !== '' && this.value === sourceId;
            });

            const isExternalIncome = isTransfer && transactionType === labels.incomeType && !transferAccount.val();
            accountLabel.text(isExternalIncome ? labels.destinationLabel : isTransfer ? labels.originLabel : labels.accountLabel);
            transferLabel.text(isExternalIncome ? labels.originLabel : labels.destinationLabel);
        }

        method.add(account).add(type).add(transferAccount).on('change', updateTransferAccount);
        updateTransferAccount();
    }

    function initializeCategoriesSelection() {
        const selectAll = formModalContent.find('#select-all-categories');
        const categories = formModalContent.find(
            'input[name="CategoriesIds"]:not(:disabled)'
        );

        if (selectAll.length === 0) {
            return;
        }

        function updateSelectAllState() {
            const selectedCount = categories.filter(':checked').length;

            selectAll.prop('checked', categories.length > 0 && selectedCount === categories.length);
            selectAll.prop(
                'indeterminate',
                selectedCount > 0 && selectedCount < categories.length
            );
        }

        selectAll.on('change', function () {
            categories.prop('checked', this.checked);
            updateSelectAllState();
        });

        categories.on('change', function () {
            updateSelectAllState();
        });

        updateSelectAllState();
    }

    function postBudgetActionForm(container, button) {
        const url = button.dataset.budgetActionFormPostUrl;

        if (!url) {
            return;
        }

        const formData = formModalForm.serialize();

        const transfer = formModalContent.find('.budget-transfer');
        if (transfer.length && transfer[0].dataset.transferStep !== 'confirm') return;
        if (formSaveButton.prop('disabled')) return;
        const version = formVersion;
        const enabled = formModalContent.find(':input:enabled').add(formSaveButton).add(formCancelButton);
        enabled.prop('disabled', true);

        axios.post(url, formData)
            .then(function (response) {
                if (version !== formVersion) return;
                if (response.data.success === false) {
                    const unmatchedErrors = validateForm(
                        formModalForm,
                        response.data.invalidControls
                    );

                    const errors = [];

                    if (response.data.error) {
                        errors.push(response.data.error);
                    }

                    errors.push(...unmatchedErrors.map(textToHtml));

                    if (errors.length > 0) {
                        Toast.fire({
                            icon: 'error',
                            title: errors.join('<br/>')
                        });
                    }

                    enabled.prop('disabled', false);

                    return;
                }

                formModal.modal('hide');
                location.reload();
            })
            .catch(function () {
                if (version !== formVersion) return;
                enabled.prop('disabled', false);

                Toast.fire({
                    icon: 'error',
                    title: container.dataset.budgetActionError
                });
            });
    }

    function actionQuery(budgetId, button) {
        const query = '?id=' + encodeURIComponent(budgetId);
        const transactionId = button?.closest('[data-transaction-id]')?.dataset.transactionId;
        if (transactionId) return query + '&transactionId=' + encodeURIComponent(transactionId);

        const categoryId = button?.closest('[data-category-id]')?.dataset.categoryId;
        return categoryId ? query + '&categoryId=' + encodeURIComponent(categoryId) : query;
    }

    function postBudgetAction(container, action, button = null) {
        const budgetId = container.dataset.budgetId;
        const url = button?.dataset.budgetActionPostUrl || container.dataset[`${action}Url`];

        if (!budgetId || !url) {
            return;
        }


        const token = $('input[name="__RequestVerificationToken"]').first().val();
        axios.post(url + actionQuery(budgetId, button), null, {
            headers: { 'XSRF-TOKEN': token }
        })
            .then(function (response) {
                if (response.data.success === false) {
                    var errors = [];
                    if (response.data.error)
                        errors.push(response.data.error);
                    if (response.data.invalidControls) {
                        response.data.invalidControls.forEach(function (invalidControl) {
                            errors.push(textToHtml(invalidControl.text));
                        });
                    }
                    Toast.fire({
                        icon: 'error',
                        title: errors.join('<br/>')
                    });

                    return;
                }

                const successUrl = button?.dataset.budgetActionSuccessUrl;
                if (successUrl) {
                    location.href = successUrl;
                    return;
                }
                location.reload();
            })
            .catch(function () {
                Toast.fire({
                    icon: 'error',
                    title: container.dataset.budgetActionError
                });
            });
    }

    function initializeBudgetActions(actionRoot, container = actionRoot) {
        actionRoot.addEventListener('click', function (event) {
            const button = event.target.closest('[data-budget-action]');
            if (!button) return;

            event.preventDefault();

            const blockedMessage = button.dataset.budgetActionBlockedMessage;
            if (blockedMessage) {
                Toast.fire({ icon: 'error', titleText: blockedMessage });
                return;
            }

            if (button.hasAttribute('data-budget-action-confirm')) {
                showConfirmation(container, button);
                return;
            }

            if (button.hasAttribute('data-budget-action-form')) {
                showForm(container, button);
                return;
            }

            postBudgetAction(container, button.dataset.budgetAction, button);
        });
    }

    function getActions(container) {
        return Array.from(container.querySelectorAll(':scope > .budget-action'));
    }

    function getOverflow(container) {
        return container.querySelector('[data-budget-actions-overflow]');
    }

    function getOverflowWidth(overflow) {
        const button = overflow.querySelector(':scope > .dropdown-toggle');

        if (!button) {
            return 0;
        }

        return button.getBoundingClientRect().width;
    }

    function getMenu(container) {
        return container.querySelector('[data-budget-actions-menu]');
    }

    function getPriority(action) {
        return Number.parseInt(action.dataset.actionPriority ?? '0', 10);
    }

    function isOverflowing(container, overflow = null) {
        const actions = getActions(container);

        if (actions.length === 0) {
            return false;
        }

        const gap = Number.parseFloat(getComputedStyle(container).columnGap) || 0;

        const actionsWidth = actions.reduce((total, action) => {
            return total + action.getBoundingClientRect().width;
        }, 0);

        const gaps = Math.max(actions.length - 1, 0) * gap;

        let requiredWidth = actionsWidth + gaps;

        if (overflow) {
            const overflowWidth = getOverflowWidth(overflow);

            if (overflowWidth > 0) {
                requiredWidth += gap + overflowWidth;
            }
        }

        return requiredWidth > container.clientWidth;
    }

    function resetState(container, menu, overflow) {
        const moved = movedActions.get(container);
        if (moved) {
            // A following sibling may also have moved. Restore it first.
            for (const { action, button, originalClassName, nextSibling } of moved.reverse()) {
                button.className = originalClassName;
                container.insertBefore(action, nextSibling);
            }
            movedActions.delete(container);
        }
        menu?.replaceChildren();

        container.classList.remove('budget-actions-icons-only');

        getActions(container).forEach(action => {
            const label = action.querySelector('.budget-action-label');

            if (label) {
                label.style.removeProperty('display');
            }
        });

        if (overflow) {
            overflow.hidden = true;
        }
    }

    function moveToOverflow(action, menu, overflow, moved) {
        const button = action.querySelector('button');
        if (!button) return;

        moved.push({ action, button, originalClassName: button.className, nextSibling: action.nextSibling });
        const item = document.createElement('li');
        item.appendChild(action);
        button.className = 'dropdown-item';
        menu.appendChild(item);
        overflow.hidden = false;
    }

    function apply(container) {
        const overflow = getOverflow(container);
        const menu = getMenu(container);
        resetState(container, menu, overflow);

        if (!isOverflowing(container)) return;

        container.classList.add('budget-actions-icons-only');
        if (!isOverflowing(container) || !overflow || !menu) return;

        const moved = [];
        movedActions.set(container, moved);
        const sortedActions = getActions(container)
            .sort((a, b) => getPriority(a) - getPriority(b));

        for (const action of sortedActions) {
            moveToOverflow(action, menu, overflow, moved);

            if (!isOverflowing(container, overflow)) {
                break;
            }
        }
    }

    function scheduleApply(container) {
        window.requestAnimationFrame(() => {
            apply(container);
        });
    }

    containers.forEach(container => {
        initializeBudgetActions(container);
        scheduleApply(container);
        const navbar = container.closest('.navbar');
        if (navbar && window.ResizeObserver) {
            new ResizeObserver(() => scheduleApply(container)).observe(navbar);
        }
    });

    const cardActions = document.querySelector('[data-budget-card-actions]');
    if (cardActions) initializeBudgetActions(cardActions, containers[0]);

    document.fonts?.ready.then(() => containers.forEach(scheduleApply));

    let resizePending = false;

    window.addEventListener('resize', () => {
        if (resizePending) {
            return;
        }

        resizePending = true;
        window.requestAnimationFrame(() => {
            resizePending = false;
            containers.forEach(container => {
                apply(container);
            });
        });
    });

    confirmButton.on('click', function (event) {
        event.preventDefault();

        if (!pendingConfirmation) {
            confirmModal.modal('hide');
            return;
        }

        const confirmation = pendingConfirmation;

        confirmButton.prop('disabled', true);
        confirmCancelButton.prop('disabled', true);

        postBudgetAction(
            confirmation.container,
            confirmation.action,
            confirmation.button
        );

        confirmModal.modal('hide');
    });
    confirmCancelButton.on('click', function (event) {
        event.preventDefault();

        pendingConfirmation = null;
        confirmModal.modal('hide');
    });
    confirmModal.on('hidden.bs.modal', function () {
        pendingConfirmation = null;
        confirmButton.prop('disabled', false);
        confirmCancelButton.prop('disabled', false);
    });
    confirmModal.on('shown.bs.modal', function () {
        const action = pendingConfirmation?.action;
        const defaultButton = action === 'dissociate-category' || action === 'delete-transaction' ? confirmCancelButton : confirmButton;
        defaultButton.trigger('focus');
    });

    formSaveButton.on('click', function (event) {
        event.preventDefault();

        if (!pendingForm) {
            formModal.modal('hide');
            return;
        }

        const transfer = formModalContent.find('.budget-transfer');
        if (transfer.length && transfer[0].dataset.transferStep === 'select') {
            transfer[0].dispatchEvent(new Event('transfer-next'));
            return;
        }

        postBudgetActionForm(
            pendingForm.container,
            pendingForm.button
        );
    });
    formCancelButton.on('click', function (event) {
        event.preventDefault();
        const transfer = formModalContent.find('.budget-transfer');
        if (transfer.length && transfer[0].dataset.transferStep === 'confirm') {
            transfer[0].dispatchEvent(new Event('transfer-back'));
            return;
        }
        formModal.modal('hide');
    });
    formCloseButton.on('click', function (event) {
        event.preventDefault();
        formModal.modal('hide');
    });
    formModal.on('hidden.bs.modal', function () {
        formVersion++;
        formSaveButton.text(saveLabel).prop('disabled', false);
        formCancelButton.text(cancelLabel).prop('disabled', false);
        pendingForm = null;
        formModalContent.empty();
    });
    formModal.on('shown.bs.modal', function () {
        $('input:visible:enabled:first', this).trigger('focus');
    });
    formModalForm.on('keydown', ':input', function (event) {
        if (event.key !== 'Enter') {
            return;
        }

        if ($(this).is('.js-share-email')) {
            event.preventDefault();
            formModalContent.find('.js-share-add').trigger('click');
            return;
        }

        if ($(this).is('.js-transfer-email, .js-transfer-find')) {
            event.preventDefault();
            formModalContent.find('.js-transfer-find').trigger('click');
            return;
        }

        if ($(this).is('textarea')) {
            return;
        }

        event.preventDefault();

        if (!formSaveButton.prop('disabled') && !formSaveButton.prop('hidden')) {
            formSaveButton.trigger('click');
        }
    });

})();
