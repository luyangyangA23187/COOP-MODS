/* ==== coop-mods:begin ==== */
(async function () {
try {
  const __cmPreloadElectron = await import('electron');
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
})();
/* ==== coop-mods:end ==== */
