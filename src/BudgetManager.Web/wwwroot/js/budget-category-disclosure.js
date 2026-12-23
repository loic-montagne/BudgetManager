import { installAnimatedDisclosure } from './card-disclosure.js';

document.querySelectorAll('.budget-category').forEach(category => {
    const header = category.querySelector('.budget-category-header');
    const content = category.querySelector('.budget-category-body');
    header.setAttribute('aria-expanded', String(category.open));
    installAnimatedDisclosure(header, content,
        () => category.open,
        expanded => {
            category.open = expanded;
            header.setAttribute('aria-expanded', String(expanded));
        });
});
