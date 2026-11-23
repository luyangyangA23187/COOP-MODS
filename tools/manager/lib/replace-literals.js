'use strict';

/**
 * 只替换「完整的字符串字面量」，并且默认只在**已知 UI 属性**后面替换。
 *
 * 直接按字典全文替换会坏功能，实测踩到两处：
 *   1) 字典里的 "Delete" 同时是 React 键盘映射表的值（Del:`Delete`、46:`Delete`）；
 *   2) 字典里的 "Realistic" 同时是难度枚举的存储值（value:`Realistic`），
 *      替换后设置项读不到原值。
 *
 * 所以默认策略（safe 模式）：字面量前面必须是 children: / label: / title: /
 * placeholder: / description: / text: / summary: / tooltip: / message: / caption: /
 * hint: / note: / confirmText: / cancelText: / emptyText: / subtitle:
 * —— 这些才是"给人看的文案"。
 *
 * `aggressive` 模式额外允许长词（≥8 字符或含空格）出现在任意位置。风险自负：
 * 枚举值/协议字符串也可能被改掉。
 *
 * @param {string} text
 * @param {Record<string,string>} map  英文原文 → 中文
 * @param {{aggressive?:boolean}} [opts]
 */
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

        // 属性名位置（后面紧跟 ':'）永远不动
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
