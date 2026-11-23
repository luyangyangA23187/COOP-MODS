/* ==== coop-mods:begin ====
 * 由 coop-mods\tools\manager\apply.ps1 注入到管理器 preload（dist-electron/index.mjs）。
 * 只把"我们的 IPC"桥到页面：window.coopMods。删掉这一段即完全还原。
 */
try {
  const __cmPreloadElectron = require('electron');
  __cmPreloadElectron.contextBridge.exposeInMainWorld('coopMods', {
    ping: () => __cmPreloadElectron.ipcRenderer.invoke('coopmods:ping'),
    load: () => __cmPreloadElectron.ipcRenderer.invoke('coopmods:load'),
    save: (sections) => __cmPreloadElectron.ipcRenderer.invoke('coopmods:save', sections),
    openDir: () => __cmPreloadElectron.ipcRenderer.invoke('coopmods:openDir'),
    log: (message) => __cmPreloadElectron.ipcRenderer.invoke('coopmods:log', message),
  });
} catch (__cmPreloadErr) {
  console.error('[coop-mods] preload bridge failed', __cmPreloadErr);
}
/* ==== coop-mods:end ==== */
