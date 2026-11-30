// 测试服务器启动器：spawn BannerlordCoopServer.exe，接管 stdout/stderr，
// 把控制台输出写进 console.log，并允许通过 cmd.txt 发命令、stop.txt 正常停服。
//
// 路径全部由环境变量给（run-server.ps1 负责准备）：
//   TEST_SERVER_EXE     BannerlordCoopServer.exe 绝对路径
//   TEST_SERVER_CWD     服务器安装目录（进程工作目录）
//   TEST_DATA_DIR       独立的 data-dir（存档/配置/日志都在里面）
//   TEST_OUT_FILE       console.log 输出路径
//   TEST_CMD_FILE       cmd.txt（每行一条服务器命令，写入即执行）
//   TEST_STOP_FILE      写这个文件表示要停服
const { spawn } = require('child_process');
const fs = require('fs');
const path = require('path');

const exe = process.env.TEST_SERVER_EXE;
const cwd = process.env.TEST_SERVER_CWD;
const dataDir = process.env.TEST_DATA_DIR;
const outFile = process.env.TEST_OUT_FILE || path.join(__dirname, '..', 'console.log');
const cmdFile = process.env.TEST_CMD_FILE;
const stopFile = process.env.TEST_STOP_FILE;

if (!exe || !cwd || !dataDir) {
  console.error('missing TEST_SERVER_EXE / TEST_SERVER_CWD / TEST_DATA_DIR');
  process.exit(2);
}

for (const p of [outFile, cmdFile]) {
  if (p) fs.writeFileSync(p, '');
}
if (stopFile && fs.existsSync(stopFile)) fs.unlinkSync(stopFile);

const out = fs.createWriteStream(outFile, { flags: 'a' });
const log = (s) => out.write(s + '\n');

log('### HARNESS: exe=' + exe);
log('### HARNESS: data=' + dataDir);

const child = spawn(exe, ['--pipe-input', '--data-dir', dataDir], {
  cwd,
  env: Object.assign({}, process.env, { BANNERLORD_USER_DIR: dataDir }),
  stdio: ['pipe', 'pipe', 'pipe'],
});

let ready = false;
child.stdout.on('data', (d) => {
  const s = d.toString('utf8');
  log(s.replace(/\r/g, ''));
  if (!ready && s.includes('SERVING')) {
    ready = true;
    log('### HARNESS: server reports SERVING');
  }
});
child.stderr.on('data', (d) => log('[err] ' + d.toString('utf8').replace(/\r/g, '')));
child.on('exit', (code) => {
  log('### HARNESS: server exited code=' + code);
  out.end();
  process.exit(0);
});

let lastMtime = 0;
setInterval(() => {
  if (stopFile && fs.existsSync(stopFile)) {
    log('### HARNESS: stop requested');
    try { child.stdin.write('stop\n'); } catch (e) {}
    setTimeout(() => { try { child.kill(); } catch (e) {} process.exit(0); }, 12000);
    fs.unlinkSync(stopFile);
    return;
  }
  if (!cmdFile || !fs.existsSync(cmdFile)) return;
  const st = fs.statSync(cmdFile);
  if (st.mtimeMs === lastMtime || st.size === 0) return;
  lastMtime = st.mtimeMs;
  const lines = fs.readFileSync(cmdFile, 'utf8').split(/\r?\n/).filter((l) => l.trim().length > 0);
  fs.writeFileSync(cmdFile, '');
  for (const l of lines) {
    log('### HARNESS >>> ' + l);
    child.stdin.write(l + '\n');
  }
}, 700);
