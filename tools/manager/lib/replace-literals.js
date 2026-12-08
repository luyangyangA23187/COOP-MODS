'use strict';

/** 默认仅替换已知 UI 属性，避免改 React 键盘映射和难度枚举；aggressive 可能改枚举/协议字符串。 */
const UI_PROP_RE = /(?:children|label|title|placeholder|description|text|summary|tooltip|message|caption|hint|note|subtitle|confirmText|cancelText|emptyText)\s*:\s*$/;

function isLongEnough(en) {
  return en.length >= 8 || en.indexOf(' ') >= 0;
}

function replaceLiterals(text, map, opts) {
  const aggressive = !!(opts && opts.aggressive);
  const keys = Object.keys(map).filter((k) => k && k.length >= 2).sort((a, b) => b.length - a.length);
  let hitKeys = 0;
  let hitCount = 0;
  const missed = [];
  const skipped = [];

  for (const en of keys) {
    const cn = map[en];
    if (typeof cn !== 'string' || !cn || cn === en) continue;

    const allowAnywhere = aggressive && isLongEnough(en);
    let touched = false;
    let blocked = 0;

    for (const q of ['"', "'", '`']) {
      const needle = q + en + q;
      if (!text.includes(needle)) continue;

      let out = '';
      let i = 0;
      let replaced = 0;
      for (;;) {
        const p = text.indexOf(needle, i);
        if (p < 0) { out += text.slice(i); break; }
        const end = p + needle.length;

        let k = end;
        while (k < text.length && /\s/.test(text[k])) k++;
        if (text[k] === ':') { out += text.slice(i, end); i = end; blocked++; continue; }

        if (!allowAnywhere && !UI_PROP_RE.test(text.slice(Math.max(0, p - 40), p))) {
          out += text.slice(i, end);
          i = end;
          blocked++;
          continue;
        }

        out += text.slice(i, p) + q + cn + q;
        i = end;
        replaced++;
      }
      if (replaced > 0) {
        text = out;
        touched = true;
        hitCount += replaced;
      }
    }

    if (touched) hitKeys++;
    else if (blocked > 0) skipped.push(en);
    else missed.push(en);
  }

  return { text, hitKeys, hitCount, missed, skipped, total: keys.length };
}

module.exports = { replaceLiterals, isLongEnough };
