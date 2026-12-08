/* ==== coop-mods:begin ====
 * 由 coop-mods\tools\manager\apply.ps1 注入到管理器主进程（dist-electron/index.js）。
 * 只做三件事：解析 CoopData 路径、读写 mod-config.json 里的两个自定义段、写诊断日志。
 * 不碰 Coop 自己的任何逻辑；删掉这一段即完全还原。
 */
// 用 async IIFE 包起来：这样文件被当成 CJS 或 ESM 都能解析（不依赖 top-level await）。
(async function () {
try {
  const __cmElectron = await import('electron');
  const __cmFs = await import('node:fs');
  const __cmPath = await import('node:path');

  const __cmApp = __cmElectron.app;
  const __cmIpc = __cmElectron.ipcMain;
  const __cmShell = __cmElectron.shell;

  const __CM_SECTIONS = ['familyRules', 'multipleFix', 'livingCharacters', 'affixLoot', 'warCouncil', 'battleImmersion', 'hoi'];

  function __cmDocuments() {
    // app.getPath 在 app ready 之前有时不可用，兜一层
    try {
      const docs = __cmApp.getPath('documents');
      if (docs) return docs;
    } catch (e) { /* ignore */ }
    return __cmPath.join(process.env.USERPROFILE || process.env.HOME || '', 'Documents');
  }

  function __cmDataDir() {
    const env = process.env.COOP_DATA_DIR;
    if (env && env.trim()) return env.trim();
    return __cmPath.join(__cmDocuments(), 'Mount and Blade II Bannerlord', 'CoopData');
  }

  function __cmConfigPath() {
    return __cmPath.join(__cmDataDir(), 'mod-config.json');
  }

  // 去掉 JSONC 注释（字符串内的 // 和 /* 不能动）
  function __cmStripJsonc(text) {
    // 文件可能被外部工具存成 UTF-8 with BOM；BOM 也不能进 JSON.parse
    if (text && text.charCodeAt(0) === 0xFEFF) text = text.slice(1);
    let out = '';
    let i = 0;
    const n = text.length;
    let str = null;
    while (i < n) {
      const c = text[i];
      if (str) {
        out += c;
        if (c === '\\') { out += text[i + 1] || ''; i += 2; continue; }
        if (c === str) str = null;
        i++;
        continue;
      }
      if (c === '"' || c === "'") { str = c; out += c; i++; continue; }
      if (c === '/' && text[i + 1] === '/') { while (i < n && text[i] !== '\n') i++; continue; }
      if (c === '/' && text[i + 1] === '*') {
        i += 2;
        while (i < n && !(text[i] === '*' && text[i + 1] === '/')) i++;
        i += 2;
        continue;
      }
      out += c;
      i++;
    }
    return out;
  }

  // 在原始 JSONC 文本里定位 `"name": { ... }`，返回对象的 [start, end]（含花括号）
  let __cmStrStart = 0;
  function __cmFindSection(text, name) {
    let i = 0;
    const n = text.length;
    let depth = 0;
    let str = null;
    while (i < n) {
      const c = text[i];
      if (str) {
        if (c === '\\') { i += 2; continue; }
        if (c === str) {
          str = null;
          // 读到一个完整的字符串：如果正处于 depth 1，判断它是不是我们的段名
          if (depth === 1) {
            const value = text.slice(__cmStrStart + 1, i);
            let j = i + 1;
            while (j < n && /\s/.test(text[j])) j++;
            if (text[j] === ':' && __cmDecode(value) === name) {
              j++;
              while (j < n && /\s/.test(text[j])) j++;
              if (text[j] === '{') {
                let d = 0;
                let k = j;
                let s2 = null;
                while (k < n) {
                  const ch = text[k];
                  if (s2) {
                    if (ch === '\\') { k += 2; continue; }
                    if (ch === s2) s2 = null;
                    k++;
                    continue;
                  }
                  if (ch === '"' || ch === "'") { s2 = ch; k++; continue; }
                  if (ch === '/' && text[k + 1] === '/') { while (k < n && text[k] !== '\n') k++; continue; }
                  if (ch === '/' && text[k + 1] === '*') { k += 2; while (k < n && !(text[k] === '*' && text[k + 1] === '/')) k++; k += 2; continue; }
                  if (ch === '{') d++;
                  else if (ch === '}') { d--; if (d === 0) return [j, k]; }
                  k++;
                }
                return null;
              }
              return null;
            }
          }
          i++;
          continue;
        }
        i++;
        continue;
      }
      if (c === '"' || c === "'") { str = c; __cmStrStart = i; i++; continue; }
      if (c === '/' && text[i + 1] === '/') { while (i < n && text[i] !== '\n') i++; continue; }
      if (c === '/' && text[i + 1] === '*') { i += 2; while (i < n && !(text[i] === '*' && text[i + 1] === '/')) i++; i += 2; continue; }
      if (c === '{' || c === '[') depth++;
      else if (c === '}' || c === ']') depth--;
      i++;
    }
    return null;
  }

  function __cmDecode(jsonStringBody) {
    try { return JSON.parse('"' + jsonStringBody + '"'); } catch (e) { return jsonStringBody; }
  }

  function __cmRead() {
    const file = __cmConfigPath();
    if (!__cmFs.existsSync(file)) {
      return { ok: false, path: file, dataDir: __cmDataDir(), error: 'mod-config.json 还没有生成（先启动一次服务器）' };
    }
    const text = __cmFs.readFileSync(file, 'utf8');
    let parsed;
    try { parsed = JSON.parse(__cmStripJsonc(text)); }
    catch (e) { return { ok: false, path: file, dataDir: __cmDataDir(), error: 'mod-config.json 解析失败: ' + e.message }; }

    const sections = {};
    for (const name of __CM_SECTIONS) sections[name] = parsed[name] && typeof parsed[name] === 'object' ? parsed[name] : null;
    return { ok: true, path: file, dataDir: __cmDataDir(), exists: true, sections };
  }

  // 纯函数：把若干段写进 JSONC 文本（已有就替换，没有就插到根对象末尾），返回新文本
  function __cmApplySections(text, sections) {
    // 写出前也去掉 BOM，避免下一个读它的人（JSON.parse）再踩一次
    if (text && text.charCodeAt(0) === 0xFEFF) text = text.slice(1);
    // ★ 面板只覆盖 schema 里列出的字段，而段里可能还有我们没放进面板的键
    //   （debug_log / ai_drive_move / ai_war 之类）。所以这里**按已有值合并**，
    //   不是整段覆盖——否则点一次保存就把那些键删掉、悄悄退回代码默认值。
    let current = {};
    try { current = JSON.parse(__cmStripJsonc(text)) || {}; } catch (e) { current = {}; }

    for (const name of __CM_SECTIONS) {
      if (!(name in sections)) continue;
      const incoming = sections[name];
      if (incoming === null || typeof incoming !== 'object' || Array.isArray(incoming)) throw new Error('段 ' + name + ' 必须是对象');
      const existing = (current[name] && typeof current[name] === 'object' && !Array.isArray(current[name])) ? current[name] : {};
      const obj = Object.assign({}, existing, incoming);
      const body = JSON.stringify(obj, null, 2).replace(/\n/g, '\n  ');
      const range = __cmFindSection(text, name);
      if (range) {
        text = text.slice(0, range[0]) + body + text.slice(range[1] + 1);
      } else {
        // 没有这一段：插到根对象的最后一个 } 前面
        const close = text.lastIndexOf('}');
        if (close < 0) throw new Error('mod-config.json 结构异常');
        const head = text.slice(0, close).replace(/\s*$/, '');
        const needsComma = !head.endsWith('{');
        const tail = text.slice(close);
        text = head + (needsComma ? ',' : '') + '\n  "' + name + '": ' + body + '\n' + tail;
      }
    }
    // 改完必须仍是合法 JSONC
    JSON.parse(__cmStripJsonc(text));
    return text;
  }

  function __cmWrite(sections) {
    if (!sections || typeof sections !== 'object') throw new Error('参数为空');
    const file = __cmConfigPath();
    if (!__cmFs.existsSync(file)) throw new Error('mod-config.json 还没有生成，请先启动一次服务器');
    let text;
    try { text = __cmApplySections(__cmFs.readFileSync(file, 'utf8'), sections); }
    catch (e) { throw new Error('写入后校验失败，已放弃写入: ' + e.message); }

    const backup = file + '.bak-coopmods';
    if (!__cmFs.existsSync(backup)) {
      try { __cmFs.copyFileSync(file, backup); } catch (e) { /* ignore */ }
    }
    __cmFs.writeFileSync(file, text, 'utf8');
    return __cmRead();
  }

  function __cmLog(message) {
    try {
      const line = new Date().toISOString() + ' ' + String(message) + '\n';
      __cmFs.appendFileSync(__cmPath.join(__cmDataDir(), 'coop-mods.log'), line, 'utf8');
    } catch (e) { /* ignore */ }
  }

  __cmIpc.handle('coopmods:ping', () => ({ ok: true, version: '1' }));
  __cmIpc.handle('coopmods:load', () => __cmRead());
  __cmIpc.handle('coopmods:save', (event, sections) => {
    try {
      const result = __cmWrite(sections);
      __cmLog('saved sections: ' + Object.keys(sections || {}).join(','));
      return result;
    } catch (e) {
      __cmLog('save failed: ' + e.message);
      return { ok: false, error: e.message, path: __cmConfigPath(), dataDir: __cmDataDir() };
    }
  });
  __cmIpc.handle('coopmods:openDir', async () => {
    const err = await __cmShell.openPath(__cmDataDir());
    if (err) throw new Error(err);
    return true;
  });
  __cmIpc.handle('coopmods:log', (event, message) => { __cmLog(message); return true; });

  try {
    __cmLog('hook loaded');
    console.log('[coop-mods] main hook ready, config: ' + __cmConfigPath());
  } catch (e) {
    console.error('[coop-mods] ready log failed', e);
  }
} catch (__cmErr) {
  console.error('[coop-mods] main hook failed', __cmErr);
}
})();
/* ==== coop-mods:end ==== */
