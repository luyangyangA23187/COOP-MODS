'use strict';


const assert = require('assert');
const { replaceLiterals } = require('./lib/replace-literals');

const map = {
  Dashboard: '仪表盘',
  'Server Config': '服务器配置',
  Saves: '存档',
  Delete: '删除',
  Realistic: '写实',
};

let out = replaceLiterals('children:"Dashboard",label:"Server Config",children:`Dashboard`', map);
assert.strictEqual(out.hitKeys, 2, 'Dashboard + Server Config 应命中');
assert.ok(out.text.includes('children:"仪表盘"') && out.text.includes('label:"服务器配置"') && out.text.includes('`仪表盘`'));

// 枚举、键盘映射、通道名和 ID 都是行为数据，翻译会破坏功能。
out = replaceLiterals('{value:`Realistic`,label:"写实"},Del:`Delete`,46:`Delete`,x:"Dashboard"', map);
assert.ok(out.text.includes('value:`Realistic`'), '枚举值不能翻译');
assert.ok(out.text.includes('Del:`Delete`'), '键盘映射表不能翻译');
assert.ok(out.text.includes('46:`Delete`'), '键盘映射表不能翻译');
assert.ok(out.text.includes('x:"Dashboard"'), '非 UI 属性默认不翻译');

// 属性名是程序契约，不能翻译。
out = replaceLiterals('{"Saves":1},children:"Saves"', map);
assert.ok(out.text.includes('{"Saves":1}'), '属性名不能被替换');
assert.ok(out.text.includes('children:"存档"'), 'children 值要替换');

out = replaceLiterals('value:`Realistic`,children:`Realistic`', map, { aggressive: true });
assert.ok(out.text.includes('value:`写实`'), 'aggressive 下长词任意位置替换（已知风险）');
out = replaceLiterals('Del:`Delete`', map, { aggressive: true });
assert.ok(out.text.includes('Del:`Delete`'), 'aggressive 也不动短词映射');

out = replaceLiterals('invoke("mod-config:load"),children:"Dashboard"', map);
assert.ok(out.text.includes('"mod-config:load"'), '通道名不能变');
assert.ok(out.text.includes('children:"仪表盘"'), '文案要变');

const once = replaceLiterals('children:"Dashboard"', map).text;
const twice = replaceLiterals(once, map).text;
assert.strictEqual(once, twice, '重复执行应幂等');

out = replaceLiterals('children:"Game Saves"', { 'Game Saves': 'Game Saves' });
assert.strictEqual(out.hitCount, 0, '相同值不应算替换');

out = replaceLiterals('Del:`Delete`', map);
assert.ok(out.skipped.includes('Delete'), '被挡掉的词条应出现在 skipped');

// MultipleFix 分组只能改展示位置，配置键必须保留且不重复。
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
const expectedMultipleBasic = { growth: 10, clan: 3, kingdom: 1, battle: 6, roles: 5, system: 1 };
for (const [page, expected] of Object.entries(expectedMultipleBasic)) {
  const count = multipleFix.groups.filter(group => group.page === page && !group.advanced)
    .flatMap(group => group.fields).length;
  assert.strictEqual(count, expected, 'MultipleFix ' + page + ' 首页核心项数量不符合约定');
}
assert.strictEqual(multipleFix.groups.filter(group => group.advanced).flatMap(group => group.fields).length, 13,
  'MultipleFix 的 13 个细调项必须进入高级设置');
const multipleFields = new Map(multipleFix.fields.map(field => [field.key, field]));
const minimumLearningRate = multipleFields.get('minimum_learning_rate');
assert.ok(minimumLearningRate && minimumLearningRate.default === 0.3
  && minimumLearningRate.min === 0 && minimumLearningRate.max === 1,
  '最低学习效率必须默认 0.3，范围 0~1');
for (const key of ['mastery_enable', 'mastery_companions', 'mastery_ai_lords', 'mastery_auto_companions',
  'mastery_start_offset', 'mastery_level_step', 'skill_limit_display', 'hero_list_markers']) {
  assert.ok(multipleFields.has(key), 'MultipleFix 缺少成长/角色字段：' + key);
}
const smithingSpeed = multipleFields.get('smithing_part_learning_speed');
assert.ok(smithingSpeed && smithingSpeed.default === 3 && smithingSpeed.min === 0.1 && smithingSpeed.max === 20,
  '锻造零件研究速度必须默认 3，范围 0.1~20');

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

const expectedBasicCounts = { familyRules: 7, affixLoot: 7, livingCharacters: 7, battleImmersion: 13, hoi: 2 };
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

// 必须用真实 .mjs 建立 IPC 桥，避免文本检查漏掉 Electron 运行时错误。
const fs = require('fs');
const path = require('path');
const os = require('os');
const { spawnSync } = require('child_process');
const tempRoot = fs.mkdtempSync(path.join(os.tmpdir(), 'coop-mods-manager-selftest-'));
try {
  const preloadDir = path.join(tempRoot, 'preload');
  const electronDir = path.join(preloadDir, 'node_modules', 'electron');
  fs.mkdirSync(electronDir, { recursive: true });
  fs.copyFileSync(path.join(__dirname, 'preload-append.js'), path.join(preloadDir, 'preload-append.mjs'));
  fs.writeFileSync(path.join(electronDir, 'package.json'), JSON.stringify({ name: 'electron', main: 'index.cjs' }));
  fs.writeFileSync(path.join(electronDir, 'index.cjs'), `
exports.contextBridge = { exposeInMainWorld: (name, api) => { globalThis.__cmTestBridge = api; } };
exports.ipcRenderer = { invoke: (...args) => Promise.resolve(args) };
`);
  const preloadRunner = path.join(preloadDir, 'run.mjs');
  fs.writeFileSync(preloadRunner, `
import './preload-append.mjs';
for (let i = 0; i < 100 && !globalThis.__cmTestBridge; i++) await new Promise(r => setTimeout(r, 5));
if (!globalThis.__cmTestBridge) throw new Error('bridge was not exposed');
for (const name of ['ping', 'load', 'save', 'openDir', 'log']) {
  if (typeof globalThis.__cmTestBridge[name] !== 'function') throw new Error('missing API: ' + name);
}
const reply = await globalThis.__cmTestBridge.ping();
if (reply.length !== 1 || reply[0] !== 'coopmods:ping') throw new Error('wrong ping channel');
`);
  const preloadResult = spawnSync(process.execPath, [preloadRunner], { encoding: 'utf8' });
  assert.ifError(preloadResult.error);
  assert.strictEqual(preloadResult.status, 0, preloadResult.stdout + preloadResult.stderr);

  // --check 必须不改管理器目标但仍写未命中报告；缺目标必须失败。
  const toolDir = path.join(tempRoot, 'zh-tool');
  fs.mkdirSync(path.join(toolDir, 'lib'), { recursive: true });
  fs.copyFileSync(path.join(__dirname, 'zh-replay.js'), path.join(toolDir, 'zh-replay.js'));
  fs.copyFileSync(path.join(__dirname, 'lib', 'replace-literals.js'), path.join(toolDir, 'lib', 'replace-literals.js'));
  fs.cpSync(path.join(__dirname, 'zh'), path.join(toolDir, 'zh'), { recursive: true });
  const replay = path.join(toolDir, 'zh-replay.js');
  function fixture(name, withTargets) {
    const root = path.join(tempRoot, name);
    const app = path.join(root, 'resources', 'app');
    fs.mkdirSync(path.join(app, 'dist', 'assets'), { recursive: true });
    fs.mkdirSync(path.join(app, 'dist-electron'), { recursive: true });
    fs.mkdirSync(path.join(app, 'resources'), { recursive: true });
    fs.writeFileSync(path.join(app, 'dist', 'index.html'),
      '<script src="assets/index-fixture.js"></script><link rel="stylesheet" href="assets/index-fixture.css">');
    fs.writeFileSync(path.join(app, 'resources', 'commands.json'), '{"commands":[]}\n');
    if (withTargets) {
      fs.writeFileSync(path.join(app, 'dist', 'assets', 'index-fixture.js'), 'const renderer = true;\n');
      fs.writeFileSync(path.join(app, 'dist-electron', 'index.js'), 'const main = true;\n');
      fs.writeFileSync(path.join(app, 'dist', 'assets', 'index-fixture.css'), ':root { --font-inter: Inter; }\n');
    }
    return { root, app };
  }
  function runReplay(root) {
    const result = spawnSync(process.execPath, [replay, root, '--check'], { encoding: 'utf8' });
    assert.ifError(result.error);
    return result;
  }
  const missingResult = runReplay(fixture('missing', false).root);
  assert.notStrictEqual(missingResult.status, 0, '缺少必需目标必须非零退出');
  assert.ok((missingResult.stdout + missingResult.stderr).includes('缺少必需文件'));

  const valid = fixture('valid', true);
  const targetFiles = [
    'dist/assets/index-fixture.js',
    'dist-electron/index.js',
    'dist/assets/index-fixture.css',
    'resources/commands.json',
  ];
  const before = targetFiles.map((file) => fs.readFileSync(path.join(valid.app, file), 'utf8'));
  const checkResult = runReplay(valid.root);
  assert.strictEqual(checkResult.status, 0, checkResult.stdout + checkResult.stderr);
  assert.ok(checkResult.stdout.includes('[只检查，未改管理器文件；未命中报告可能写入 out]'));
  assert.ok(!checkResult.stdout.includes('[只检查，未写文件]'));
  targetFiles.forEach((file, i) => {
    assert.strictEqual(fs.readFileSync(path.join(valid.app, file), 'utf8'), before[i], '--check 不应改管理器目标：' + file);
  });
  assert.ok(fs.existsSync(path.join(toolDir, 'out', 'zh-missed-renderer.txt')), '检查模式应明确保留未命中报告');
  assert.ok(fs.existsSync(path.join(toolDir, 'out', 'zh-missed-main.txt')));
} finally {
  fs.rmSync(tempRoot, { recursive: true, force: true });
}

console.log('selftest OK: 13 组断言通过');
