export function initializeOwnershipTransfer(formModalContent, formSaveButton, formCancelButton, cancelLabel, lookupError) {
    const root = formModalContent.find('.budget-transfer')[0];
    if (!root) return;
    const error = root.querySelector('.js-transfer-error');
    const selectStep = root.querySelector('.js-transfer-select');
    const confirmationStep = root.querySelector('.js-transfer-confirmation');
    const selected = () => root.querySelector('.js-transfer-member:checked');
    const choose = () => {
        error.textContent = '';
        error.classList.remove('d-block');
        formSaveButton.prop('disabled', false);
    };
    const showStep = (confirm) => {
        selectStep.hidden = confirm;
        confirmationStep.hidden = !confirm;
        formCancelButton.text(confirm ? root.dataset.backLabel : cancelLabel);
        formSaveButton.text(confirm ? root.dataset.submitLabel : root.dataset.nextLabel);
        formSaveButton.prop('disabled', !selected());
    };
    showStep(false);
    let lookup = 0;
    root.addEventListener('change', event => {
        const radio = event.target.closest('.js-transfer-member');
        if (radio) {
            lookup++;
            root.querySelector('.js-transfer-email').value = '';
            choose();
            const searchSection = root.querySelector('.js-transfer-search-section');
            root.querySelector('.js-transfer-search-results').replaceChildren();
            searchSection.hidden = true;
        }
    });
    function resetSelection() {
        lookup++;
        const checked = root.querySelector('.js-transfer-member:checked');
        if (checked) checked.checked = false;
        error.textContent = '';
        error.classList.remove('d-block');
        formSaveButton.prop('disabled', true);
        root.querySelector('.js-transfer-search-results').replaceChildren();
        root.querySelector('.js-transfer-search-section').hidden = true;
    }
    root.querySelector('.js-transfer-email').addEventListener('input', resetSelection);
    root.querySelector('.js-transfer-find').addEventListener('click', () => {
        const email = root.querySelector('.js-transfer-email').value.trim();
        if (!email) return;
        resetSelection();
        const request = lookup;
        axios.get(root.dataset.findUserUrl, { params: { email, budgetId: root.dataset.budgetId } })
            .then(response => {
                if (request !== lookup || !root.isConnected) return;
                const user = response.data;
                const name = `${user.firstName ?? ''} ${user.lastName ?? ''}`.trim() || user.email;
                const existingMember = Array.from(root.querySelectorAll('.js-transfer-members .js-transfer-member'))
                    .find(member => member.value === user.id);
                if (existingMember) {
                    existingMember.checked = true;
                    root.querySelector('.js-transfer-email').value = '';
                    choose();
                    return;
                }
                const results = root.querySelector('.js-transfer-search-results');
                const searchSection = root.querySelector('.js-transfer-search-section');
                const radio = document.createElement('input');
                radio.type = 'radio';
                radio.name = 'userId';
                radio.className = 'form-check-input me-2 js-transfer-member';
                radio.value = user.id;
                radio.dataset.userEmail = user.email;
                radio.dataset.userName = name;
                const label = document.createElement('label');
                label.className = 'list-group-item budget-transfer-member';
                const details = document.createElement('span');
                const strong = document.createElement('strong');
                strong.textContent = name;
                const emailText = document.createElement('span');
                emailText.className = 'd-block small text-muted';
                emailText.textContent = user.email;
                details.append(strong, emailText);
                label.append(radio, details);
                results.append(label);
                searchSection.hidden = false;
                radio.checked = true;
                choose();
                root.querySelector('.js-transfer-email').value = '';
            })
            .catch(requestError => {
                if (request !== lookup || !root.isConnected) return;
                formSaveButton.prop('disabled', true);
                error.textContent = lookupError(requestError, root.dataset.currentOwnerError, root.dataset.lookupError);
                error.classList.add('d-block');
            });
    });
    root.dataset.transferStep = 'select';
    root.addEventListener('transfer-next', () => {
        const member = selected();
        if (!member) {
            error.textContent = root.dataset.selectionRequiredError;
            error.classList.add('d-block');
            return;
        }
        confirmationStep.querySelector('.js-transfer-confirm-name').textContent = member.dataset.userName;
        confirmationStep.querySelector('.js-transfer-confirm-email').textContent = member.dataset.userEmail;
        root.dataset.transferStep = 'confirm';
        showStep(true);
        formCancelButton.trigger('focus');
    });
    root.addEventListener('transfer-back', () => {
        root.dataset.transferStep = 'select';
        showStep(false);
        selected()?.focus();
    });
}
