class MudExDialogHandler extends MudExDialogHandlerBase {
    static opened = 0;

    // A dialog closed above one that never had the focus leaves it outside: the newest modal dialog still open gets it.
    static refocusOnClose(container) {
        const observer = new MutationObserver(() => {
            if (container.isConnected) return;
            observer.disconnect();
            // Later than MudBlazor, which may restore the focus itself.
            setTimeout(() => {
                if (document.activeElement?.closest('.mud-dialog, .mud-dialog-container')) return;
                const top = Array.from(document.querySelectorAll('.mud-dialog-container'))
                    .filter(c => c.__mudExOrder && c.getAttribute('data-modal') !== 'false')
                    .sort((a, b) => a.__mudExOrder - b.__mudExOrder)
                    .pop();
                const dialog = top?.querySelector('.mud-dialog');
                if (!dialog) return;
                // What the person had last, else the auto focus element, else the dialog itself:
                // a button disabled or hidden meanwhile takes no focus.
                for (const target of [top.__mudExLastFocus, top.__mudExFocus, dialog]) {
                    if (target === dialog && !dialog.hasAttribute('tabindex')) dialog.setAttribute('tabindex', '-1');
                    if (target && top.contains(target)) target.focus({ preventScroll: true });
                    if (top.contains(document.activeElement)) return;
                }
            }, 100);
        });
        observer.observe(document.body, { childList: true, subtree: true });
    }

    handle(dialog) {
        setTimeout(() => {
            super.handle(dialog);
            // The container is read now, a non-modal dialog leaves it when its animation ends.
            const own = [dialog, dialog.closest('.mud-dialog-container')].filter(Boolean);
            const order = dialog.__mudExOrder ?? ++MudExDialogHandler.opened;
            own.forEach(element => {
                element.__mudExOrder = order;
                element.addEventListener('focusin', e => element.__mudExLastFocus = e.target);
            });
            if (own.length > 1 && this.options.modal) MudExDialogHandler.refocusOnClose(own[1]);
            setTimeout(() => {
                dialog.classList.remove('mud-ex-dialog-initial');
                // The animations exist from here on (the dialog was display none before), combine them before the first frame shows.
                MudExDialogAnimationHandler.composeAnimations(dialog);
                // Focus already now, so Escape works while the dialog animates. The marks stay for the focus at the end.
                if (this.options.modal && this.options.animations?.length) {
                    window.MudBlazorExtensions.focusAllAutoFocusElements(own, true);
                }
            }, 50);
            dialog.__extended = true;
            dialog.setAttribute('data-mud-extended', true);
            dialog.classList.add('mud-ex-dialog');
            this.handleAll(dialog);           
            this.awaitAnimation(() => {
                window.MudBlazorExtensions.focusAllAutoFocusElements(own);
            });
            if (this.onDone) this.onDone();
        }, 50);
    }
}

window.MudExDialogHandler = MudExDialogHandler;