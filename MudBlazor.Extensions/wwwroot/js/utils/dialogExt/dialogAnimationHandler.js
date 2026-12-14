class MudExDialogAnimationHandler extends MudExDialogHandlerBase {
   
    handle(dialog) {
        super.handle(dialog);
        if (this.options.animations != null && Array.isArray(this.options.animations) && this.options.animations.length) {
            this.animate();
            this.awaitAnimation(() => this.raiseDialogEvent('OnAnimated'));
        } else {
            this.raiseDialogEvent('OnAnimated');
        }        

        this.extendCloseEvents();
        
    }

    async checkCanClose() {
        const callbackName = this.options.canCloseCallbackName;
        const reference = this.options.canCloseCallbackReference || this.dotNet;
        if (callbackName && reference) {
            try {
                const result = await reference.invokeMethodAsync(callbackName);
                if (result === false) {
                    return false;
                }
            } catch (e) {
                console.error(e);
            }
        }
        const closeEvent = await this.raiseDialogEvent('OnDialogClosing');
        if (closeEvent?.cancel === true) {
            return false;
        }
        return true;
    }


    extendCloseEvents() {
        const handleCloseEvent = (element) => {
            const handleClick = async (e) => {
                if (!e.__internalDispatched) {
                    e.__internalDispatched = true;
                    e.preventDefault();
                    e.stopPropagation();
                    const canClose = await this.checkCanClose();
                    if (canClose) {
                        setTimeout(() => {
                            element.dispatchEvent(e);
                        }, 1);
                    }
                    return;
                }
                
                if (this.options.animateClose) {
                    this.closeAnimation();
                    element.removeEventListener('click', handleClick);
                    MudExEventHelper.stopFor(e, element, this.options.animationTotalDurationInMs ?? this.options.animationDurationInMs);
                }
            };
            element.addEventListener('click', handleClick);
        };
        
        const closeButton = this.dialog.querySelector('.mud-button-close');
        if (closeButton) {
            handleCloseEvent(closeButton);
        }

        if (this.dialogOverlay && this.options.modal && this.options.backdropClick !== false) {
            handleCloseEvent(this.dialogOverlay);
        }
    }


    animate() {
        // Kept on the element: later handlers overwrite parts of the inline animation (duration 0s), the close animation needs the original.
        this.dialog.dataset.mudExAnimation = this.options.animationStyle;
        MudExDialogAnimationHandler.play(this.dialog, this.options.animationStyle);
    }

    closeAnimation() {
        return MudExDialogAnimationHandler.playCloseAnimation(this.dialog);
    }

    // Restarts the given css animation value on the element and returns the time in ms until its last step ends.
    static play(element, animationStyle, reverse) {
        const ms = v => v.split(',').map(s => parseFloat(s) * (s.trim().endsWith('ms') ? 1 : 1000) || 0);
        // The effects composeAnimations split off are not css animations, "none" does not end them.
        element._mudExSplitAnimations?.forEach(a => a.cancel());
        element._mudExSplitAnimations = [];
        element.style.animation = 'none';
        void element.offsetWidth; // flush, so the same animation names start again
        element.style.animation = animationStyle;
        const computed = getComputedStyle(element);
        const durations = ms(computed.animationDuration), delays = ms(computed.animationDelay);
        const ends = durations.map((d, i) => d + (delays[i % delays.length] || 0));
        const total = Math.max(0, ...ends);
        if (reverse) {
            // Mirror the timeline: the step that ended last leaves first.
            element.style.animationDelay = ends.map(end => `${total - end}ms`).join(',');
            element.style.animationDirection = 'reverse';
            element.style.animationFillMode = 'forwards';
        }
        MudExDialogAnimationHandler.composeAnimations(element);
        return total;
    }

    // Several css animations on one element do not combine: each one that animates transform replaces the transform of the ones before,
    // so "slide + zoom" only zooms. This moves the transform keyframes of every animation into an additive effect, the transforms then stack.
    // Everything else (opacity, clip-path, filter, ...) keeps replacing, adding opacity to the visible dialog would hide every fade.
    static composeAnimations(element, frames = 30) {
        if (!element.getAnimations || typeof CSSAnimation === 'undefined') {
            return;
        }
        // A dialog that is not rendered yet has no animations: they start when it shows, a few frames later. Look again until then.
        if (frames > 0) {
            requestAnimationFrame(() => MudExDialogAnimationHandler.composeAnimations(element, frames - 1));
        }
        const animations = element.getAnimations().filter(a => a instanceof CSSAnimation && a.effect?.target === element);
        if (animations.length < 2) {
            return;
        }
        animations.filter(a => a.effect.composite !== 'add').forEach(animation => {
            const effect = animation.effect;
            const frames = effect.getKeyframes();
            const transforms = frames.filter(f => 'transform' in f).map(f => ({ offset: f.offset, easing: f.easing, transform: f.transform }));
            if (!transforms.length) {
                return;
            }
            const rest = frames
                .map(({ transform, computedOffset, composite, ...others }) => others)
                .filter(f => Object.keys(f).some(k => k !== 'offset' && k !== 'easing'));
            effect.setKeyframes(transforms);
            effect.composite = 'add';
            if (rest.length) {
                const split = new Animation(new KeyframeEffect(element, rest, effect.getTiming()), document.timeline);
                (element._mudExSplitAnimations ??= []).push(split);
                split.play();
            }
        });
    }

    static playCloseAnimation(dialog) {
        if (!dialog) {
            return Promise.resolve();
        }
        const style = dialog.dataset.mudExAnimation || dialog.style.animation;
        const delay = (style && MudExDialogAnimationHandler.play(dialog, style, true)) || 500;
        return new Promise((resolve) => {
            setTimeout(() => {
                dialog.classList.add('mud-ex-dialog-initial');
                resolve();
            }, delay);
        });
    }


}


window.MudExDialogAnimationHandler = MudExDialogAnimationHandler;