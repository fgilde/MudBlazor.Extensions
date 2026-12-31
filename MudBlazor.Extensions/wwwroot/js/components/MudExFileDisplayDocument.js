// The addresses a link of a shown file may keep: relative, http, https, mailto and tel (same list as the Markdown viewer).
// Browsers ignore whitespace and control characters inside a scheme. No automated test: the repository has none for js.
function isSafeLink(href) {
    const scheme = /^([^/?#:]*):/.exec(href.replace(/[\u0000-\u0020]/g, ''));
    return !scheme || ['http', 'https', 'mailto', 'tel'].includes(scheme[1].toLowerCase());
}

function secureLinks(root) {
    root.querySelectorAll('a[href]').forEach(link => {
        const href = link.getAttribute('href');
        if (!isSafeLink(href)) {
            link.removeAttribute('href');
        } else if (href.startsWith('#')) {
            // inside the frame a bare anchor would resolve against the page around it
            link.setAttribute('href', 'about:blank' + href);
        } else {
            link.target = '_blank';
            link.rel = 'noopener noreferrer';
        }
    });
}

// docx-preview puts a symbol's character code from the file into innerHTML, in the main page even when the
// result goes into a frame: everything that is not a hex number is replaced before rendering.
function cleanSymbols(parsedDocument) {
    const pending = [parsedDocument.parts], seen = new Set();
    while (pending.length) {
        const node = pending.pop();
        if (!node || typeof node !== 'object' || seen.has(node) || ArrayBuffer.isView(node)) continue;
        seen.add(node);
        if (node.type === 'symbol' && !/^[0-9a-f]{1,6}$/i.test(node.char)) node.char = '20';
        for (const value of Object.values(node)) pending.push(value); // push(...values) overflows on huge arrays
    }
}

class MudExFileDisplayDocument {
    constructor(elementRef, dotNet, containerId) {
        this.elementRef = elementRef;
        this.dotnet = dotNet;
        this.containerId = containerId;
    }

    renderDocx(fileBytes) {
        var self = this;
        try {
            var container = document.getElementById(this.containerId);
            if (!container) {
                this.dotnet.invokeMethodAsync('OnError', 'Container element not found');
                return;
            }

            container.innerHTML = '';

            var arrayBuffer = new Uint8Array(fileBytes).buffer;

            var options = {
                inWrapper: true,
                breakPages: true,
                useBase64URL: true,
                renderHeaders: true,
                renderFooters: true,
                renderFootnotes: true,
                renderEndnotes: true
            };

            // the document goes into a frame without scripts, so its styles and links stay away from the app.
            // It is not document.open()ed: it has to stay about:blank for the anchors.
            var iframe = document.createElement('iframe');
            iframe.style.width = '100%';
            iframe.style.height = '100%';
            iframe.style.border = 'none';
            iframe.setAttribute('sandbox', 'allow-same-origin allow-popups allow-popups-to-escape-sandbox');
            // about:blank may still be replaced (Firefox), so the body is taken just before the document goes in
            var loaded = new Promise(function (resolve) { iframe.addEventListener('load', resolve, { once: true }); });
            var body;
            container.appendChild(iframe);

            window.docx.parseAsync(arrayBuffer, options)
                .then(function (parsed) {
                    cleanSymbols(parsed);
                    var ready = iframe.contentDocument && iframe.contentDocument.body ? Promise.resolve() : loaded;
                    return ready.then(function () {
                        body = iframe.contentDocument.body;
                        body.style.margin = '0';
                        return window.docx.renderDocument(parsed, body, null, options);
                    });
                })
                .then(function () {
                    // links can only be checked now: renderDocument inserts them, then waits for fonts and images before
                    // it returns. Until then the frame's sandbox (no allow-scripts) keeps a javascript: link dead.
                    secureLinks(body);
                    self.dotnet.invokeMethodAsync('OnDocumentRendered');
                })
                .catch(function (error) {
                    console.error('docx-preview error:', error);
                    self.dotnet.invokeMethodAsync('OnError', error.message || 'Failed to render DOCX');
                });
        } catch (e) {
            console.error('Failed to render DOCX:', e);
            this.dotnet.invokeMethodAsync('OnError', e.message || 'Failed to render DOCX');
        }
    }

    renderHtml(htmlString) {
        var self = this;
        try {
            var container = document.getElementById(this.containerId);
            if (!container) {
                this.dotnet.invokeMethodAsync('OnError', 'Container element not found');
                return;
            }

            container.innerHTML = '';

            var iframe = document.createElement('iframe');
            iframe.style.width = '100%';
            iframe.style.height = '100%';
            iframe.style.border = 'none';
            iframe.style.backgroundColor = '#ffffff';
            iframe.setAttribute('sandbox', 'allow-same-origin');
            container.appendChild(iframe);

            // Mail, MSG and RTF content is authored for a light page and hardcodes dark text, so the frame gets
            // its own white canvas. Without it the iframe stays transparent, the app's dark theme shows through
            // and the message renders black on black.
            var style = 'html,body{background:#ffffff;color:#1a1a1a;}'
                + 'body{margin:0;padding:16px;font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,sans-serif;}'
                + 'pre{white-space:pre-wrap;word-break:break-word;font-family:Consolas,monospace;}'
                + 'img{max-width:100%;height:auto;}'
                + 'a{color:#0b57d0;}'
                + 'table{border-collapse:collapse;max-width:100%;}';

            var doc = iframe.contentDocument || iframe.contentWindow.document;
            doc.open();
            doc.write('<!DOCTYPE html><html><head><meta charset="utf-8"><style>' + style + '</style></head><body>' + htmlString + '</body></html>');
            doc.close();

            self.dotnet.invokeMethodAsync('OnDocumentRendered');
        } catch (e) {
            console.error('Failed to render HTML:', e);
            this.dotnet.invokeMethodAsync('OnError', e.message || 'Failed to render HTML content');
        }
    }

    dispose() {
        var container = document.getElementById(this.containerId);
        if (container) {
            container.innerHTML = '';
        }
    }
}

window.MudExFileDisplayDocument = MudExFileDisplayDocument;

export function initializeMudExFileDisplayDocument(elementRef, dotnet, containerId) {
    return new MudExFileDisplayDocument(elementRef, dotnet, containerId);
}
