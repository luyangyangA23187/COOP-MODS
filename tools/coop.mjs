#!/usr/bin/env node
// Unified cross-platform CLI for coop-mods (Windows / macOS / Linux).
// Auto-detects OS, dotnet SDK, PowerShell (powershell.exe / pwsh), and game-refs.

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const REPO = path.resolve(__dirname, '..');
const PARENT = path.resolve(REPO, '..');
const GRANDPARENT = path.resolve(PARENT, '..');
const IS_WIN = process.platform === 'win32';
const OS_KIND = IS_WIN ? 'win' : process.platform === 'darwin' ? 'mac' : 'linux';

function existsFile(p) {
  try {
    return Boolean(p) && fs.statSync(p).isFile();
  } catch {
    return false;
  }
}

function existsDir(p) {
  try {
    return Boolean(p) && fs.statSync(p).isDirectory();
  } catch {
    return false;
  }
}

function which(cmd) {
  const probe = IS_WIN ? 'where' : 'which';
  const r = spawnSync(probe, [cmd], { encoding: 'utf8' });
  if (r.status !== 0 || !r.stdout) return null;
  const first = r.stdout.split(/\r?\n/).map((s) => s.trim()).find(Boolean);
  return first || null;
}

function testDotnet(candidate) {
  if (!candidate || !existsFile(candidate)) return null;
  const r = spawnSync(candidate, ['--list-sdks'], { encoding: 'utf8' });
  if (r.status === 0 && r.stdout && r.stdout.trim().length > 0) {
    return {
      path: candidate,
      sdks: r.stdout.trim().split(/\r?\n/).map((s) => s.trim()),
    };
  }
  return null;
}

function findDotnet() {
  const candidates = [
    process.env.COOP_DOTNET,
    which('dotnet'),
    path.join(PARENT, 'tools', 'dotnet', 'dotnet.exe'),
    path.join(GRANDPARENT, 'tools', 'dotnet', 'dotnet.exe'),
    ...(IS_WIN ? [] : [
      path.join(PARENT, 'tools', 'dotnet', 'dotnet'),
      path.join(GRANDPARENT, 'tools', 'dotnet', 'dotnet'),
    ]),
    path.join(REPO, '_build', 'dotnet', 'dotnet.exe'),
    path.join(PARENT, '_build', 'dotnet', 'dotnet.exe'),
    'C:\\Program Files\\dotnet\\dotnet.exe',
    '/usr/local/share/dotnet/dotnet',
    '/opt/homebrew/bin/dotnet',
    '/usr/bin/dotnet',
    path.join(os.homedir(), '.dotnet', 'dotnet'),
  ];
  for (const c of candidates) {
    const hit = testDotnet(c);
    if (hit) return hit;
  }
  return null;
}

function findPowerShell() {
  if (IS_WIN) {
    const ps = process.env.COOP_PWSH || which('powershell.exe') || which('powershell') || which('pwsh');
    return ps ? { path: ps, kind: ps.toLowerCase().includes('pwsh') ? 'pwsh' : 'windows-powershell', arch: 'native' } : null;
  }
  const workspaceX64 = [
    path.join(PARENT, 'tools', 'pwsh-x64', 'pwsh'),
    path.join(GRANDPARENT, 'tools', 'pwsh-x64', 'pwsh'),
  ].find((p) => existsFile(p));
  if (OS_KIND === 'mac' && workspaceX64) {
    return { path: workspaceX64, kind: 'pwsh', arch: 'x86_64' };
  }
  const candidates = [
    process.env.COOP_PWSH,
    path.join(PARENT, 'tools', 'pwsh', 'pwsh'),
    path.join(GRANDPARENT, 'tools', 'pwsh', 'pwsh'),
    which('pwsh'),
    path.join(os.homedir(), '.dotnet', 'tools', 'pwsh'),
    '/opt/homebrew/bin/pwsh',
    '/usr/local/bin/pwsh',
  ];
  const pwsh = candidates.find((c) => c && existsFile(c)) || null;
  return pwsh ? { path: pwsh, kind: 'pwsh', arch: 'native' } : null;
}

function isValidGameDir(dir) {
  if (!dir) return false;
  return existsFile(path.join(dir, 'bin', 'Win64_Shipping_Client', 'TaleWorlds.Core.dll'));
}

function findGameDir() {
  const candidates = [
    { dir: process.env.BANNERLORD_DIR, source: 'BANNERLORD_DIR' },
    IS_WIN ? { dir: 'D:\\Games\\steam\\steamapps\\common\\Mount & Blade II Bannerlord', source: 'steam-default' } : null,
    { dir: path.join(PARENT, 'reference', 'game-refs'), source: 'parent-game-refs' },
    { dir: path.join(GRANDPARENT, 'reference', 'game-refs'), source: 'workspace-game-refs' },
  ].filter(Boolean);

  for (const c of candidates) {
    if (isValidGameDir(c.dir)) {
      const coopBin = path.join(c.dir, 'Modules', 'Coop', 'bin', 'Win64_Shipping_Client');
      return {
        dir: path.resolve(c.dir),
        source: c.source,
        hasCoopRefs: existsDir(coopBin),
        coopBin: existsDir(coopBin) ? coopBin : null,
      };
    }
  }
  return null;
}

function discoverMods() {
  const modsDir = path.join(REPO, 'mods');
  if (!existsDir(modsDir)) return [];
  return fs.readdirSync(modsDir, { withFileTypes: true })
    .filter((d) => d.isDirectory())
    .map((d) => {
      const dir = path.join(modsDir, d.name);
      const buildScript = path.join(dir, 'build.ps1');
      const csproj = fs.readdirSync(dir).find((f) => f.endsWith('.csproj'));
      return {
        name: d.name,
        dir,
        buildScript: existsFile(buildScript) ? buildScript : null,
        csproj: csproj ? path.join(dir, csproj) : null,
      };
    })
    .filter((m) => m.buildScript || m.csproj)
    .sort((a, b) => a.name.localeCompare(b.name));
}

function discoverTests() {
  const tests = [];
  const managerDir = path.join(REPO, 'tools', 'manager');
  if (existsDir(managerDir)) {
    for (const f of fs.readdirSync(managerDir).sort()) {
      if (/^selftest.*\.js$/i.test(f)) {
        const suffix = f.replace(/^selftest-?/i, '').replace(/\.js$/i, '');
        tests.push({
          id: suffix ? `manager-${suffix}` : 'manager',
          runner: 'node',
          file: path.join(managerDir, f),
        });
      }
    }
  }

  const toolsDir = path.join(REPO, 'tools');
  for (const f of fs.readdirSync(toolsDir).sort()) {
    if (/^selftest-.*\.ps1$/i.test(f)) {
      const id = f.replace(/^selftest-/i, '').replace(/\.ps1$/i, '');
      tests.push({
        id,
        runner: 'ps',
        file: path.join(toolsDir, f),
      });
    }
  }
  return tests;
}

function detectEnv() {
  const dotnet = findDotnet();
  const ps = findPowerShell();
  const game = findGameDir();
  return {
    os: OS_KIND,
    platform: process.platform,
    arch: process.arch,
    node: { version: process.version, path: process.execPath },
    dotnet,
    powershell: ps,
    game,
    capabilities: {
      buildFull: Boolean(dotnet && ps && game),
      buildCompileOnly: Boolean(dotnet && game),
      testJs: true,
      testPs: Boolean(ps && game),
      pack: Boolean(ps && dotnet && game),
    },
  };
}

function childEnv(envInfo) {
  const env = { ...process.env };
  const extraPaths = [];
  if (envInfo.game) env.BANNERLORD_DIR = envInfo.game.dir;
  if (envInfo.dotnet) {
    const dotnetDir = path.dirname(envInfo.dotnet.path);
    env.COOP_DOTNET = envInfo.dotnet.path;
    if (!env.DOTNET_ROOT) env.DOTNET_ROOT = dotnetDir;
    extraPaths.push(dotnetDir);
  }
  if (envInfo.powershell) {
    extraPaths.push(path.dirname(envInfo.powershell.path));
  }
  if (extraPaths.length > 0) {
    const sep = IS_WIN ? ';' : ':';
    env.PATH = [...extraPaths, env.PATH || ''].filter(Boolean).join(sep);
  }
  return env;
}

function runPsScript(ps, scriptPath, extraArgs, env, verbose) {
  const psArgs = ['-NoProfile'];
  if (ps.kind === 'windows-powershell') {
    psArgs.push('-ExecutionPolicy', 'Bypass');
  }
  psArgs.push('-File', scriptPath, ...extraArgs);
  const useRosetta = OS_KIND === 'mac' && process.arch === 'arm64' && ps.arch === 'x86_64';
  const exe = useRosetta ? '/usr/bin/arch' : ps.path;
  const args = useRosetta ? ['-x86_64', ps.path, ...psArgs] : psArgs;
  const start = Date.now();
  const r = spawnSync(exe, args, {
    cwd: REPO,
    env,
    encoding: 'utf8',
    stdio: verbose ? 'inherit' : 'pipe',
  });
  return {
    status: r.status ?? 1,
    durationMs: Date.now() - start,
    stdout: r.stdout || '',
    stderr: r.stderr || '',
  };
}

function psTestArgs(scriptPath, envInfo) {
  if (!envInfo.game) return [];
  try {
    const head = fs.readFileSync(scriptPath, 'utf8').slice(0, 800);
    if (/\$BannerlordRoot\b/.test(head)) return ['-BannerlordRoot', envInfo.game.dir];
    if (/\$GameRoot\b/.test(head)) return ['-GameRoot', envInfo.game.dir];
    if (/\$GameDir\b/.test(head)) return ['-GameDir', envInfo.game.dir];
  } catch {
    // ignore
  }
  return [];
}

function extractFailureLines(stdout, stderr) {
  const combined = `${stdout}\n${stderr}`.split(/\r?\n/);
  const hits = combined.filter((l) => /\[FAIL\]|FAILED|error\s+[A-Z]{2}\d+|Exception|throw|Assert/i.test(l));
  if (hits.length > 0) return hits.slice(0, 25);
  return combined.filter((l) => l.trim().length > 0).slice(-20);
}

function cmdDoctor(envInfo, flags) {
  if (flags.json) {
    console.log(JSON.stringify(envInfo, null, 2));
    return 0;
  }

  console.log(`OS:         ${envInfo.os} (${envInfo.platform}/${envInfo.arch})`);
  console.log(`Node:       ${envInfo.node.version} (${envInfo.node.path})`);
  console.log(`dotnet SDK: ${envInfo.dotnet ? `${envInfo.dotnet.path} [${envInfo.dotnet.sdks[0]}]` : 'MISSING'}`);
  console.log(`PowerShell: ${envInfo.powershell ? `${envInfo.powershell.path} (${envInfo.powershell.kind})` : 'MISSING'}`);
  console.log(`Game refs:  ${envInfo.game ? `${envInfo.game.dir} (${envInfo.game.source}, coop=${envInfo.game.hasCoopRefs ? 'yes' : 'no'})` : 'MISSING'}`);
  console.log('');
  console.log('Capabilities:');
  console.log(`  build (full stage): ${envInfo.capabilities.buildFull ? 'READY' : 'NEED dotnet + powershell'}`);
  console.log(`  build (compile):    ${envInfo.capabilities.buildCompileOnly ? 'READY' : 'NEED dotnet + game-refs'}`);
  console.log(`  test (manager js):  READY`);
  console.log(`  test (ps selftest): ${envInfo.capabilities.testPs ? 'READY' : 'NEED powershell + game-refs'}`);

  const missing = [];
  if (!envInfo.dotnet) missing.push('dotnet-sdk');
  if (!envInfo.powershell) missing.push('powershell');
  if (missing.length > 0) {
    console.log('');
    if (OS_KIND === 'mac') {
      console.log(`Install missing tools on macOS:\n  brew install --cask ${missing.join(' ')}`);
    } else if (OS_KIND === 'win') {
      console.log('Install missing tools on Windows:\n  winget install Microsoft.DotNet.SDK.8');
    } else {
      console.log(`Install missing tools: ${missing.join(', ')}`);
    }
  }
  return 0;
}

function cmdList(flags) {
  const mods = discoverMods();
  const tests = discoverTests();
  if (flags.json) {
    console.log(JSON.stringify({ mods: mods.map((m) => m.name), tests: tests.map((t) => ({ id: t.id, runner: t.runner })) }, null, 2));
    return 0;
  }
  console.log(`Mods (${mods.length}):`);
  for (const m of mods) console.log(`  - ${m.name}`);
  console.log('');
  console.log(`Tests (${tests.length}):`);
  for (const t of tests) console.log(`  - ${t.id} [${t.runner}]`);
  return 0;
}

function cmdBuild(envInfo, targetMod, flags) {
  if (!envInfo.dotnet) {
    console.error('[error] dotnet SDK not found. Run `./coop doctor` for install instructions.');
    return 2;
  }
  if (!envInfo.game) {
    console.error('[error] Bannerlord reference DLLs not found. Set BANNERLORD_DIR or populate <workspace>/reference/game-refs.');
    return 2;
  }

  const env = childEnv(envInfo);
  if (envInfo.powershell) {
    const args = targetMod ? ['-Only', targetMod] : [];
    const res = runPsScript(envInfo.powershell, path.join(REPO, 'tools', 'build-all.ps1'), args, env, flags.verbose);
    if (flags.json) {
      console.log(JSON.stringify({ ok: res.status === 0, mode: 'ps-stage', durationMs: res.durationMs, target: targetMod || 'all' }, null, 2));
      return res.status;
    }
    if (!flags.verbose) {
      if (res.status === 0) {
        console.log(`[PASS] build ${targetMod || 'all'} (${res.durationMs}ms)`);
      } else {
        console.error(`[FAIL] build ${targetMod || 'all'} (${res.durationMs}ms)`);
        for (const line of extractFailureLines(res.stdout, res.stderr)) console.error('  ' + line);
      }
    }
    return res.status;
  }

  // Fallback when PowerShell is unavailable (e.g. macOS/Linux with dotnet only): compile csproj directly.
  const mods = discoverMods().filter((m) => m.csproj && (!targetMod || m.name.toLowerCase() === targetMod.toLowerCase()));
  if (targetMod && mods.length === 0) {
    console.error(`[error] unknown mod: ${targetMod}`);
    return 2;
  }
  const projects = [
    { name: 'CoopSync', csproj: path.join(REPO, 'libs', 'CoopSync', 'CoopSync.csproj') },
    ...mods.map((m) => ({ name: m.name, csproj: m.csproj })),
  ];
  const results = [];
  let failed = 0;
  for (const p of projects) {
    const start = Date.now();
    const r = spawnSync(envInfo.dotnet.path, ['build', p.csproj, '-c', 'Release', '--nologo', '-v', 'minimal'], {
      cwd: REPO,
      env,
      encoding: 'utf8',
      stdio: flags.verbose ? 'inherit' : 'pipe',
    });
    const ok = r.status === 0;
    if (!ok) failed++;
    results.push({ name: p.name, ok, durationMs: Date.now() - start });
    if (!flags.json && !flags.verbose) {
      console.log(`${ok ? '[PASS]' : '[FAIL]'} ${p.name} (${Date.now() - start}ms)`);
      if (!ok) {
        for (const line of extractFailureLines(r.stdout || '', r.stderr || '')) console.error('  ' + line);
      }
    }
  }
  if (flags.json) {
    console.log(JSON.stringify({ ok: failed === 0, mode: 'dotnet-compile-only', results }, null, 2));
  }
  return failed === 0 ? 0 : 1;
}

function detectChangedFiles() {
  const dirty = spawnSync('git', ['status', '--porcelain'], { cwd: REPO, encoding: 'utf8' });
  if (dirty.status === 0 && dirty.stdout && dirty.stdout.trim()) {
    return dirty.stdout
      .split(/\r?\n/)
      .filter(Boolean)
      .map((line) => line.slice(3).trim().replace(/^"|"$/g, '').replace(/.* -> /, ''));
  }
  const againstMain = spawnSync('git', ['diff', '--name-only', 'main...HEAD'], { cwd: REPO, encoding: 'utf8' });
  if (againstMain.status === 0 && againstMain.stdout && againstMain.stdout.trim()) {
    return againstMain.stdout.split(/\r?\n/).map((s) => s.trim()).filter(Boolean);
  }
  const lastCommit = spawnSync('git', ['diff', '--name-only', 'HEAD~1..HEAD'], { cwd: REPO, encoding: 'utf8' });
  if (lastCommit.status === 0 && lastCommit.stdout && lastCommit.stdout.trim()) {
    return lastCommit.stdout.split(/\r?\n/).map((s) => s.trim()).filter(Boolean);
  }
  return [];
}

function mapChangedFilesToTestIds(files, allTests) {
  const ids = new Set();
  const add = (id) => {
    if (allTests.some((t) => t.id === id)) ids.add(id);
  };
  for (const f of files) {
    const p = f.replace(/\\/g, '/');
    if (p.startsWith('libs/CoopBridge/') || p.startsWith('libs/CoopSync/')) {
      add('sync');
      add('lcipc');
      add('lcwire');
    } else if (p.startsWith('libs/CoopUiExtender/')) {
      add('lcsection');
    } else if (p.startsWith('libs/CoopQuest/')) {
      add('coopquest');
      add('lcwire');
      add('sync');
    } else if (p.startsWith('mods/AffixLoot/')) {
      add('affixloot');
      add('sync');
    } else if (p.startsWith('mods/CoopBattleImmersion/')) {
      add('battleimmersion');
      add('sync');
    } else if (p.startsWith('mods/CoopFamily/')) {
      add('coopfamily-client');
      add('sync');
    } else if (p.startsWith('mods/CoopRtsCamera/')) {
      add('rtscamera');
    } else if (p.startsWith('mods/HOI/')) {
      add('hoi');
    } else if (p.startsWith('mods/LivingCharacters/')) {
      for (const id of ['lcai', 'lcguard', 'lcipc', 'lcsection', 'lcseed', 'lctactics', 'lcwire', 'sync']) add(id);
    } else if (p.startsWith('mods/MultipleFix/')) {
      add('multiplefix');
      add('sync');
    } else if (p.startsWith('mods/CalradiaKingdomExpansion/')) {
      add('cke-schema');
    } else if (p.startsWith('tools/manager/')) {
      add('manager');
      add('manager-jsonc');
    } else {
      const m = p.match(/^tools\/selftest-(.+)\.ps1$/i);
      if (m) add(m[1].toLowerCase());
    }
  }
  return [...ids];
}

function cmdTest(envInfo, filter, flags) {
  const all = discoverTests();
  let matched;
  if (flags.changed) {
    const files = detectChangedFiles();
    const ids = mapChangedFilesToTestIds(files, all);
    if (ids.length === 0) {
      if (flags.json) {
        console.log(JSON.stringify({ ok: true, changedFiles: files, passed: 0, failed: 0, skipped: 0, results: [] }, null, 2));
      } else {
        console.log(`No test-mapped files changed (${files.length} file(s) inspected); nothing to run.`);
      }
      return 0;
    }
    matched = all.filter((t) => ids.includes(t.id));
    if (!flags.json) {
      console.log(`Changed mode: running ${matched.length} test(s): ${matched.map((t) => t.id).join(', ')}`);
    }
  } else {
    matched = filter
      ? all.filter((t) => t.id.toLowerCase().includes(filter.toLowerCase()))
      : all;
  }

  if (matched.length === 0) {
    console.error(`[error] no tests matched "${filter}". Run \`./coop list\` to see available tests.`);
    return 2;
  }

  const env = childEnv(envInfo);
  const summary = [];
  let failed = 0;
  let skipped = 0;

  for (const t of matched) {
    if (t.runner === 'node') {
      const start = Date.now();
      const r = spawnSync(process.execPath, [t.file], {
        cwd: REPO,
        env,
        encoding: 'utf8',
        stdio: flags.verbose ? 'inherit' : 'pipe',
      });
      const ok = r.status === 0;
      const durationMs = Date.now() - start;
      if (!ok) failed++;
      summary.push({ id: t.id, runner: 'node', status: ok ? 'PASS' : 'FAIL', durationMs });
      if (!flags.json && !flags.verbose) {
        console.log(`${ok ? '[PASS]' : '[FAIL]'} ${t.id} (${durationMs}ms)`);
        if (!ok) {
          for (const line of extractFailureLines(r.stdout || '', r.stderr || '')) console.error('  ' + line);
        }
      }
      continue;
    }

    if (!envInfo.powershell || !envInfo.game) {
      skipped++;
      const reason = !envInfo.powershell ? 'pwsh/powershell missing' : 'game-refs missing';
      summary.push({ id: t.id, runner: 'ps', status: 'SKIP', reason });
      if (!flags.json) {
        console.log(`[SKIP] ${t.id} (${reason})`);
      }
      continue;
    }

    const res = runPsScript(envInfo.powershell, t.file, psTestArgs(t.file, envInfo), env, flags.verbose);
    const ok = res.status === 0;
    if (!ok) failed++;
    summary.push({ id: t.id, runner: 'ps', status: ok ? 'PASS' : 'FAIL', durationMs: res.durationMs });
    if (!flags.json && !flags.verbose) {
      console.log(`${ok ? '[PASS]' : '[FAIL]'} ${t.id} (${res.durationMs}ms)`);
      if (!ok) {
        for (const line of extractFailureLines(res.stdout, res.stderr)) console.error('  ' + line);
      }
    }
  }

  const passed = summary.filter((s) => s.status === 'PASS').length;
  if (flags.json) {
    console.log(JSON.stringify({ ok: failed === 0 && skipped === 0, passed, failed, skipped, results: summary }, null, 2));
  } else {
    console.log(`\nSummary: ${passed} passed, ${failed} failed, ${skipped} skipped (os=${envInfo.os})`);
    if (skipped > 0 && OS_KIND === 'mac' && !envInfo.powershell) {
      console.log('Hint: install PowerShell on macOS with `brew install --cask powershell` to run .ps1 selftests.');
    }
  }
  return failed > 0 || skipped > 0 ? 1 : 0;
}

function cmdPack(envInfo, targetMod, flags) {
  if (!envInfo.powershell) {
    console.error('[error] PowerShell (powershell.exe / pwsh) is required for packaging. Run `./coop doctor`.');
    return 2;
  }
  const env = childEnv(envInfo);
  const script = targetMod ? path.join(REPO, 'tools', 'package.ps1') : path.join(REPO, 'tools', 'package-all.ps1');
  const args = [];
  if (targetMod) args.push('-Mod', targetMod);
  if (flags.skipBuild) args.push('-SkipBuild');
  const res = runPsScript(envInfo.powershell, script, args, env, true);
  return res.status;
}

function cmdServer(envInfo, rawArgs) {
  const env = childEnv(envInfo);
  if (IS_WIN) {
    if (!envInfo.powershell) {
      console.error('[error] PowerShell is required to run testserver on Windows.');
      return 2;
    }
    const script = path.join(REPO, 'tools', 'testserver', 'run-server.ps1');
    const res = runPsScript(envInfo.powershell, script, rawArgs, env, true);
    return res.status;
  }
  const sh = path.join(REPO, 'tools', 'testserver', 'run-server-linux.sh');
  const r = spawnSync('/usr/bin/env', ['bash', sh, ...rawArgs], {
    cwd: REPO,
    env,
    stdio: 'inherit',
  });
  return r.status ?? 1;
}

function printHelp() {
  console.log(`coop —— unified cross-platform CLI (Windows / macOS / Linux)

Usage:
  ./coop doctor [--json]               Check OS, dotnet, PowerShell, and game-refs
  ./coop list [--json]                 List all mods and selftests
  ./coop build [Mod] [--verbose|--json] Build all mods or one mod
  ./coop test [filter|--changed] [--verbose|--json] Run matching or git-changed selftests
  ./coop pack [Mod] [--skip-build]     Package all mods or one mod
  ./coop server [--check] [--port N]   Preflight or run testserver (Win native / macOS Linux container)`);
}

function main() {
  const argv = process.argv.slice(2);
  const flags = {
    verbose: argv.includes('--verbose') || argv.includes('-v'),
    json: argv.includes('--json'),
    skipBuild: argv.includes('--skip-build'),
    changed: argv.includes('--changed'),
  };
  const positional = argv.filter((a) => !a.startsWith('-'));
  const cmd = positional[0];
  const arg = positional[1];

  if (!cmd || cmd === 'help' || argv.includes('--help') || argv.includes('-h')) {
    printHelp();
    process.exit(0);
  }

  const envInfo = detectEnv();
  let code = 0;
  switch (cmd) {
    case 'doctor':
      code = cmdDoctor(envInfo, flags);
      break;
    case 'list':
      code = cmdList(flags);
      break;
    case 'build':
      code = cmdBuild(envInfo, arg, flags);
      break;
    case 'test':
      code = cmdTest(envInfo, arg, flags);
      break;
    case 'pack':
      code = cmdPack(envInfo, arg, flags);
      break;
    case 'server':
      code = cmdServer(envInfo, argv.slice(1));
      break;
    default:
      console.error(`Unknown command: ${cmd}`);
      printHelp();
      code = 2;
  }
  process.exit(code);
}

main();
