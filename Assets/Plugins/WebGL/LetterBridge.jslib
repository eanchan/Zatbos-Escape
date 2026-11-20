// Browser glue for the level editor in web builds (see Assets/Scripts/Game/WebBridge.cs).
mergeInto(LibraryManager.library, {
  LP_Init: function (goPtr) {
    var go = UTF8ToString(goPtr);
    if (window.__lpBridge) { window.__lpBridge = go; return; }
    window.__lpBridge = go;
    // Ctrl/Cmd+V anywhere on the page: hand the text to the game (Unity can't read the browser clipboard itself).
    window.addEventListener('paste', function (e) {
      var data = e.clipboardData || window.clipboardData;
      var t = data ? data.getData('text') : '';
      if (t) { SendMessage(window.__lpBridge, 'OnPaste', t); e.preventDefault(); }
    });
    // Keep the editor's keys away from the browser: F1 help, F5 reload, Ctrl+S save page, Ctrl+O open, ...
    window.addEventListener('keydown', function (e) {
      var k = e.key || '';
      if (/^F([1-9]|10)$/.test(k)) e.preventDefault();
      if ((e.ctrlKey || e.metaKey) && 'sSoOdDaAyYzZhH'.indexOf(k) >= 0 && k.length === 1) e.preventDefault();
      if (k === 'Tab' || k === 'Backspace') e.preventDefault();
    }, true);
    window.addEventListener('beforeunload', function (e) {
      if (window.__lpUnsaved) { e.preventDefault(); e.returnValue = ''; return ''; }
    });
  },

  LP_CopyText: function (ptr) {
    var t = UTF8ToString(ptr);
    function fallback() {
      var ta = document.createElement('textarea');
      ta.value = t; ta.style.position = 'fixed'; ta.style.opacity = '0';
      document.body.appendChild(ta); ta.focus(); ta.select();
      try { document.execCommand('copy'); } catch (err) { }
      document.body.removeChild(ta);
      var c = document.querySelector('canvas'); if (c) c.focus();
    }
    if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(t).catch(fallback);
    else fallback();
  },

  LP_Download: function (namePtr, textPtr) {
    var name = UTF8ToString(namePtr), text = UTF8ToString(textPtr);
    var blob = new Blob([text], { type: 'text/plain;charset=utf-8' });
    var a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = name;
    document.body.appendChild(a); a.click(); document.body.removeChild(a);
    setTimeout(function () { URL.revokeObjectURL(a.href); }, 2000);
  },

  LP_PickFile: function () {
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.txt,text/plain';
    input.style.display = 'none';
    input.onchange = function () {
      var f = input.files && input.files[0];
      if (!f) return;
      var r = new FileReader();
      r.onload = function () { SendMessage(window.__lpBridge, 'OnFilePicked', f.name + '\n' + r.result); };
      r.readAsText(f);
      document.body.removeChild(input);
    };
    document.body.appendChild(input);
    input.click();
  },

  LP_SyncFS: function () {
    if (typeof FS !== 'undefined' && FS.syncfs) FS.syncfs(false, function (err) { if (err) console.warn('letter-platformer: saving to browser storage failed', err); });
  },

  LP_SetUnsaved: function (on) { window.__lpUnsaved = !!on; }
});
