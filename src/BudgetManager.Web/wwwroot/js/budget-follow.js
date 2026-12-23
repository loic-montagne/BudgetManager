document.querySelectorAll('[data-follow-budget]').forEach(button => {
    button.addEventListener('click', async () => {
        const { followBudget, followUrl, followLabel, unfollowLabel, followError } = button.dataset;
        const buttons = document.querySelectorAll(`[data-follow-budget="${followBudget}"]`);
        const isFollowed = button.getAttribute('aria-pressed') !== 'true';
        buttons.forEach(item => item.disabled = true);

        try {
            const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
            const response = await axios.post(followUrl, new URLSearchParams({ isFollowed }),
                { headers: { 'XSRF-TOKEN': token } });
            if (!response.data.success) {
                Toast.fire({ icon: 'error', title: followError });
                return;
            }

            buttons.forEach(item => {
                item.setAttribute('aria-pressed', String(isFollowed));
                item.title = isFollowed ? unfollowLabel : followLabel;
                const icon = item.querySelector('i');
                icon.classList.toggle('fa-solid', isFollowed);
                icon.classList.toggle('fa-regular', !isFollowed);
            });
        } catch {
            Toast.fire({ icon: 'error', title: followError });
        } finally {
            buttons.forEach(item => item.disabled = false);
        }
    });
});
