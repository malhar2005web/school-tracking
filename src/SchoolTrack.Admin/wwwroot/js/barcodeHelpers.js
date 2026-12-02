window.schoolTrackBarcode = {
    downloadFile: function (filename, content, mimeType) {
        try {
            const blob = new Blob([content], { type: mimeType || 'text/plain;charset=utf-8' });
            const url = URL.createObjectURL(blob);
            const a = document.createElement('a');
            a.href = url;
            a.download = filename;
            document.body.appendChild(a);
            a.click();
            document.body.removeChild(a);
            setTimeout(() => URL.revokeObjectURL(url), 1000);
            return true;
        } catch (e) {
            return false;
        }
    },
    printElement: function (elementId, title) {
        try {
            const el = document.getElementById(elementId);
            if (!el) return false;
            const win = window.open('', '_blank', 'width=480,height=680');
            if (!win) { window.print(); return true; }
            win.document.write('<!DOCTYPE html><html><head><title>' + (title || 'Student ID Card') + '</title>');
            win.document.write('<style>body{font-family:sans-serif;margin:24px;display:flex;justify-content:center;background:#fff;}</style>');
            win.document.write('</head><body>' + el.outerHTML + '</body></html>');
            win.document.close();
            win.focus();
            setTimeout(() => { win.print(); }, 250);
            return true;
        } catch (e) {
            return false;
        }
    }
};
