/* ==== coop-mods:begin ==== */
// 管理器的 preload 是 sandbox:true 的 CJS（原文件就写 require("electron")），
// 所以优先用 require；只有 preload 真是 ESM 时才退回 import()。
(async function () {
try {
  var __cmE = null;
  if (typeof require === 'function') __cmE = require('electron');
  else __cmE = await import('electron');
  if (!__cmE || !__cmE.contextBridge) throw new Error('拿不到 electron 的 contextBridge');
  __cmE.contextBridge.exposeInMainWorld('coopMods', {
    ping: function () { return __cmE.ipcRenderer.invoke('coopmods:ping'); },
    load: function () { return __cmE.ipcRenderer.invoke('coopmods:load'); },
    save: function (sections) { return __cmE.ipcRenderer.invoke('coopmods:save', sections); },
    openDir: function () { return __cmE.ipcRenderer.invoke('coopmods:openDir'); },
    log: function (message) { return __cmE.ipcRenderer.invoke('coopmods:log', message); }
  });
} catch (__cmPreloadErr) {
  console.error('[coop-mods] preload bridge failed', __cmPreloadErr);
}
})();
/* ==== coop-mods:end ==== */
