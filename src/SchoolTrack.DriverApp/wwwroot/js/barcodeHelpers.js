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
            console.error('Download failed:', e);
            return false;
        }
    },

    printElement: function (elementId, title) {
        try {
            const el = document.getElementById(elementId);
            if (!el) return false;
            const win = window.open('', '_blank', 'width=480,height=680');
            if (!win) {
                window.print();
                return true;
            }
            win.document.write('<!DOCTYPE html><html><head><title>' + (title || 'Student ID Card') + '</title>');
            win.document.write('<style>body{font-family:sans-serif;margin:24px;display:flex;justify-content:center;background:#fff;} @media print{body{margin:0;}}</style>');
            win.document.write('</head><body>');
            win.document.write(el.outerHTML);
            win.document.write('</body></html>');
            win.document.close();
            win.focus();
            setTimeout(() => { win.print(); }, 250);
            return true;
        } catch (e) {
            console.error('Print failed:', e);
            return false;
        }
    },

    playTone: function (isSuccess) {
        try {
            const AudioCtx = window.AudioContext || window.webkitAudioContext;
            if (!AudioCtx) return;
            const ctx = new AudioCtx();
            const osc = ctx.createOscillator();
            const gain = ctx.createGain();
            osc.connect(gain);
            gain.connect(ctx.destination);
            if (isSuccess) {
                osc.type = 'sine';
                osc.frequency.setValueAtTime(880, ctx.currentTime);
                osc.frequency.setValueAtTime(1174.66, ctx.currentTime + 0.08);
                gain.gain.setValueAtTime(0.18, ctx.currentTime);
                gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.25);
                osc.start(ctx.currentTime);
                osc.stop(ctx.currentTime + 0.26);
            } else {
                osc.type = 'sawtooth';
                osc.frequency.setValueAtTime(240, ctx.currentTime);
                gain.gain.setValueAtTime(0.15, ctx.currentTime);
                gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.30);
                osc.start(ctx.currentTime);
                osc.stop(ctx.currentTime + 0.31);
            }
        } catch (e) { }
    }
};
