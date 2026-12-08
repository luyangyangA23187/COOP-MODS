'use strict';

/* 自检：字典重放的替换器只动「UI 文案字面量」。
 * 跑法：node tools\manager\selftest.js
 */

const assert = require('assert');
const { replaceLiterals } = require('./lib/replace-literals');

const map = {
  Dashboard: '仪表盘',
  'Server Config': '服务器配置',
  Saves: '存档',
  Delete: '删除',
  Realistic: '写实',
};

// 1) 已知 UI 属性后面的文案要替换（双引号/单引号/模板串）
let out = replaceLiterals('children:"Dashboard",label:"Server Config",children:`Dashboard`', map);
assert.strictEqual(out.hitKeys, 2, 'Dashboard + Server Config 应命中');
assert.ok(out.text.includes('children:"仪表盘"') && out.text.includes('label:"服务器配置"') && out.text.includes('`仪表盘`'));

// 2) 非 UI 属性（value:/Del:/46:）一律不替换 —— 枚举值和键盘映射表
out = replaceLiterals('{value:`Realistic`,label:"写实"},Del:`Delete`,46:`Delete`,x:"Dashboard"', map);
assert.ok(out.text.includes('value:`Realistic`'), '枚举值不能翻译');
assert.ok(out.text.includes('Del:`Delete`'), '键盘映射表不能翻译');
assert.ok(out.text.includes('46:`Delete`'), '键盘映射表不能翻译');
assert.ok(out.text.includes('x:"Dashboard"'), '非 UI 属性默认不翻译');

// 3) 属性名位置（紧跟冒号）永远不替换
out = replaceLiterals('{"Saves":1},children:"Saves"', map);
assert.ok(out.text.includes('{"Saves":1}'), '属性名不能被替换');
assert.ok(out.text.includes('children:"存档"'), 'children 值要替换');

// 4) aggressive 模式：长词可以出现在任意位置，但枚举/映射仍不动
out = replaceLiterals('value:`Realistic`,children:`Realistic`', map, { aggressive: true });
assert.ok(out.text.includes('value:`写实`'), 'aggressive 下长词任意位置替换（已知风险）');
out = replaceLiterals('Del:`Delete`', map, { aggressive: true });
assert.ok(out.text.includes('Del:`Delete`'), 'aggressive 也不动短词映射');

// 5) 通道名/ID（不在字典里）不受影响
out = replaceLiterals('invoke("mod-config:load"),children:"Dashboard"', map);
assert.ok(out.text.includes('"mod-config:load"'), '通道名不能变');
assert.ok(out.text.includes('children:"仪表盘"'), '文案要变');

// 6) 幂等：翻译过再跑一次不会再命中
const once = replaceLiterals('children:"Dashboard"', map).text;
const twice = replaceLiterals(once, map).text;
assert.strictEqual(once, twice, '重复执行应幂等');

// 7) 中文与英文相同的词条直接跳过
out = replaceLiterals('children:"Game Saves"', { 'Game Saves': 'Game Saves' });
assert.strictEqual(out.hitCount, 0, '相同值不应算替换');

// 8) 被上下文挡掉的词条要能报出来（skipped）
out = replaceLiterals('Del:`Delete`', map);
assert.ok(out.skipped.includes('Delete'), '被挡掉的词条应出现在 skipped');

// 9) MultipleFix 按功能分 6 个内部页签；字段只改展示位置，配置键不丢、不重复
const schema = JSON.parse(require('fs').readFileSync(require('path').join(__dirname, 'schema.json'), 'utf8'));
const multipleFix = schema.sections.multipleFix;
const groupedKeys = multipleFix.groups.flatMap(group => group.fields);
assert.strictEqual(groupedKeys.length, multipleFix.fields.length, '分组字段总数必须一致');
assert.strictEqual(new Set(groupedKeys).size, groupedKeys.length, '分组字段不能重复');
groupedKeys.forEach(key => assert.ok(multipleFix.fields.some(field => field.key === key), '未知分组字段：' + key));
assert.deepStrictEqual(multipleFix.pages.map(page => page.id),
  ['growth', 'clan', 'kingdom', 'battle', 'roles', 'system']);
assert.deepStrictEqual(multipleFix.pages.map(page => page.title),
  ['成长', '家族', '王国', '战斗', '角色', '排障']);
const multiplePageIds = new Set(multipleFix.pages.map(page => page.id));
multipleFix.groups.forEach(group => assert.ok(multiplePageIds.has(group.page), '分组缺少有效功能页：' + group.title));
const expectedMultipleBasic = { growth: 8, clan: 4, kingdom: 2, battle: 4, roles: 4, system: 1 };
for (const [page, expected] of Object.entries(expectedMultipleBasic)) {
  const count = multipleFix.groups.filter(group => group.page === page && !group.advanced)
    .flatMap(group => group.fields).length;
  assert.strictEqual(count, expected, 'MultipleFix ' + page + ' 首页核心项数量不符合约定');
}
assert.strictEqual(multipleFix.groups.filter(group => group.advanced).flatMap(group => group.fields).length, 10,
  'MultipleFix 的 10 个细调项必须进入高级设置');
const multipleFields = new Map(multipleFix.fields.map(field => [field.key, field]));
const minimumLearningRate = multipleFields.get('minimum_learning_rate');
assert.ok(minimumLearningRate && minimumLearningRate.default === 0.3
  && minimumLearningRate.min === 0 && minimumLearningRate.max === 1,
  '最低学习效率必须默认 0.3，范围 0~1');
for (const key of ['mastery_enable', 'mastery_companions', 'mastery_ai_lords', 'mastery_auto_companions',
  'mastery_start_offset', 'mastery_level_step', 'skill_limit_display', 'hero_list_markers']) {
  assert.ok(multipleFields.has(key), 'MultipleFix 缺少成长/角色字段：' + key);
}

// 10) LivingCharacters 合并战术后仍按常用/高级分组；旧独立页面必须消失
const living = schema.sections.livingCharacters;
const livingKeys = living.groups.flatMap(group => group.fields);
assert.strictEqual(livingKeys.length, living.fields.length, 'LC 分组字段总数必须一致');
assert.strictEqual(new Set(livingKeys).size, livingKeys.length, 'LC 分组字段不能重复');
livingKeys.forEach(key => assert.ok(living.fields.some(field => field.key === key), '未知 LC 分组字段：' + key));
assert.ok(!schema.sections.warCouncil, 'WarCouncil 不应再有独立配置页');
assert.ok(living.groups.filter(group => group.advanced).length >= 5, '高级参数必须默认折叠');
const livingBasic = living.groups.filter(group => !group.advanced).flatMap(group => group.fields);
for (const key of ['ai_tactics', 'ai_tactics_caution', 'ai_drive', 'memory_enable']) {
  assert.ok(livingBasic.includes(key), '常用视图缺少核心字段：' + key);
}
assert.strictEqual(livingBasic.length, 7, 'LC 首页只保留 7 个核心选项');
const managerSource = require('fs').readFileSync(require('path').join(__dirname, 'coop-mods.js'), 'utf8');
assert.ok(managerSource.includes('cm-advanced-hub'), '高级参数必须收进唯一的高级设置入口');
assert.ok(managerSource.includes('高级设置（一般不用动）'), '高级设置入口必须有明确文案');
assert.ok(managerSource.includes('data-subsection-panel') && managerSource.includes('activateSubsection'),
  'MultipleFix 功能页签必须有独立的显示切换逻辑');
assert.ok(managerSource.includes('advancedHubs[pageKey]'), '高级设置必须归属当前功能页，不能全模组混放');

// 11) 其余模组也按核心/高级分组；HOI 只有两项，不强造高级入口
const expectedBasicCounts = { familyRules: 7, affixLoot: 7, livingCharacters: 7, battleImmersion: 12, hoi: 2 };
for (const [sectionKey, expectedBasicCount] of Object.entries(expectedBasicCounts)) {
  const section = schema.sections[sectionKey];
  assert.ok(section.groups && section.groups.length, sectionKey + ' 缺少分组');
  assert.ok(section.tabTitle && section.tabTitle.length <= 8, sectionKey + ' 缺少简短页签名');
  const keys = section.groups.flatMap(group => group.fields);
  assert.strictEqual(keys.length, section.fields.length, sectionKey + ' 分组字段总数必须一致');
  assert.strictEqual(new Set(keys).size, keys.length, sectionKey + ' 分组字段不能重复');
  keys.forEach(key => assert.ok(section.fields.some(field => field.key === key), sectionKey + ' 未知分组字段：' + key));
  const basicCount = section.groups.filter(group => !group.advanced).flatMap(group => group.fields).length;
  assert.strictEqual(basicCount, expectedBasicCount, sectionKey + ' 首页核心项数量不符合约定');
  const advancedCount = section.groups.filter(group => group.advanced).flatMap(group => group.fields).length;
  if (sectionKey === 'hoi') assert.strictEqual(advancedCount, 0, 'HOI 不需要高级设置');
  else assert.ok(advancedCount > 0, sectionKey + ' 缺少高级设置分组');
}
assert.ok(multipleFix.groups.filter(group => group.page === 'battle' && group.advanced).length === 3,
  '战斗页的动画、实验缓存与无人马细则必须分别折叠');

console.log('selftest OK: 11 组断言通过');
