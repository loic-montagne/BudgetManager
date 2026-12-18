export function initializeShareManagement(formModalContent, formSaveButton, lookupError) {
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
        addHidden(row, 'Accesses.Index', index);
        addHidden(row, `Accesses[${index}].UserId`, user.id);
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
        updateCount();
    }


    function updateCount() {
        const count = root.querySelector('.js-share-count');
        if (count) count.textContent = list.querySelectorAll('[data-share-user-id]:not(.is-removed)').length;
    }

    let lookup = 0;
    emailInput.addEventListener('input', () => {
        lookup++;
        addButton.disabled = false;
        formSaveButton.prop('disabled', false);
        error.classList.remove('d-block');
    });

    addButton.addEventListener('click', async () => {
        const email = emailInput.value.trim();
        if (!email || addButton.disabled) return;
        const request = ++lookup;
        error.classList.remove('d-block');
        addButton.disabled = true;
        formSaveButton.prop('disabled', true);
        try {
            const response = await axios.get(root.dataset.findUserUrl, { params: { email, budgetId: root.dataset.budgetId } });
            if (request !== lookup || !root.isConnected) return;
            addPerson(response.data);
            emailInput.value = '';
            emailInput.focus();
        } catch (failure) {
            if (request !== lookup || !root.isConnected) return;
            error.textContent = lookupError(failure, root.dataset.duplicateError, root.dataset.lookupError);
            error.classList.add('d-block');
        } finally {
            if (request === lookup && root.isConnected) {
                addButton.disabled = false;
                formSaveButton.prop('disabled', false);
            }
        }
    });

    list.addEventListener('click', event => {
        const button = event.target.closest('.js-share-remove, .js-share-undo');
        if (!button) return;
        const row = button.closest('[data-share-user-id]');
        const isUndo = button.classList.contains('js-share-undo');
        row.querySelector('.js-share-removed').value = isUndo ? 'false' : 'true';
        row.classList.toggle('is-removed', !isUndo);
        updateCount();
        row.querySelector('.js-share-pending').hidden = isUndo;
        row.querySelector('.budget-sharing-permissions').hidden = !isUndo;
    });
}
