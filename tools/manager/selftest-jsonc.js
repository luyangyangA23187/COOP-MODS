'use strict';

/* 自检：main-append.js 里的 JSONC 解析/定位逻辑。
 * 直接从 main-append.js 抽函数来跑（保证测的就是线上那份），不动任何文件。
 *
 *   node tools\manager\selftest-jsonc.js
 */

const assert = require('assert');
const fs = require('fs');
const path = require('path');

const source = fs.readFileSync(path.join(__dirname, 'main-append.js'), 'utf8');

function cut(from, to) {
  const a = source.indexOf(from);
  const b = source.indexOf(to);
  assert.ok(a >= 0 && b > a, '无法抽取: ' + from);
  return source.slice(a, b);
}

// 解析/定位 + 写入（都是纯函数，直接从 main-append.js 抽出来测，保证测的就是线上那份）
const slice = cut('const __CM_SECTIONS', 'function __cmRead') + '\n' + cut('function __cmApplySections', 'function __cmWrite');
const api = new Function(slice + '\nreturn { strip: __cmStripJsonc, find: __cmFindSection, apply: __cmApplySections };')();

// 1) 注释剥离：字符串里的 // 和 /* 不能被当成注释
const jsonc = `{
  // 行注释
  "a": "http://example.com/x",
  /* 块注释 */
  "b": 1
}`;
assert.deepStrictEqual(JSON.parse(api.strip(jsonc)), { a: 'http://example.com/x', b: 1 });

// 2) 定位已有的段（并确认返回的是对象的 [start,end]）
const withSection = `{
  "difficulty": { "x": 1 },
  "familyRules": {
    "ks": 1
  },
  "z": 2
}`;
const range = api.find(withSection, 'familyRules');
assert.ok(range, '应能找到 familyRules');
const body = withSection.slice(range[0], range[1] + 1);
assert.deepStrictEqual(JSON.parse(body), { ks: 1 });

// 3) 找不到的段返回 null
assert.strictEqual(api.find(withSection, 'nope'), null);

// 4) 只看根层（depth 1）的键；同名出现在值位置或更深层时不能误认
const tricky = `{ "a": "familyRules", "b": { "familyRules": 1 } }`;
assert.strictEqual(api.find(tricky, 'familyRules'), null, '深层/值位置不应命中');

const tricky2 = `{ "a": "familyRules", "familyRules": { "x": 1 } }`;
const r2 = api.find(tricky2, 'familyRules');
assert.ok(r2, '根层的真键应被找到');
assert.strictEqual(tricky2.slice(r2[0], r2[1] + 1), '{ "x": 1 }');

// 5) 对真实的 mod-config.json 做只读演练：定位 familyRules 并解析
const candidates = [
  'D:\\File\\Documents\\Mount and Blade II Bannerlord\\CoopData\\mod-config.json',
  path.join(process.env.USERPROFILE || '', 'Documents', 'Mount and Blade II Bannerlord', 'CoopData', 'mod-config.json'),
];
const real = candidates.find((p) => p && fs.existsSync(p));
if (real) {
  const text = fs.readFileSync(real, 'utf8');
  const parsed = JSON.parse(api.strip(text));
  let found = 0;
  for (const name of ['familyRules', 'xpMultiplier', 'modOptions']) {
    const r = api.find(text, name);
    if (!r) continue;
    found++;
    const value = JSON.parse(api.strip(text.slice(r[0], r[1] + 1)));
    assert.deepStrictEqual(value, parsed[name], name + ' 的定位结果与整体解析不一致');
  }
  assert.ok(found >= 2, '真实配置里至少应能定位到 familyRules 和 xpMultiplier');
  console.log('真实配置演练通过: ' + real + '（定位到 ' + found + ' 个段）');
} else {
  console.log('跳过真实配置演练（找不到 mod-config.json）');
}

// 6) 写入：已有段就替换，其它键和注释结构不受影响
const before = `{
  // 注释保留
  "difficulty": {
    "x": 1
  },
  "familyRules": {
    "old": true
  },
  "keep": "me"
}`;
const after = api.apply(before, { familyRules: { a: 1, b: '二' } });
const parsedAfter = JSON.parse(api.strip(after));
assert.deepStrictEqual(parsedAfter.familyRules, { a: 1, b: '二' }, '已有段应被替换');
assert.deepStrictEqual(parsedAfter.difficulty, { x: 1 }, '其它段不能变');
assert.strictEqual(parsedAfter.keep, 'me', '其它键不能变');
assert.ok(after.includes('// 注释保留'), '注释应保留');

// 7) 写入：段不存在时插入（不是覆盖整个文件）
const noSection = `{
  "difficulty": {
    "x": 1
  }
}`;
const added = api.apply(noSection, { xpMultiplier: { skill_xp: 3 } });
const parsedAdded = JSON.parse(api.strip(added));
assert.deepStrictEqual(parsedAdded.xpMultiplier, { skill_xp: 3 }, '缺段应被插入');
assert.deepStrictEqual(parsedAdded.difficulty, { x: 1 }, '插入时其它段不能变');

// 8) 写入后再写一次（幂等）：第二次不应改动文本
const again = api.apply(after, { familyRules: { a: 1, b: '二' } });
assert.strictEqual(again, after, '同样内容重复写入应幂等');

console.log('selftest-jsonc OK');
