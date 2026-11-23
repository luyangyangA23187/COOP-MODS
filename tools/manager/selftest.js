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

console.log('selftest OK: 8 组断言通过');
