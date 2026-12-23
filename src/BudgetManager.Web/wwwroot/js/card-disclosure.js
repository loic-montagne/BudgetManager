export function installAnimatedDisclosure(trigger, content, getExpanded, setExpanded) {
    let activeAnimation;
    let desiredExpanded = getExpanded();

    function transitionTo(opening) {
        if (opening === desiredExpanded) return;
        desiredExpanded = opening;
        activeAnimation?.cancel();
        const from = opening ? 0 : content.getBoundingClientRect().height;
        if (opening) setExpanded(true);

        const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;
        const to = opening ? content.scrollHeight : 0;
        if (reduceMotion || typeof content.animate !== 'function') {
            setExpanded(opening);
            content.style.height = '';
            content.style.opacity = '';
            return;
        }

        activeAnimation = content.animate(
            [{ height: `${from}px`, opacity: opening ? 0 : 1 }, { height: `${to}px`, opacity: opening ? 1 : 0 }],
            { duration: 240, easing: 'ease', fill: 'both' }
        );
        const animation = activeAnimation;
        animation.onfinish = () => {
            if (activeAnimation !== animation) return;
            if (!opening) setExpanded(false);
            content.style.height = '';
            content.style.opacity = '';
            activeAnimation = undefined;
        };
    }

    trigger.addEventListener('click', event => {
        event.preventDefault();
        transitionTo(!desiredExpanded);
    });

    return { setExpanded: transitionTo };
}
