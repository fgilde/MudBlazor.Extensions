class MudBlazorExtensionHelper {
    constructor(options, dotNet, dotNetService, onDone) {
        this.dialogFinder = new MudExDialogFinder(options);        
        this.dialogHandler = new MudExDialogHandler(options, dotNet, dotNetService, onDone);
    }

    init() {
        const dialog = this.dialogFinder.findDialog();
        if (dialog) {
            this.dialogHandler.handle(dialog);
        } else {
            this.dialogFinder.observeDialog(dialog => this.dialogHandler.handle(dialog));
        }
    }
}



window.MudBlazorExtensionHelper = MudBlazorExtensionHelper;


window.MudBlazorExtensions = {
    helper: null,
    currentMouseArgs: null,

    __bindEvents: function () {
        var onMouseUpdate = function(e) {
            window.MudBlazorExtensions.currentMouseArgs = e;
        }
        document.addEventListener('mousemove', onMouseUpdate, false);
        document.addEventListener('mouseenter', onMouseUpdate, false);
    },
    
    getCurrentMousePosition: function() {
        return window.MudBlazorExtensions.currentMouseArgs;
    },

    setNextDialogOptions: function (options, dotNet, dotNetService) {
        new MudBlazorExtensionHelper(options, dotNet, dotNetService, () => {
            MudBlazorExtensions.helper = null;
            delete MudBlazorExtensions.helper;
        }).init();
    },

    addCss: function (cssContent) {
        var css = cssContent,
            head = document.head || document.getElementsByTagName('head')[0],
            style = document.createElement('style');

        head.appendChild(style);

        style.type = 'text/css';
        if (style.styleSheet) {
            // This is required for IE8 and below.
            style.styleSheet.cssText = css;
        } else {
            style.appendChild(document.createTextNode(css));
        }
    },

    openWindowAndPostMessage: function(url, message) {
        var newWindow = window.open(url);
        newWindow.onload = function () {            
            newWindow.postMessage(message, url);
        };
    },

    downloadFile(options) {
        var fileUrl = options.url || "data:" + options.mimeType + ";base64," + options.base64String;
        fetch(fileUrl)
            .then(response => response.blob())
            .then(blob => {
                var link = window.document.createElement("a");
                //link.href = window.URL.createObjectURL(blob, { type: options.mimeType });
                link.href = window.URL.createObjectURL(blob);
                link.download = options.fileName;
                document.body.appendChild(link);
                link.click();
                document.body.removeChild(link);
            });
    },

    async saveFileAs(options) {
        var fileUrl = options.url || "data:" + options.mimeType + ";base64," + options.base64String;
        var response = await fetch(fileUrl);
        var blob = await response.blob();

        if (window.showSaveFilePicker) {
            try {
                var ext = options.fileName ? options.fileName.split('.').pop() : '';
                var pickerOpts = {
                    suggestedName: options.fileName || 'download',
                    types: []
                };
                if (ext && options.mimeType) {
                    pickerOpts.types.push({
                        description: ext.toUpperCase() + ' file',
                        accept: { [options.mimeType]: ['.' + ext] }
                    });
                }
                var handle = await window.showSaveFilePicker(pickerOpts);
                var writable = await handle.createWritable();
                await writable.write(blob);
                await writable.close();
                return true;
            } catch (e) {
                if (e.name === 'AbortError') {
                    return false;
                }
                throw e;
            }
        } else {
            // Fallback to regular download if File System Access API is not supported
            this.downloadFile(options);
            return true;
        }
    },

    attachDialog(dialogId) {
        if (dialogId) {
            let dialog = document.getElementById(dialogId);            
            if (dialog) {
                let titleCmp = dialog.querySelector('.mud-dialog-title');
                let iconCmp = null;
                if (titleCmp) {
                    const svgElements = titleCmp.querySelectorAll('svg');
                    const filteredSvgElements = Array.from(svgElements).filter(c => !c.parentElement.classList.contains('mud-ex-dialog-header-actions'));

                    if (filteredSvgElements.length > 0) {
                        iconCmp = filteredSvgElements[0];
                    }
                }

                const res = {
                    title: titleCmp ? titleCmp.innerText : 'Unnamed window',
                    icon: iconCmp ? iconCmp.innerHTML : ''
                }
                return res;
            }
        }
        return null;
    },

    closeDialogAnimated(dialogId, checkOptions) {
        if (dialogId) {            
            let dialog = document.getElementById(dialogId);
            if (!checkOptions || dialog.options?.animateClose) {
                return MudExDialogAnimationHandler.playCloseAnimation(dialog);
            }
        }
        return Promise.resolve();
    },

    getElement(selector) {
        return document.querySelector(selector);
    },

    showDialog(dialogId) {
        if (dialogId) { 
            let dialog = document.getElementById(dialogId);
            if (dialog) {
                dialog.style.visibility = 'visible';
                MudExDialogNoModalHandler.bringToFront(dialog, true);
            }
        }
    },

    // own: the elements of one dialog, without it every marked element is focused.
    // early: the dialog still animates, keep the marks and do not scroll to the element.
    focusAllAutoFocusElements: function (own, early) {
        const elements = Array.from(document.querySelectorAll('[data-auto-focus="true"]'))
            .filter(element => !own || own.some(o => o.contains(element)));
        // Never take the focus away from a dialog opened later.
        const active = document.activeElement;
        const focusedDialog = active?.closest('.mud-dialog, .mud-dialog-container');
        const isBelow = focusedDialog?.__mudExOrder > own?.[0].__mudExOrder;
        // The focus may already be where it belongs: focusing again would blur the input. The focus trap root
        // around a marked input does not count, it still has to hand the focus on.
        // A popover counts only for a dialog that had the focus already, it may be anybody's.
        const keep = own && (own.some(o => o.contains(active))
                || (active?.closest('.mud-popover') && own.some(o => o.__mudExLastFocus)))
            && !elements.some(e => e !== active && active.contains(e));
        elements.forEach(element => {
            try {
                // Remembered for the moment a dialog above closes.
                own?.forEach(o => o.__mudExFocus = element);
                if (!early) element.removeAttribute('data-auto-focus');
                if (!isBelow && !keep) (window.__originalBlazorFocusMethod || window.Blazor._internal.domWrapper.focus)(element, early);
            } catch (e) {}
        });
        // Focused early without scrolling, so an input below the fold is still out of sight.
        if (!early && keep && elements.includes(active)) active.scrollIntoView({ block: 'nearest' });
    }


};

window.MudBlazorExtensions.__bindEvents();

(function () {
    if (window.__originalBlazorFocusMethod)
        return;
    window.__originalBlazorFocusMethod = window.Blazor._internal.domWrapper.focus;
    Blazor._internal.domWrapper.focus = function (element, preventScroll) {
        if (element) {
            try {
                element.setAttribute('data-auto-focus', 'true');
                window.__originalBlazorFocusMethod(element, preventScroll);
            } catch (e) {
            }
        }
    };
})();
