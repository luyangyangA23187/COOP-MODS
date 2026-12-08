'use strict';

/* 直接从 main-append.js 抽函数，保证测试覆盖实际实现。 */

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

const slice = cut('const __CM_SECTIONS', 'function __cmRead') + '\n' + cut('function __cmApplySections', 'function __cmWrite');
const api = new Function(slice + '\nreturn { strip: __cmStripJsonc, find: __cmFindSection, apply: __cmApplySections };')();

// 字符串中的 // 和 /* 必须保留，不能当注释剥离。
const jsonc = `{
  // 行注释
  "a": "http://example.com/x",
  /* 块注释 */
  "b": 1
}`;
assert.deepStrictEqual(JSON.parse(api.strip(jsonc)), { a: 'http://example.com/x', b: 1 });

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

assert.strictEqual(api.find(withSection, 'nope'), null);

// 只能匹配根层键，值位置或深层同名键不能替换。
const tricky = `{ "a": "familyRules", "b": { "familyRules": 1 } }`;
assert.strictEqual(api.find(tricky, 'familyRules'), null, '深层/值位置不应命中');

const tricky2 = `{ "a": "familyRules", "familyRules": { "x": 1 } }`;
const r2 = api.find(tricky2, 'familyRules');
assert.ok(r2, '根层的真键应被找到');
assert.strictEqual(tricky2.slice(r2[0], r2[1] + 1), '{ "x": 1 }');

const candidates = [
  'D:\\File\\Documents\\Mount and Blade II Bannerlord\\CoopData\\mod-config.json',
  path.join(process.env.USERPROFILE || '', 'Documents', 'Mount and Blade II Bannerlord', 'CoopData', 'mod-config.json'),
];
const real = candidates.find((p) => p && fs.existsSync(p));
if (real) {
  const text = fs.readFileSync(real, 'utf8');
  const parsed = JSON.parse(api.strip(text));
  let found = 0;
  for (const name of ['familyRules', 'multipleFix', 'modOptions']) {
    const r = api.find(text, name);
    if (!r) continue;
    found++;
    const value = JSON.parse(api.strip(text.slice(r[0], r[1] + 1)));
    assert.deepStrictEqual(value, parsed[name], name + ' 的定位结果与整体解析不一致');
  }
  assert.ok(found >= 2, '真实配置里至少应能定位到 familyRules 和 multipleFix');
  console.log('真实配置演练通过: ' + real + '（定位到 ' + found + ' 个段）');
} else {
  console.log('跳过真实配置演练（找不到 mod-config.json）');
}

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
// 必须合并未列入面板的键，避免保存时静默删除 debug_log 等配置。
assert.deepStrictEqual(parsedAfter.familyRules, { old: true, a: 1, b: '二' }, '段应按已有值合并，未列出的键保留');
assert.deepStrictEqual(parsedAfter.difficulty, { x: 1 }, '其它段不能变');
assert.strictEqual(parsedAfter.keep, 'me', '其它键不能变');
assert.ok(after.includes('// 注释保留'), '注释应保留');

const noSection = `{
  "difficulty": {
    "x": 1
  }
}`;
const added = api.apply(noSection, { multipleFix: { skill_xp: 3 } });
const parsedAdded = JSON.parse(api.strip(added));
assert.deepStrictEqual(parsedAdded.multipleFix, { skill_xp: 3 }, '缺段应被插入');
assert.deepStrictEqual(parsedAdded.difficulty, { x: 1 }, '插入时其它段不能变');

const addedHoi = api.apply(noSection, { hoi: { war_sound_enabled: true, war_sound_volume: 55 } });
assert.deepStrictEqual(JSON.parse(api.strip(addedHoi)).hoi, { war_sound_enabled: true, war_sound_volume: 55 }, 'hoi 段应被插入');

const addedBi = api.apply(noSection, { battleImmersion: { enabled: true, force_host: false, horn_cooldown: 3 } });
assert.deepStrictEqual(JSON.parse(api.strip(addedBi)).battleImmersion, { enabled: true, force_host: false, horn_cooldown: 3 }, 'battleImmersion 段应被插入');

const again = api.apply(after, { familyRules: { a: 1, b: '二' } });
assert.strictEqual(again, after, '同样内容重复写入应幂等');

console.log('selftest-jsonc OK');
