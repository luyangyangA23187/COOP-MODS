/* 模组配置 —— 管理器里的独立 tab（由 apply.ps1 注入 index.html）
 *
 * 设计原则：不碰 Coop 的页面与代码。本脚本只做三件事：
 *   1) 在左侧导航里追加一个「模组」入口（找不到导航就退化成右下角浮动按钮）
 *   2) 点开是一个自绘的覆盖层面板，字段来自 coop-mods-schema.js
 *   3) 通过 window.coopMods（preload 桥）读写 CoopData\mod-config.json 的自定义段
 *
 * 找不到 bridge / schema 时静默退出，不影响管理器本身。
 */
(function () {
  'use strict';

  var LOG_TAG = '[coop-mods]';
  var SCHEMA = window.__COOP_MODS_SCHEMA__;
  var bridge = null;
  var panel = null;
  var navHost = null;
  var navButton = null;
  var opening = false;

  function log(msg) {
    try { console.log(LOG_TAG, msg); } catch (e) {}
    try { if (bridge && bridge.log) bridge.log(String(msg)); } catch (e) {}
  }

  function el(tag, style, text) {
    var node = document.createElement(tag);
    if (style) node.setAttribute('style', style);
    if (text != null) node.textContent = text;
    return node;
  }

  // ── 样式（注入一次）────────────────────────────────────────────
  function ensureStyle() {
    if (document.getElementById('coop-mods-style')) return;
    var css = [
      '#coop-mods-overlay{position:fixed;inset:0;z-index:2147483000;display:none;align-items:center;justify-content:center;background:rgba(3,5,9,.72);backdrop-filter:blur(2px);}',
      '#coop-mods-overlay.open{display:flex;}',
      '#coop-mods-panel{width:min(1020px,94vw);max-height:88vh;display:flex;flex-direction:column;background:#0d1117;color:#e6e9ef;border:1px solid rgba(212,175,55,.35);border-radius:6px;box-shadow:0 24px 80px rgba(0,0,0,.6);font-family:"Segoe UI","Microsoft YaHei",sans-serif;}',
      '#coop-mods-panel header{display:flex;align-items:center;gap:12px;padding:14px 18px;border-bottom:1px solid rgba(255,255,255,.08);}',
      '#coop-mods-panel header h2{margin:0;font-size:14px;letter-spacing:.18em;text-transform:uppercase;color:#d4af37;font-weight:600;}',
      '#coop-mods-panel header .sub{font-size:12px;color:#8b93a7;flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}',
      '#coop-mods-body{padding:16px 18px;overflow:auto;}',
      '#coop-mods-body section{margin-bottom:22px;}',
      '#coop-mods-body h3{margin:0 0 4px;font-size:13px;color:#d4af37;letter-spacing:.12em;text-transform:uppercase;}',
      '#coop-mods-body p.note{margin:0 0 12px;font-size:12px;color:#8b93a7;line-height:1.6;}',
      '.cm-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:12px 18px;}',
      '.cm-field{display:flex;gap:10px;align-items:flex-start;padding:8px 10px;border:1px solid rgba(255,255,255,.06);border-radius:4px;background:rgba(255,255,255,.02);}',
      '.cm-field .txt{flex:1;min-width:0;}',
      '.cm-field label{display:block;font-size:12.5px;color:#dfe3ea;}',
      '.cm-field small{display:block;margin-top:3px;font-size:11.5px;color:#7f889c;line-height:1.5;}',
      '.cm-field input[type=number],.cm-field input[type=text]{width:104px;height:30px;background:#080b10;color:#e6e9ef;border:1px solid rgba(255,255,255,.14);border-radius:3px;padding:0 8px;font-size:13px;}',
      '.cm-field input[type=range]{width:150px;accent-color:#d4af37;}',
      '.cm-range{display:flex;align-items:center;gap:8px;}',
      '.cm-range .val{min-width:38px;text-align:right;font-size:12px;color:#d4af37;}',
      '.cm-preview{display:flex;align-items:center;gap:10px;margin-top:10px;}',
      '.cm-preview .status{font-size:12px;color:#7f889c;}',
      '.cm-field input[type=checkbox]{width:16px;height:16px;margin-top:2px;accent-color:#d4af37;}',
      '#coop-mods-panel footer{display:flex;gap:10px;align-items:center;padding:12px 18px;border-top:1px solid rgba(255,255,255,.08);}',
      '#coop-mods-panel footer .path{flex:1;min-width:0;font-size:11.5px;color:#7f889c;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;}',
      '#coop-mods-panel button{height:34px;padding:0 14px;border-radius:3px;border:1px solid rgba(255,255,255,.16);background:rgba(255,255,255,.04);color:#e6e9ef;font-size:13px;cursor:pointer;}',
      '#coop-mods-panel button.primary{background:#d4af37;border-color:#d4af37;color:#111;font-weight:600;}',
      '#coop-mods-panel button:disabled{opacity:.5;cursor:default;}',
      '#coop-mods-msg{font-size:12px;color:#7f889c;min-height:16px;}',
      '#coop-mods-fab{position:fixed;right:18px;bottom:18px;z-index:2147482999;height:36px;padding:0 14px;border-radius:18px;border:1px solid rgba(212,175,55,.5);background:#0d1117;color:#d4af37;font:600 12px "Segoe UI","Microsoft YaHei",sans-serif;letter-spacing:.12em;cursor:pointer;}',
    ].join('\n');
    var style = el('style', null, css);
    style.id = 'coop-mods-style';
    document.head.appendChild(style);
  }

  // ── 数据 ───────────────────────────────────────────────────────
  function defaults(section) {
    var out = {};
    (section.fields || []).forEach(function (f) { out[f.key] = f.default; });
    return out;
  }

  function mergedValues(sectionKey, loaded) {
    var schema = SCHEMA.sections[sectionKey] || { fields: [] };
    var base = defaults(schema);
    var values = (loaded && loaded[sectionKey]) || {};
    (schema.fields || []).forEach(function (f) {
      if (values[f.key] !== undefined && values[f.key] !== null) base[f.key] = values[f.key];
    });
    return base;
  }

  // ── 面板 ───────────────────────────────────────────────────────
  function buildPanel() {
    if (panel) return panel;
    ensureStyle();

    var overlay = el('div');
    overlay.id = 'coop-mods-overlay';
    overlay.addEventListener('mousedown', function (e) {
      if (e.target === overlay) close();
    });

    var box = el('div');
    box.id = 'coop-mods-panel';
    var header = el('header');
    var h2 = el('h2', null, '模组配置');
    var sub = el('div', 'sub');
    sub.className = 'sub';
    sub.textContent = 'CoopFamily / MultipleFix / AffixLoot / LivingCharacters / HOI 的自定义段（与 Coop 自己的配置互不影响）';
    var closeBtn = el('button', null, '关闭');
    closeBtn.addEventListener('click', close);
    header.appendChild(h2);
    header.appendChild(sub);
    header.appendChild(closeBtn);

    var body = el('div');
    body.id = 'coop-mods-body';

    var footer = el('footer');
    var pathEl = el('div');
    pathEl.className = 'path';
    var msg = el('div');
    msg.id = 'coop-mods-msg';
    var reload = el('button', null, '重新读取');
    reload.addEventListener('click', loadInto);
    var openDir = el('button', null, '打开目录');
    openDir.addEventListener('click', function () {
      if (bridge && bridge.openDir) bridge.openDir().catch(function (e) { msg.textContent = String(e && e.message || e); });
    });
    var save = el('button', 'primary', '保存');
    save.addEventListener('click', doSave);
    footer.appendChild(pathEl);
    footer.appendChild(msg);
    footer.appendChild(reload);
    footer.appendChild(openDir);
    footer.appendChild(save);

    box.appendChild(header);
    box.appendChild(body);
    box.appendChild(footer);
    overlay.appendChild(box);
    document.body.appendChild(overlay);

    overlay.addEventListener('keydown', function (e) {
      if (e.key === 'Escape') close();
    });

    panel = { overlay: overlay, box: box, body: body, path: pathEl, msg: msg, save: save };
    return panel;
  }

  function buildHoiPreview(sectionValues) {
    var row = el('div');
    row.className = 'cm-preview';
    var btn = el('button', null, '▶ 试听当前音量');
    var status = el('span', null, '试听文件：hoi-declare-war.wav');
    status.className = 'status';
    var audio = new Audio('./hoi-declare-war.wav');
    audio.preload = 'auto';
    audio.addEventListener('error', function () {
      status.textContent = '试听文件缺失：重跑 tools\\manager\\apply.ps1 会从 HOI 模块拷入。';
    });
    btn.addEventListener('click', function () {
      var v = Number(sectionValues && sectionValues.war_sound_volume);
      if (!isFinite(v)) v = 70;
      v = Math.max(0, Math.min(100, v));
      audio.volume = v / 100;
      try { audio.currentTime = 0; } catch (e) { /* ignore */ }
      try {
        if (v <= 0) {
          status.textContent = '当前音量 0%，听不到';
          return;
        }
        status.textContent = '正在试听：' + v + '%';
        var p = audio.play();
        if (p && p.catch) {
          p.catch(function (e) { status.textContent = '播放失败：' + ((e && e.message) || e); });
        }
      } catch (e) {
        status.textContent = '播放失败：' + e;
      }
    });
    row.appendChild(btn);
    row.appendChild(status);
    return row;
  }

  function renderSections(values) {
    var body = panel.body;
    body.textContent = '';
    Object.keys(SCHEMA.sections).forEach(function (sectionKey) {
      var section = SCHEMA.sections[sectionKey];
      var container = el('section');
      container.appendChild(el('h3', null, section.title || sectionKey));
      if (section.note) container.appendChild(el('p', 'note', section.note));

      var grid = el('div');
      grid.className = 'cm-grid';

      (section.fields || []).forEach(function (field) {
        var row = el('div');
        row.className = 'cm-field';
        var txt = el('div');
        txt.className = 'txt';
        var label = el('label', null, field.label || field.key);
        var hint = el('small', null, field.description || ('键：' + sectionKey + '.' + field.key));
        txt.appendChild(label);
        txt.appendChild(hint);

        var input;
        var control = null;
        if (field.type === 'bool') {
          input = el('input');
          input.type = 'checkbox';
          input.checked = !!values[sectionKey][field.key];
          input.addEventListener('change', function () { values[sectionKey][field.key] = input.checked; });
          control = input;
        } else if (field.type === 'range') {
          var rangeWrap = el('div');
          rangeWrap.className = 'cm-range';
          input = el('input');
          input.type = 'range';
          if (field.min !== undefined) input.min = String(field.min);
          if (field.max !== undefined) input.max = String(field.max);
          input.step = String(field.step !== undefined ? field.step : 1);
          input.value = values[sectionKey][field.key];
          var rangeValue = el('span', null, String(input.value));
          rangeValue.className = 'val';
          input.addEventListener('input', function () {
            var n = Number(input.value);
            var v = isNaN(n) ? field.default : n;
            values[sectionKey][field.key] = v;
            rangeValue.textContent = String(v);
          });
          input.addEventListener('change', function () {
            var n = Number(input.value);
            values[sectionKey][field.key] = isNaN(n) ? field.default : n;
          });
          rangeWrap.appendChild(input);
          rangeWrap.appendChild(rangeValue);
          control = rangeWrap;
        } else if (field.type === 'number') {
          input = el('input');
          input.type = 'number';
          if (field.min !== undefined) input.min = String(field.min);
          if (field.max !== undefined) input.max = String(field.max);
          input.step = String(field.step !== undefined ? field.step : 1);
          input.value = values[sectionKey][field.key];
          input.addEventListener('change', function () {
            var n = Number(input.value);
            values[sectionKey][field.key] = isNaN(n) ? field.default : n;
          });
          control = input;
        } else {
          input = el('input');
          input.type = 'text';
          input.value = values[sectionKey][field.key] == null ? '' : String(values[sectionKey][field.key]);
          input.addEventListener('change', function () { values[sectionKey][field.key] = input.value; });
          control = input;
        }
        input.setAttribute('data-section', sectionKey);
        input.setAttribute('data-key', field.key);

        row.appendChild(txt);
        row.appendChild(control || input);
        grid.appendChild(row);
      });

      container.appendChild(grid);
      if (sectionKey === 'hoi') {
        container.appendChild(buildHoiPreview(values[sectionKey]));
      }
      body.appendChild(container);
    });
  }

  function collect() {
    var result = {};
    Object.keys(SCHEMA.sections).forEach(function (sectionKey) {
      result[sectionKey] = {};
      (SCHEMA.sections[sectionKey].fields || []).forEach(function (field) {
        var input = panel.body.querySelector('[data-section="' + sectionKey + '"][data-key="' + field.key + '"]');
        if (!input) return;
        if (field.type === 'bool') result[sectionKey][field.key] = !!input.checked;
        else if (field.type === 'number' || field.type === 'range') {
          var n = Number(input.value);
          result[sectionKey][field.key] = isNaN(n) ? field.default : n;
        } else result[sectionKey][field.key] = input.value;
      });
    });
    return result;
  }

  function loadInto() {
    if (!bridge) return;
    panel.msg.textContent = '读取中…';
    bridge.load().then(function (res) {
      if (!res || !res.ok) {
        panel.msg.textContent = (res && res.error) || '读取失败';
        panel.path.textContent = (res && res.path) || '';
        return;
      }
      panel.path.textContent = res.path;
      panel.msg.textContent = '已读取 ' + new Date().toLocaleTimeString();
      renderSections({
        familyRules: mergedValues('familyRules', res.sections),
        multipleFix: mergedValues('multipleFix', res.sections),
      affixLoot: mergedValues('affixLoot', res.sections),
        livingCharacters: mergedValues('livingCharacters', res.sections),
        battleImmersion: mergedValues('battleImmersion', res.sections),
        hoi: mergedValues('hoi', res.sections),
      });
    }).catch(function (e) {
      panel.msg.textContent = '读取失败：' + String(e && e.message || e);
    });
  }

  function doSave() {
    if (!bridge) return;
    var payload = collect();
    panel.save.disabled = true;
    panel.msg.textContent = '保存中…';
    bridge.save(payload).then(function (res) {
      panel.save.disabled = false;
      if (!res || !res.ok) {
        panel.msg.textContent = '保存失败：' + ((res && res.error) || '未知错误');
        return;
      }
      panel.path.textContent = res.path;
      panel.msg.textContent = '已保存。重启服务器后生效（客户端不用改配置）';
      log('saved');
    }).catch(function (e) {
      panel.save.disabled = false;
      panel.msg.textContent = '保存失败：' + String(e && e.message || e);
    });
  }

  function open() {
    if (!bridge || !SCHEMA) return;
    buildPanel();
    panel.overlay.classList.add('open');
    loadInto();
  }

  function close() {
    if (panel) panel.overlay.classList.remove('open');
  }

  // ── 导航入口 ───────────────────────────────────────────────────
  var KNOWN = ['仪表盘', 'Dashboard', '存档', 'Saves', '作弊指令', 'Cheats', '服务器配置', 'Server Config',
    '模组配置', 'Mod Config', '模组', 'Mods', '日志', 'Logs', '设置', 'Settings'];

  function findNavTemplate() {
    var nodes = document.querySelectorAll('button, a, [role="tab"], [role="button"]');
    var hits = [];
    for (var i = 0; i < nodes.length; i++) {
      var text = (nodes[i].textContent || '').trim();
      if (KNOWN.indexOf(text) >= 0) hits.push(nodes[i]);
    }
    if (hits.length < 2) return null;
    // 找共同父节点（导航容器）
    var parent = hits[0].parentElement;
    return parent ? { template: hits[0], parent: parent } : null;
  }

  function attachNav() {
    var found = findNavTemplate();
    if (!found) return false;
    navHost = found.parent;
    if (navButton && navButton.parentElement === navHost) return true;

    var btn = found.template.cloneNode(true);
    btn.removeAttribute('aria-current');
    btn.classList.remove('active');
    // 清掉内部的图标/文字结构，只保留外观
    var spans = btn.querySelectorAll('span,div,svg');
    for (var i = 0; i < spans.length; i++) {
      if (spans[i].tagName.toLowerCase() === 'svg') spans[i].remove();
      else if (!spans[i].children.length) spans[i].textContent = '';
    }
    var textNode = null;
    for (var j = 0; j < btn.childNodes.length; j++) {
      if (btn.childNodes[j].nodeType === 3) { textNode = btn.childNodes[j]; break; }
    }
    if (textNode) textNode.textContent = '模组';
    else btn.appendChild(document.createTextNode('模组'));
    if (!btn.textContent.trim()) btn.textContent = '模组';

    btn.addEventListener('click', function (e) {
      e.preventDefault();
      e.stopPropagation();
      open();
    });
    // 插到「设置」之后（最后一个已知项后面），没有就追加到末尾
    navHost.appendChild(btn);
    navButton = btn;
    log('nav entry attached');
    return true;
  }

  function attachFab() {
    if (document.getElementById('coop-mods-fab')) return;
    var fab = el('button', null, '模组配置');
    fab.id = 'coop-mods-fab';
    fab.addEventListener('click', open);
    document.body.appendChild(fab);
    log('nav not found, floating button used');
  }

  // ── 启动 ───────────────────────────────────────────────────────
  function start() {
    if (!SCHEMA) { log('schema missing, skip'); return; }
    var tries = 0;
    (function wait() {
      bridge = window.coopMods || null;
      if (bridge) { boot(); return; }
      if (++tries > 60) { log('bridge missing, skip'); return; }
      setTimeout(wait, 250);
    })();
  }

  function boot() {
    log('booted, sections=' + Object.keys(SCHEMA.sections).join(','));
    ensureStyle();
    var attached = false;
    try { attached = attachNav(); } catch (e) { log('attachNav failed: ' + e); }

    var attempts = 0;
    var timer = setInterval(function () {
      if (!attached && attempts++ < 40) {
        try { attached = attachNav(); } catch (e) { /* ignore */ }
        if (attached) clearInterval(timer);
      } else if (!attached) {
        clearInterval(timer);
        attachFab();
      }
    }, 500);

    // React 重渲染可能把我们插的导航项冲掉，补回去
    var mo = new MutationObserver(function () {
      if (!attached) return;
      if (!navButton || !document.contains(navButton)) {
        try { attachNav(); } catch (e) { /* ignore */ }
      }
    });
    try { mo.observe(document.body, { childList: true, subtree: true }); } catch (e) {}
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
