#!/usr/bin/env node
'use strict';

const fs = require('fs');
const path = require('path');

const root = process.argv[2];
const apply = process.argv.includes('--apply');
const aggressive = process.argv.includes('--aggressive');
if (!root) {
  console.error('用法: node zh-replay.js <DedicatedServer 目录> [--check|--apply]');
  process.exit(2);
}

const here = __dirname;
const readJson = (p) => JSON.parse(fs.readFileSync(p, 'utf8'));
const dictRenderer = readJson(path.join(here, 'zh', 'renderer.json'));
const dictMain = readJson(path.join(here, 'zh', 'main.json'));
const dictCommands = readJson(path.join(here, 'zh', 'commands.json'));
const dictCategories = readJson(path.join(here, 'zh', 'categories.json'));

const appDir = path.join(root, 'resources', 'app');
const htmlPath = path.join(appDir, 'dist', 'index.html');
if (!fs.existsSync(htmlPath)) {
  console.error('找不到 ' + htmlPath + '，管理器目录不对？');
  process.exit(2);
}

const html = fs.readFileSync(htmlPath, 'utf8');
const jsName = (html.match(/assets\/(index-[^"']+\.js)/) || [])[1];
const cssName = (html.match(/assets\/(index-[^"']+\.css)/) || [])[1];
if (!jsName) {
  console.error('index.html 里找不到 index-*.js');
  process.exit(2);
}

const jsPath = path.join(appDir, 'dist', 'assets', jsName);
const cssPath = cssName ? path.join(appDir, 'dist', 'assets', cssName) : null;
const mainPath = path.join(appDir, 'dist-electron', 'index.js');
const cmdPath = path.join(appDir, 'resources', 'commands.json');
const missingRequired = [jsPath, mainPath, cmdPath].filter((p) => !fs.existsSync(p));
if (missingRequired.length) {
  for (const p of missingRequired) console.error('缺少必需文件 ' + p);
  process.exit(2);
}

const FONT_PROPS = {
  '--font-inter': '"Inter", "Microsoft YaHei", "PingFang SC", "Noto Sans SC", Arial, Helvetica, sans-serif',
  '--font-barlow': '"Barlow Condensed", "Arial Narrow", "Microsoft YaHei", "PingFang SC", "Noto Sans SC", Arial, sans-serif',
  '--font-cormorant': '"Cormorant Garamond", Georgia, "Microsoft YaHei", "PingFang SC", "Noto Serif SC", "Times New Roman", serif',
  '--font-mono': 'ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, "Liberation Mono", "Courier New", "Microsoft YaHei", monospace',
};

const { replaceLiterals } = require('./lib/replace-literals');

function backupOnce(file) {
  const bak = file + '.bak-zh';
  if (!fs.existsSync(bak)) fs.copyFileSync(file, bak);
}

const report = [];

function runJsFile(label, file, dict) {
  if (!fs.existsSync(file)) { report.push([label, '缺文件', 0, 0]); return; }
  const original = fs.readFileSync(file, 'utf8');
  const res = replaceLiterals(original, dict, { aggressive });
  const status = (res.missed.length === 0 ? '全部命中' : res.missed.length + ' 条未命中') + (res.skipped.length ? ('，' + res.skipped.length + ' 条按上下文跳过') : '');
  report.push([label, status, res.hitKeys, res.hitCount]);
  if (apply && res.text !== original) {
    backupOnce(file);
    fs.writeFileSync(file, res.text, 'utf8');
  }
  if (res.missed.length) {
    const outDir = path.join(here, 'out');
    fs.mkdirSync(outDir, { recursive: true });
    const outFile = path.join(outDir, 'zh-missed-' + label.replace(/[^\w.-]/g, '_') + '.txt');
    fs.writeFileSync(outFile, res.missed.join('\n') + '\n', 'utf8');
    console.log('  未命中词条已写入 ' + outFile);
  }
}

runJsFile('renderer', jsPath, dictRenderer.text || {});

runJsFile('main', mainPath, dictMain.text || {});

if (cssPath && fs.existsSync(cssPath)) {
  let css = fs.readFileSync(cssPath, 'utf8');
  let changed = 0;
  for (const [prop, value] of Object.entries(FONT_PROPS)) {
    const re = new RegExp('(' + prop.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + '\\s*:\\s*)([^;}]+)');
    if (re.test(css)) {
      const before = css;
      css = css.replace(re, (m, head) => head + value);
      if (css !== before) changed++;
    }
  }
  report.push(['css 字体', changed + '/4 命中', changed, changed]);
  if (apply && changed > 0) { backupOnce(cssPath); fs.writeFileSync(cssPath, css, 'utf8'); }
}

if (fs.existsSync(cmdPath)) {
  const target = readJson(cmdPath);
  const byCommand = new Map((dictCommands.commands || []).map((c) => [c.command, c]));
  let updated = 0;
  let missing = [];
  for (const cmd of target.commands || []) {
    const zh = byCommand.get(cmd.command);
    if (!zh) { missing.push(cmd.command); continue; }
    let touched = false;
    if (zh.summary && cmd.summary !== zh.summary) { cmd.summary = zh.summary; touched = true; }
    if (zh.category && dictCategories[cmd.category]) { cmd.category = dictCategories[cmd.category]; touched = true; }
    const zhArgs = zh.arguments || [];
    (cmd.arguments || []).forEach((arg, i) => {
      const z = zhArgs[i];
      if (z && z.description && z.name === arg.name && arg.description !== z.description) {
        arg.description = z.description;
        touched = true;
      }
    });
    if (touched) updated++;
  }
  report.push(['commands', (missing.length ? missing.length + ' 条新指令未翻译' : '全部命中'), updated, target.commands.length]);
  if (apply && updated > 0) {
    backupOnce(cmdPath);
    fs.writeFileSync(cmdPath, JSON.stringify(target, null, 2), 'utf8');
    if (missing.length) {
      const outDir = path.join(here, 'out');
      fs.mkdirSync(outDir, { recursive: true });
      fs.writeFileSync(path.join(outDir, 'zh-missed-commands.txt'), missing.join('\n') + '\n', 'utf8');
    }
  }
} else {
  report.push(['commands', '缺文件', 0, 0]);
}

console.log('');
console.log((apply ? '[已写入]' : '[只检查，未改管理器文件；未命中报告可能写入 out]') + ' 模式=' + (aggressive ? 'aggressive' : 'safe') + '  ' + root);
for (const [label, status, keys, count] of report) {
  console.log('  ' + label.padEnd(10) + ' 命中词条 ' + String(keys).padStart(4) + '  替换处数 ' + String(count).padStart(5) + '  ' + status);
}
console.log('');
if (!apply) console.log('确认没问题后加 --apply 写入（会自动备份 *.bak-zh）；默认 safe 模式，只替换 UI 属性里的文案。');
