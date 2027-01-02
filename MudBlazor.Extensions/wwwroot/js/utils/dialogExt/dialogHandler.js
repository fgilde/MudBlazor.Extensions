class MudExDialogHandler extends MudExDialogHandlerBase {
    static opened = 0;

    handle(dialog) {
        setTimeout(() => {
            super.handle(dialog);
            // The container is read now, a non-modal dialog leaves it when its animation ends.
            const own = [dialog, dialog.closest('.mud-dialog-container')].filter(Boolean);
            const order = dialog.__mudExOrder ?? ++MudExDialogHandler.opened;
            own.forEach(element => element.__mudExOrder = order);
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