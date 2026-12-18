(function () {
    const containers = document.querySelectorAll('[data-budget-actions]');

    if (containers.length === 0) {
        return;
    }

    const states = new WeakMap();

    const confirmModal = $('.js-budget-action-confirm-modal');
    const confirmButton = confirmModal.find('.js-budget-action-confirm');
    const confirmCancelButton = confirmModal.find('.js-budget-action-confirm-cancel');
    const formModal = $('.js-budget-action-form-modal');
    const formModalForm = formModal.find('.js-budget-action-form');
    const formModalContent = formModal.find('.js-budget-action-form-content');
    const formSaveButton = formModal.find('.js-budget-action-form-submit');
    const formCancelButton = formModal.find('.js-budget-action-form-cancel');
    const formCloseButton = formModal.find('.js-budget-action-form-close');

    // Keep Bootstrap modals outside the mobile content stacking context.
    confirmModal.appendTo(document.body);
    formModal.appendTo(document.body);

    let pendingConfirmation = null;
    let pendingForm = null;

    function showConfirmation(container, button) {
        pendingConfirmation = {
            container: container,
            action: button.dataset.budgetAction,
            button: button
        };

        confirmModal.find('.modal-title').text(
            button.dataset.budgetActionConfirmTitle
        );

        confirmModal.find('.modal-body').html(
            button.dataset.budgetActionConfirmation
        );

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

        axios.get(url + '?id=' + encodeURIComponent(budgetId))
            .then(function (response) {
                formModalContent.html(response.data);
                initializeShareManagement();
                initializeCategoriesSelection();
                formModal.modal('show');
            })
            .catch(function () {
                pendingForm = null;
                Toast.fire({
                    icon: 'error',
                    title: container.dataset.budgetActionError
                });
            });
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

    function initializeShareManagement() {
        const sharing = formModalContent.find('.budget-sharing');
        if (sharing.length === 0) return;

        const root = sharing[0];
        const list = root.querySelector('.js-share-list');
        const emailInput = root.querySelector('.js-share-email');
        const addButton = root.querySelector('.js-share-add');
        const error = root.querySelector('.js-share-error');
        const permissions = Number.parseInt(root.dataset.currentUserPermissions ?? '0', 10);
        const isOwner = root.dataset.isOwner === 'true';
        const userIds = new Set(Array.from(list.querySelectorAll('[data-share-user-id]')).map(row => row.dataset.shareUserId));

        function addHidden(row, name, value) {
            const input = document.createElement('input');
            input.type = 'hidden';
            input.name = name;
            input.value = value;
            row.appendChild(input);
            return input;
        }

        function addPerson(user) {
            if (userIds.has(user.id)) {
                error.textContent = root.dataset.duplicateError;
                error.classList.add('d-block');
                return;
            }
            const index = list.querySelectorAll('[data-share-user-id]').length;
            const row = document.createElement('div');
            row.className = 'budget-sharing-entry';
            row.dataset.shareUserId = user.id;
            addHidden(row, `Accesses[${index}].UserId`, user.id);
            addHidden(row, `Accesses[${index}].Email`, user.email);
            addHidden(row, `Accesses[${index}].DisplayName`, `${user.firstName} ${user.lastName}`.trim());
            addHidden(row, `Accesses[${index}].IsOwner`, 'false');
            addHidden(row, `Accesses[${index}].CanManage`, 'true');
            addHidden(row, `Accesses[${index}].IsRemoved`, 'false').className = 'js-share-removed';

            const person = document.createElement('div');
            person.className = 'budget-sharing-person';
            const name = document.createElement('strong');
            name.textContent = `${user.firstName} ${user.lastName}`.trim() || user.email;
            const email = document.createElement('div');
            email.className = 'small text-muted';
            email.textContent = user.email;
            person.append(name, email);

            const options = document.createElement('div');
            options.className = 'budget-sharing-permissions';
            const view = document.createElement('label');
            view.innerHTML = '<input type="checkbox" checked disabled> ' + root.dataset.viewLabel;
            options.appendChild(view);
            [['Edit', 2, root.dataset.editLabel], ['Share', 4, root.dataset.shareLabel], ['Lock', 8, root.dataset.lockLabel]]
                .forEach(([field, bit, label]) => {
                    const wrapper = document.createElement('label');
                    const checkbox = document.createElement('input');
                    checkbox.type = 'checkbox';
                    checkbox.name = `Accesses[${index}].${field}`;
                    checkbox.value = 'true';
                    checkbox.checked = false;
                    checkbox.disabled = field === 'Share' ? !isOwner : (permissions & bit) !== bit;
                    const fallback = document.createElement('input');
                    fallback.type = 'hidden';
                    fallback.name = `Accesses[${index}].${field}`;
                    fallback.value = 'false';
                    wrapper.append(checkbox, fallback, document.createTextNode(` ${label}`));
                    options.appendChild(wrapper);
                });
            const remove = document.createElement('button');
            remove.type = 'button';
            remove.className = 'btn btn-sm btn-outline-danger js-share-remove';
            remove.textContent = root.dataset.removeLabel;
            options.appendChild(remove);
            const pending = document.createElement('div');
            pending.className = 'budget-sharing-pending js-share-pending';
            pending.hidden = true;
            const pendingText = document.createElement('span');
            pendingText.textContent = root.dataset.pendingRemovalLabel;
            const undo = document.createElement('button');
            undo.type = 'button';
            undo.className = 'btn btn-sm btn-outline-secondary js-share-undo';
            undo.textContent = root.dataset.undoRemovalLabel;
            pending.append(pendingText, undo);
            row.append(person, options, pending);
            list.appendChild(row);
            userIds.add(user.id);
        }

        addButton.addEventListener('click', function () {
            const email = emailInput.value.trim();
            error.textContent = '';
            error.classList.remove('d-block');
            if (!email) return;
            addButton.disabled = true;
            axios.get(root.dataset.findUserUrl, { params: { email, budgetId: root.dataset.budgetId } })
                .then(response => {
                    addPerson(response.data);
                    emailInput.value = '';
                    emailInput.focus();
                })
                .catch(function () {
                    error.textContent = root.dataset.lookupError;
                    error.classList.add('d-block');
                })
                .finally(() => { addButton.disabled = false; });
        });

        list.addEventListener('click', event => {
            const button = event.target.closest('.js-share-remove, .js-share-undo');
            if (!button) return;
            const row = button.closest('[data-share-user-id]');
            const isUndo = button.classList.contains('js-share-undo');
            row.querySelector('.js-share-removed').value = isUndo ? 'false' : 'true';
            row.classList.toggle('is-removed', !isUndo);
            row.querySelector('.js-share-pending').hidden = isUndo;
            row.querySelector('.budget-sharing-permissions').hidden = !isUndo;
        });
    }

    function postBudgetActionForm(container, button) {
        const url = button.dataset.budgetActionFormPostUrl;

        if (!url) {
            return;
        }

        const formData = formModalForm.serialize();

        formModalForm.find(':input').prop('disabled', true);

        axios.post(url, formData)
            .then(function (response) {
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

                    formModalForm.find(':input').prop('disabled', false);

                    return;
                }

                formModal.modal('hide');
                location.reload();
            })
            .catch(function () {
                formModalForm.find(':input').prop('disabled', false);

                Toast.fire({
                    icon: 'error',
                    title: container.dataset.budgetActionError
                });
            });
    }

    function postBudgetAction(container, action, button = null) {
        const budgetId = container.dataset.budgetId;
        const url = container.dataset[`${action}Url`];

        if (!budgetId || !url) {
            return;
        }


        const token = $('input[name="__RequestVerificationToken"]').first().val();
        axios.post(url + '?id=' + encodeURIComponent(budgetId), null, {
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

    function initializeBudgetActions(container) {
        container.addEventListener('click', function (event) {
            const button = event.target.closest('[data-budget-action]');
            if (!button) return;

            event.preventDefault();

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

    function getOverflowWidth(container) {
        const overflow = getOverflow(container);

        if (!overflow) {
            return 0;
        }

        const button = overflow.querySelector('button');

        if (!button) {
            return 0;
        }

        const wasHidden = overflow.hidden;

        if (wasHidden) {
            overflow.hidden = false;
        }

        const width = button.getBoundingClientRect().width;

        if (wasHidden) {
            overflow.hidden = true;
        }

        return width;
    }

    function getMenu(container) {
        return container.querySelector('[data-budget-actions-menu]');
    }

    function getPriority(action) {
        return Number.parseInt(action.dataset.actionPriority ?? '0', 10);
    }

    function isOverflowing(container, includeOverflow = false) {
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

        if (includeOverflow) {
            const overflowWidth = getOverflowWidth(container);

            if (overflowWidth > 0) {
                requiredWidth += gap + overflowWidth;
            }
        }

        return requiredWidth > container.clientWidth;
    }

    function getState(container) {
        let state = states.get(container);

        if (!state) {
            state = {
                actions: new Map(),
                buttonClasses: new WeakMap()
            };

            states.set(container, state);
        }

        return state;
    }

    function rememberActions(container) {
        const state = getState(container);

        getActions(container).forEach((action, index) => {
            if (!state.actions.has(action)) {
                state.actions.set(action, index);
            }

            const button = action.querySelector('button');

            if (button && !state.buttonClasses.has(button)) {
                state.buttonClasses.set(button, button.className);
            }
        });
    }

    function restoreActions(container) {
        const state = getState(container);
        const menu = getMenu(container);
        const overflow = getOverflow(container);

        if (!menu || !overflow) {
            return;
        }

        const menuItems = Array.from(menu.querySelectorAll(':scope > li'));

        menuItems.forEach(item => {
            const action = item.querySelector(':scope > .budget-action');

            if (!action) {
                item.remove();
                return;
            }

            const button = action.querySelector('button');

            if (button) {
                const originalClassName = state.buttonClasses.get(button);

                if (originalClassName !== undefined) {
                    button.className = originalClassName;
                }
            }

            item.remove();
        });

        const actions = Array.from(state.actions.keys())
            .sort((a, b) => state.actions.get(a) - state.actions.get(b));

        actions.forEach(action => {
            if (action.parentElement !== container) {
                container.insertBefore(action, overflow);
            }
        });
    }

    function resetState(container) {
        restoreActions(container);

        container.classList.remove('budget-actions-icons-only');

        getActions(container).forEach(action => {
            const label = action.querySelector('.budget-action-label');

            if (label) {
                label.style.removeProperty('display');
            }
        });

        const overflow = getOverflow(container);

        if (overflow) {
            overflow.hidden = true;
        }
    }

    function moveToOverflow(container, action) {
        const state = getState(container);
        const menu = getMenu(container);
        const overflow = getOverflow(container);
        const button = action.querySelector('button');

        if (!menu || !overflow || !button) {
            return;
        }

        const item = document.createElement('li');
        item.appendChild(action);

        const originalClassName = state.buttonClasses.get(button);

        if (originalClassName !== undefined) {
            button.className = 'dropdown-item';
        }

        menu.appendChild(item);
        overflow.hidden = false;
    }

    function apply(container) {
        rememberActions(container);
        resetState(container);

        const actions = getActions(container);

        if (actions.length === 0 || !isOverflowing(container)) {
            return;
        }

        container.classList.add('budget-actions-icons-only');

        if (!isOverflowing(container)) {
            return;
        }

        const overflow = getOverflow(container);
        const menu = getMenu(container);

        if (!overflow || !menu) {
            return;
        }

        const sortedActions = [...actions]
            .sort((a, b) => getPriority(a) - getPriority(b));

        for (const action of sortedActions) {
            moveToOverflow(container, action);

            if (!isOverflowing(container, true)) {
                break;
            }
        }

        if (menu.children.length === 0) {
            overflow.hidden = true;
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
    });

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
        confirmButton.trigger('focus');
    });

    formSaveButton.on('click', function (event) {
        event.preventDefault();

        if (!pendingForm) {
            formModal.modal('hide');
            return;
        }

        postBudgetActionForm(
            pendingForm.container,
            pendingForm.button
        );
    });
    formCancelButton.on('click', function (event) {
        event.preventDefault();
        formModal.modal('hide');
    });
    formCloseButton.on('click', function (event) {
        event.preventDefault();
        formModal.modal('hide');
    });
    formModal.on('hidden.bs.modal', function () {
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

        if ($(this).is('textarea')) {
            return;
        }

        event.preventDefault();

        if (!formSaveButton.prop('disabled') && !formSaveButton.prop('hidden')) {
            formSaveButton.trigger('click');
        }
    });

})();
