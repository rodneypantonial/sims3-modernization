// R7 Part B (docs/1022 §4): builds ts3fixes (Steam 1.67 and EA 1.69) and runs selftest-all for every new redemptor/* head sha,
// inside Windows Sandbox on the build laptop, and posts one "From Alienware build" comment per head sha on the dev repo PR.
// Run by a scheduled task every few minutes under a low-rights Windows user. The commands are fixed here; the branch only
// supplies the source tree, which is exported (git archive) and runs nowhere but inside the Sandbox.
//   node tools/ci/mod-poller.ts tick                one pass: off switch, lock, busy guard, rate limit, fetch, at most one Sandbox run
//   node tools/ci/mod-poller.ts --dry-run [--config <file>] [--local <git dir>]   the same decisions, prints the plan (.wsb, run.cmd,
//                                                   a sample comment); starts nothing, posts nothing, deletes nothing (Linux too)
//   node tools/ci/mod-poller.ts status              state, last runs, why it would not run now
//   node tools/ci/mod-poller.ts --self-check        fakes only
// Files (all under <main checkout>/probe-out/ci/, the only place it writes or deletes; TS3_CI_DIR overrides):
//   config.json (see docs/1022 §6), state.json, poller.log, off (off switch: any content), tick.lock, mirror.git (depth-1 fetch of
//   redemptor/*), runs/<sha12>/{src,out,stage,run.wsb} (deleted after each run).
// Busy guard (game first, rule 1): tools/harness/idle-watchdog.ts busyReasons (job-running, chain-run.lock, main.lock, chains,
// queue.ts, TS3W.exe) plus hold, night-chain.lock, backlog items, the apex-run marker and process, TS3.exe / Sims3Launcher.exe,
// the selftest TIMING lock and any running Windows Sandbox (tools/ci/ci-common.ts busyNow). Checked before the run and every
// 15 s during it: game work that starts mid-run stops the Sandbox at once (no comment; the sha is retried later).
// mutant: ["symlink in tree accepted", "if (mode === '120000' || mode === '160000')", "if (false)"]
// mutant: ["tree size cap off", "if (bytes > TREE_MAX_BYTES)", "if (false)"]
// mutant: ["rate limit off", "recent.length >= e.cfg.runsPerHour", "false"]
// mutant: ["done sha rebuilt", "!st.done[h.sha]", "true"]
// mutant: ["off switch ignored", "if (e.fs.exists(join(e.ciDir, 'off')))", "if (false)"]
// mutant: ["busy guard ignored", "if (busy.length) return say(`busy:", "if (false) return say(`busy:"]
// mutant: ["timeout never fires", "if (e.now() - t0 > o.timeoutMs)", "if (false)"]
// mutant: ["mid-run game start ignored", "if (b.length) { e.launcher.stop();", "if (false) { e.launcher.stop();"]
// mutant: ["out size cap off", "if (e.fs.dirBytes(o.out) > o.maxOutBytes)", "if (false)"]
// mutant: ["networking left on", "<Networking>Disable</Networking>", "<Networking>Default</Networking>"]
// mutant: ["source map writable", "{ host: o.src, guest: 'C:\\\\ci\\\\src', ro: true }", "{ host: o.src, guest: 'C:\\\\ci\\\\src', ro: false }"]
// mutant: ["cleanup outside runs", "if (!inside(e.ciDir, 'runs', dir))", "if (false)"]
// mutant: ["token file inside a map", "if (under(m.host, tokenFile))", "if (false)"]
import assert from 'node:assert/strict';
import { execFileSync, spawn } from 'node:child_process';
import { appendFileSync, copyFileSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';
import { absPathOk, branchOk, buildComment, busyNow, type Config, fetchHeads, type Head, parseConfig, parseHeads, parseResult, type Parsed, type Post, postComment, type Proc, type Run, SANDBOX_PROC, SHA } from './ci-common.ts';

export const TREE_MAX_BYTES = 1 << 30;   // an export over 1 GB is refused (the tree is ~250 MB today)
const MIN = 60000;

// ---------- the export: git ls-tree -r -l --full-tree <sha> ----------
// line: "<mode> <type> <object> <size|->\t<path>"; symlinks (120000) and submodules (160000) are refused: a symlink in the export
// could point anywhere on the host once extracted, and the build never needs one
export const LS_LINE = /^(\d{6}) (blob|tree|commit) ([0-9a-f]{40}) +(-|\d+)\t(.+)$/;
export function treeCheck(lsTree: string): { ok: boolean; why?: string; bytes: number } {
  let bytes = 0;
  for (const l of lsTree.split('\n')) {
    if (!l) continue;
    const m = LS_LINE.exec(l);
    if (!m) return { ok: false, why: 'unreadable tree listing', bytes };
    const mode = m[1];
    if (mode === '120000' || mode === '160000') return { ok: false, why: `${mode === '120000' ? 'symlink' : 'submodule'} in the tree`, bytes };
    bytes += m[4] === '-' ? 0 : Number(m[4]);
    if (bytes > TREE_MAX_BYTES) return { ok: false, why: `tree over ${TREE_MAX_BYTES >> 20} MB`, bytes };
  }
  return { ok: true, bytes };
}

// ---------- Windows Sandbox config ----------
export type Map = { host: string; guest: string; ro: boolean };
const xml = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
export function sandboxMaps(o: { src: string; out: string; stage: string; tools: string; steamRef: string; eaRef?: string }): Map[] {
  return [
    { host: o.src, guest: 'C:\\ci\\src', ro: true },
    { host: o.stage, guest: 'C:\\ci\\stage', ro: true },
    { host: o.tools, guest: 'C:\\ci\\tools', ro: true },
    { host: o.steamRef, guest: 'C:\\ci\\ref-steam', ro: true },
    ...(o.eaRef ? [{ host: o.eaRef, guest: 'C:\\ci\\ref-ea', ro: true }] : []),
    { host: o.out, guest: 'C:\\ci\\out', ro: false },
  ];
}
const norm = (p: string) => resolve(p).replace(/[\\/]+$/, '').toLowerCase();
const under = (dir: string, p: string) => { const d = norm(dir), q = norm(p); return q === d || q.startsWith(d + '\\') || q.startsWith(d + '/'); };
// one writable map, every path plain, no map reaching the token or the CI folder, no read-only map that holds the writable one
export function mapsProblem(maps: Map[], tokenFile: string, ciDir: string, platform = process.platform): string | null {
  if (maps.filter(m => !m.ro).length !== 1) return 'exactly one writable map';
  for (const m of maps) {
    if (!absPathOk(m.host, platform)) return `map path refused: ${m.host}`;
    if (under(m.host, tokenFile)) return `map ${m.guest} would expose the token file`;
    if (m.ro && m.guest !== 'C:\\ci\\src' && m.guest !== 'C:\\ci\\stage' && under(m.host, ciDir)) return `map ${m.guest} would expose probe-out/ci`;
    if (under(ciDir, m.host) === false && (m.guest === 'C:\\ci\\src' || m.guest === 'C:\\ci\\stage' || m.guest === 'C:\\ci\\out')) return `per-run map ${m.guest} must be under probe-out/ci`;
    for (const n of maps) if (n !== m && m.ro && !n.ro && under(m.host, n.host)) return `read-only map ${m.guest} holds the writable map`;
  }
  return null;
}
export function wsbXml(maps: Map[], memoryMB: number): string {
  const mf = maps.map(m => `    <MappedFolder><HostFolder>${xml(m.host)}</HostFolder><SandboxFolder>${m.guest}</SandboxFolder><ReadOnly>${m.ro}</ReadOnly></MappedFolder>`);
  return ['<Configuration>', '  <vGPU>Disable</vGPU>', '  <Networking>Disable</Networking>', '  <AudioInput>Disable</AudioInput>', '  <VideoInput>Disable</VideoInput>',
    '  <PrinterRedirection>Disable</PrinterRedirection>', '  <ClipboardRedirection>Disable</ClipboardRedirection>', '  <ProtectedClient>Enable</ProtectedClient>',
    `  <MemoryInMB>${memoryMB}</MemoryInMB>`, '  <MappedFolders>', ...mf, '  </MappedFolders>',
    '  <LogonCommand><Command>C:\\ci\\stage\\run.cmd</Command></LogonCommand>', '</Configuration>', ''].join('\r\n');
}
// the LogonCommand: fixed text, the only variable is the validated sha. Node and Git come from the read-only tools map; csc is the
// Windows .NET Framework one inside the Sandbox. The Sandbox shuts itself down at the end.
export function runCmd(sha: string): string {
  if (!SHA.test(sha)) throw new Error('bad sha');
  return ['@echo off', 'set "PATH=C:\\ci\\tools\\node;C:\\ci\\tools\\git\\cmd;C:\\ci\\tools\\git\\usr\\bin;%SystemRoot%\\Microsoft.NET\\Framework\\v4.0.30319;%PATH%"',
    `node C:\\ci\\stage\\sandbox-run.ts --sha ${sha} > C:\\ci\\out\\runner.log 2>&1`, 'shutdown /s /t 5', ''].join('\r\n');
}

// ---------- state ----------
export type State = { done: Record<string, { branch: string; verdict: string; at: number }>; starts: number[]; infra: Record<string, number>; pending: { sha: string; body: string }[] };
export const loadState = (text: string | null): State => {
  try { const o = JSON.parse(text ?? ''); return { done: o.done ?? {}, starts: Array.isArray(o.starts) ? o.starts.filter((n: unknown) => typeof n === 'number') : [], infra: o.infra ?? {}, pending: Array.isArray(o.pending) ? o.pending : [] }; }
  catch { return { done: {}, starts: [], infra: {}, pending: [] }; }
};

// ---------- environment ----------
export type Launcher = { start: (wsbFile: string) => void; running: () => boolean; stop: () => void };
export type Fs = { exists: (p: string) => boolean; read: (p: string) => string | null; write: (p: string, t: string) => void; list: (p: string) => string[]; mkdir: (p: string) => void;
  rm: (p: string) => void; copy: (a: string, b: string) => void; dirBytes: (p: string) => number };
export type TickEnv = {
  cfg: Config; ciDir: string; queueDir: string; mainRoot: string; selfDir: string; dry: boolean;
  now: () => number; sleep: (ms: number) => Promise<void>; procs: () => Proc[]; harnessBusy: (dir: string, procs: Proc[], now: number) => string[];
  fs: Fs; run: Run; launcher: Launcher; post: Post; token: () => string; log: (s: string) => void; alive: (pid: number) => boolean; pid: number;
  heads?: () => Head[];   // dry run from a local clone; default: fetch into mirror.git
};
const inside = (ciDir: string, sub: string, p: string) => { const d = norm(join(ciDir, sub)), q = norm(p); return q.startsWith(d + '\\') || q.startsWith(d + '/'); };
function cleanup(e: TickEnv, dir: string) {
  if (!inside(e.ciDir, 'runs', dir)) throw new Error(`refusing to delete outside probe-out/ci/runs: ${dir}`);
  if (!e.dry) e.fs.rm(dir);
}

export type WaitOpts = { out: string; timeoutMs: number; maxOutBytes: number; tickMs: number; startMs: number };
// 'done' | 'exited' (closed without done.flag) | 'no-start' | 'timeout' | 'outsize' | 'aborted: <why>'
export async function waitRun(e: TickEnv, o: WaitOpts): Promise<string> {
  const t0 = e.now(); let seen = false;
  for (;;) {
    await e.sleep(o.tickMs);
    const up = e.launcher.running(); seen ||= up;
    if (e.fs.exists(join(o.out, 'done.flag'))) {
      for (let i = 0; i < 4 && e.launcher.running(); i++) await e.sleep(o.tickMs);
      if (e.launcher.running()) e.launcher.stop();
      return 'done';
    }
    if (seen && !up) return 'exited';
    if (!seen && e.now() - t0 > o.startMs) { e.launcher.stop(); return 'no-start'; }
    if (e.now() - t0 > o.timeoutMs) { e.launcher.stop(); return 'timeout'; }
    if (e.fs.dirBytes(o.out) > o.maxOutBytes) { e.launcher.stop(); return 'outsize'; }
    const b = busyNow({ queueDir: e.queueDir, mainRoot: e.mainRoot, ciDir: e.ciDir, procs: e.procs(), now: e.now(), exists: e.fs.exists, read: e.fs.read, list: e.fs.list, harnessBusy: e.harnessBusy, ignoreSandbox: true });
    if (b.length) { e.launcher.stop(); return `aborted: ${b[0]}`; }
  }
}

// ---------- one tick ----------
export async function tick(e: TickEnv): Promise<string> {
  const say = (s: string) => { e.log(s); return s; };
  if (e.fs.exists(join(e.ciDir, 'off'))) return say('off: probe-out/ci/off present');
  const lock = join(e.ciDir, 'tick.lock');
  if (e.fs.exists(lock)) {
    const pid = Number(e.fs.read(join(lock, 'pid')) ?? 0);
    if (pid && e.alive(pid)) return say(`skip: tick ${pid} still running`);
    cleanupLock(e, lock);
  }
  if (!e.dry) { e.fs.mkdir(lock); e.fs.write(join(lock, 'pid'), String(e.pid)); }
  try { return await tickLocked(e, say); } finally { if (!e.dry) cleanupLock(e, lock); }
}
function cleanupLock(e: TickEnv, lock: string) { if (!e.dry) e.fs.rm(lock); }

async function tickLocked(e: TickEnv, say: (s: string) => string): Promise<string> {
  const stFile = join(e.ciDir, 'state.json'), st = loadState(e.fs.read(stFile)), now = e.now();
  const save = () => { if (!e.dry) e.fs.write(stFile, JSON.stringify(st, null, 1)); };
  // comments that failed to post earlier go first (network only, nothing runs)
  for (const p of [...st.pending]) {
    if (e.dry) break;
    const r = await e.post(e.cfg.repo, e.cfg.pr, p.body, e.token()).catch(() => ({ ok: false, status: 0 }));
    if (r.ok) st.pending = st.pending.filter(x => x !== p); else e.log(`comment for ${p.sha.slice(0, 12)} still pending (HTTP ${r.status})`);
  }
  save();
  const busy = busyNow({ queueDir: e.queueDir, mainRoot: e.mainRoot, ciDir: e.ciDir, procs: e.procs(), now, exists: e.fs.exists, read: e.fs.read, list: e.fs.list, harnessBusy: e.harnessBusy, allowedUtcHours: e.cfg.allowedUtcHours });
  if (busy.length) return say(`busy: ${busy.join('; ')}`);
  const recent = st.starts.filter(t => now - t < 60 * MIN);
  if (recent.length >= e.cfg.runsPerHour) return say(`rate: ${recent.length} run(s) in the last hour (max ${e.cfg.runsPerHour})`);
  const heads = e.heads ? e.heads() : fetchHeads(e.run, join(e.ciDir, 'mirror.git'), e.cfg.repo, e.token(), e.fs.exists);
  const todo = heads.filter(h => !st.done[h.sha] && branchOk(h.branch) && SHA.test(h.sha));
  if (!todo.length) return say(`idle: ${heads.length} redemptor head(s), all built`);
  const h = todo[0], mirror = join(e.ciDir, 'mirror.git');
  const dir = join(e.ciDir, 'runs', h.sha.slice(0, 12)), src = join(dir, 'src'), out = join(dir, 'out'), stage = join(dir, 'stage');
  const finish = (verdict: string, body: string) => {
    st.done[h.sha] = { branch: h.branch, verdict, at: now }; st.pending.push({ sha: h.sha, body }); save();
  };
  const flush = async () => {
    for (const p of [...st.pending]) {
      const r = await e.post(e.cfg.repo, e.cfg.pr, p.body, e.token()).catch(() => ({ ok: false, status: 0 }));
      if (r.ok) st.pending = st.pending.filter(x => x !== p); else e.log(`comment for ${p.sha.slice(0, 12)} pending (HTTP ${r.status})`);
    }
    save();
  };
  // the export: tree checked first (no symlinks or submodules, size cap), then git archive + tar into runs/<sha12>/src
  if (!e.dry) {
    for (const d of e.fs.list(join(e.ciDir, 'runs'))) cleanup(e, join(e.ciDir, 'runs', d));   // leftovers of a killed tick
    const ls = e.run('git', ['-C', mirror, 'ls-tree', '-r', '-l', '--full-tree', h.sha]);
    const tc = ls.code ? { ok: false, why: 'git ls-tree failed', bytes: 0 } : treeCheck(ls.out);
    if (!tc.ok) { finish('FAIL', buildComment({ sha: h.sha, branch: h.branch, problem: `export refused: ${tc.why}` })); await flush(); return say(`refused ${h.branch} ${h.sha.slice(0, 12)}: ${tc.why}`); }
    for (const d of [src, out, stage]) e.fs.mkdir(d);
    const tar = join(dir, 'src.tar');
    const a = e.run('git', ['-C', mirror, 'archive', '--format=tar', '-o', tar, h.sha]);
    const x = a.code ? a : e.run('tar', ['-xf', tar, '-C', src]);
    e.fs.rm(tar);
    if (x.code) { cleanup(e, dir); return say(`export failed for ${h.sha.slice(0, 12)}: ${x.out.slice(0, 200)}`); }
  }
  const maps = sandboxMaps({ src, out, stage, tools: e.cfg.toolsDir, steamRef: e.cfg.steamRefDir, eaRef: e.cfg.eaRefDir });
  const mp = mapsProblem(maps, e.cfg.tokenFile, e.ciDir);
  if (mp) { if (!e.dry) cleanup(e, dir); return say(`config refused: ${mp}`); }
  const wsb = wsbXml(maps, e.cfg.memoryMB), cmd = runCmd(h.sha);
  if (e.dry) {
    e.log(`would build ${h.branch} ${h.sha} (${todo.length} new head(s))`);
    e.log(`--- run.wsb\n${wsb}--- stage/run.cmd\n${cmd}--- sample comment (fake result)`);
    e.log(buildComment({ sha: h.sha, branch: h.branch, problem: 'dry run: nothing was built' }));
    return `dry: would build ${h.branch} ${h.sha.slice(0, 12)}`;
  }
  e.fs.copy(join(e.selfDir, 'sandbox-run.ts'), join(stage, 'sandbox-run.ts'));
  e.fs.write(join(stage, 'run.cmd'), cmd);
  const wsbFile = join(dir, 'run.wsb'); e.fs.write(wsbFile, wsb);
  st.starts = [...recent, now]; save();
  e.log(`start ${h.branch} ${h.sha.slice(0, 12)}`);
  e.launcher.start(wsbFile);
  const how = await waitRun(e, { out, timeoutMs: e.cfg.timeoutMin * MIN, maxOutBytes: e.cfg.maxOutMB << 20, tickMs: 15000, startMs: 5 * MIN });
  let msg: string;
  if (how.startsWith('aborted') || how === 'no-start') {
    st.infra[h.sha] = (st.infra[h.sha] ?? 0) + (how === 'no-start' ? 1 : 0);
    if (st.infra[h.sha] >= 3) finish('FAIL', buildComment({ sha: h.sha, branch: h.branch, problem: 'Windows Sandbox did not start (3 tries)' }));
    else save();
    msg = `${how}: ${h.sha.slice(0, 12)} retried later, no comment`;
  } else {
    const raw = how === 'done' ? e.fs.read(join(out, 'result.json')) : null;
    const parsed: Parsed | undefined = raw === null ? undefined : parseResult(raw, h.sha);
    const problem = how === 'timeout' ? `hard timeout after ${e.cfg.timeoutMin} min, Sandbox closed` : how === 'outsize' ? `output over ${e.cfg.maxOutMB} MB, Sandbox closed`
      : how === 'exited' ? 'Sandbox closed before the run finished' : raw === null ? 'no result.json' : undefined;
    const green = !problem && parsed?.ok && parsed.r.steam.verdict === 'PASS' && parsed.r.ea.verdict !== 'FAIL' && parsed.r.selftest.ran && parsed.r.selftest.fail === 0 && parsed.r.selftest.timeout === 0;
    finish(green ? 'PASS' : 'FAIL', buildComment({ sha: h.sha, branch: h.branch, parsed, problem }));
    msg = `${how}: ${h.branch} ${h.sha.slice(0, 12)} ${green ? 'PASS' : 'FAIL'}`;
  }
  cleanup(e, dir);
  await flush();
  return say(msg);
}

// ---------- real environment (Windows) ----------
const MAIN = (() => { try { return dirname(execFileSync('git', ['-C', import.meta.dirname, 'rev-parse', '--path-format=absolute', '--git-common-dir'], { encoding: 'utf8', windowsHide: true }).trim()); } catch { return resolve(import.meta.dirname, '..', '..'); } })();
export const CI_DIR = process.env.TS3_CI_DIR ? resolve(process.env.TS3_CI_DIR) : join(MAIN, 'probe-out', 'ci');
const SANDBOX_EXE = 'C:\\Windows\\System32\\WindowsSandbox.exe';
const SANDBOX_IMAGES = ['WindowsSandboxRemoteSession.exe', 'WindowsSandboxClient.exe', 'WindowsSandbox.exe'];
export const runReal: Run = (cmd, args, o) => {
  try { return { code: 0, out: execFileSync(cmd, args, { encoding: 'utf8', windowsHide: true, maxBuffer: 256 << 20, cwd: o?.cwd, env: o?.env ? { ...process.env, ...o.env } : undefined, stdio: ['ignore', 'pipe', 'pipe'] }) }; }
  catch (x: any) { return { code: typeof x.status === 'number' ? x.status : 1, out: `${x.stdout ?? ''}${x.stderr ?? ''}${x.message ?? ''}` }; }
};
const realFs: Fs = {
  exists: existsSync, read: p => { try { return readFileSync(p, 'utf8'); } catch { return null; } }, write: (p, t) => writeFileSync(p, t),
  list: p => { try { return readdirSync(p); } catch { return []; } }, mkdir: p => mkdirSync(p, { recursive: true }), rm: p => rmSync(p, { recursive: true, force: true }),
  copy: (a, b) => copyFileSync(a, b),
  dirBytes: p => { let n = 0; const walk = (d: string) => { for (const f of readdirSync(d, { withFileTypes: true })) { const q = join(d, f.name); if (f.isDirectory()) walk(q); else if (f.isFile()) n += statSync(q).size; } }; try { walk(p); } catch { /* gone */ } return n; },
};
export async function realEnv(dry: boolean, cfgFile: string, local?: string): Promise<TickEnv> {
  const cfg = parseConfig(readFileSync(cfgFile, 'utf8'), dry && process.platform !== 'win32' ? process.platform : 'win32');
  const { QUEUE_DIR, MAIN_ROOT } = await import('../harness/hold.ts');
  const { busyReasons } = await import('../harness/idle-watchdog.ts');
  const win = process.platform === 'win32';
  const procs = win ? (await import('../harness/track.ts')).realProcs : () => [] as Proc[];
  const logFile = join(CI_DIR, 'poller.log');
  return {
    cfg, ciDir: CI_DIR, queueDir: QUEUE_DIR, mainRoot: MAIN_ROOT, selfDir: import.meta.dirname, dry,
    now: () => Date.now(), sleep: ms => new Promise(r => setTimeout(r, ms)), procs, harnessBusy: (d, p, n) => busyReasons(d, p, n),
    fs: realFs, run: runReal,
    launcher: {
      start: f => { if (!win) throw new Error('Windows only'); spawn(SANDBOX_EXE, [f], { detached: true, stdio: 'ignore' }).unref(); },
      running: () => procs().some(p => SANDBOX_PROC.test(p.name)),
      stop: () => { for (const im of SANDBOX_IMAGES) runReal('taskkill', ['/F', '/IM', im]); },
    },
    post: postComment,
    token: () => { const t = readFileSync(cfg.tokenFile, 'utf8').trim(); return t; },
    log: s => { const line = `${new Date().toISOString().slice(0, 19)}Z ${s}`; console.log(line); if (!dry) { try { mkdirSync(CI_DIR, { recursive: true }); appendFileSync(logFile, line.split('\n')[0] + '\n'); } catch { /* log only */ } } },
    alive: pid => { try { process.kill(pid, 0); return true; } catch (x: any) { return x.code === 'EPERM'; } },
    pid: process.pid,
    // dry run: a local clone's origin/redemptor/* refs, else the mirror's refs as they are (no fetch, no token)
    heads: local ? () => parseHeads(runReal('git', ['-C', local, 'for-each-ref', '--format=%(refname:strip=3) %(objectname) %(committerdate:unix)', 'refs/remotes/origin/redemptor/']).out)
      : dry ? () => parseHeads(runReal('git', ['-C', join(CI_DIR, 'mirror.git'), 'for-each-ref', '--format=%(refname:strip=2) %(objectname) %(committerdate:unix)', 'refs/heads/redemptor/']).out) : undefined,
  };
}

// ---------- self-check ----------
export async function selfCheck(): Promise<void> {
  const sha = 'a'.repeat(40), sha2 = 'b'.repeat(40);
  // tree listing: real `git ls-tree -r -l --full-tree` lines
  const ls = `100644 blob ${'1'.repeat(40)}    1234\tAGENTS.md\n100755 blob ${'2'.repeat(40)}     99\ttools/x.sh\n`;
  assert.deepEqual(treeCheck(ls), { ok: true, bytes: 1333 });
  assert.equal(treeCheck(ls + `120000 blob ${'3'.repeat(40)}      9\tgame-copy\n`).why, 'symlink in the tree');
  assert.equal(treeCheck(ls + `160000 commit ${'4'.repeat(40)}       -\tvendor/x\n`).why, 'submodule in the tree');
  assert.match(treeCheck(`100644 blob ${'1'.repeat(40)} ${TREE_MAX_BYTES + 1}\tbig.bin\n`).why!, /^tree over/);
  assert.equal(treeCheck('garbage\n').why, 'unreadable tree listing');
  assert.ok(LS_LINE.test(`100644 blob ${'1'.repeat(40)}    1234\tdocs/a b.md`) && !LS_LINE.test(`100644 blob ${'1'.repeat(39)} 1\tx`));
  // paths of this platform (the build laptop runs selftest-all on Windows, CI on Linux)
  const win = process.platform === 'win32', plat = win ? 'win32' : 'linux', R = win ? 'C:\\r' : '/r', X = (...p: string[]) => join(win ? 'C:\\' : '/', ...p);
  const CI = join(R, 'probe-out', 'ci'), run = (s: string) => join(CI, 'runs', s.slice(0, 12));
  // .wsb and run.cmd
  const base = { src: join(run(sha), 'src'), out: join(run(sha), 'out'), stage: join(run(sha), 'stage'), tools: X('ci-tools'), steamRef: X('refs', 'steam167'), eaRef: X('refs', 'ea169') };
  const w = wsbXml(sandboxMaps(base), 8192);
  for (const s of ['<Networking>Disable</Networking>', '<vGPU>Disable</vGPU>', '<ClipboardRedirection>Disable</ClipboardRedirection>', '<LogonCommand><Command>C:\\ci\\stage\\run.cmd</Command></LogonCommand>']) assert.ok(w.includes(s), s);
  assert.equal((w.match(/<ReadOnly>false<\/ReadOnly>/g) ?? []).length, 1, 'one writable map'); assert.equal((w.match(/<MappedFolder>/g) ?? []).length, 6);
  assert.ok(w.includes(`<HostFolder>${base.out}</HostFolder><SandboxFolder>C:\\ci\\out</SandboxFolder><ReadOnly>false</ReadOnly>`));
  assert.ok(w.includes(`<HostFolder>${base.src}</HostFolder><SandboxFolder>C:\\ci\\src</SandboxFolder><ReadOnly>true</ReadOnly>`));
  assert.equal(wsbXml([{ host: 'C:\\a&b<c', guest: 'C:\\ci\\x', ro: true }], 2048).includes('C:\\a&amp;b&lt;c'), true, 'XML-escaped');
  assert.equal(sandboxMaps({ ...base, eaRef: undefined }).length, 5);
  assert.ok(runCmd(sha).includes(`--sha ${sha} > C:\\ci\\out\\runner.log`) && runCmd(sha).endsWith('shutdown /s /t 5\r\n'));
  assert.throws(() => runCmd('x & calc'), /bad sha/);
  const tok = X('secret', 'token');
  assert.equal(mapsProblem(sandboxMaps(base), tok, CI, plat), null);
  assert.match(mapsProblem(sandboxMaps({ ...base, tools: X('secret') }), tok, CI, plat)!, /token/);
  assert.match(mapsProblem(sandboxMaps({ ...base, steamRef: R }), tok, CI, plat)!, /probe-out\/ci|holds the writable/);
  assert.match(mapsProblem(sandboxMaps({ ...base, out: X('elsewhere', 'out') }), tok, CI, plat)!, /under probe-out\/ci/);
  assert.match(mapsProblem([...sandboxMaps(base), { host: base.tools, guest: 'C:\\x', ro: false }], tok, CI, plat)!, /one writable/);
  assert.match(mapsProblem(sandboxMaps({ ...base, tools: win ? 'C:\\a&b' : '/a$b' }), tok, CI, plat)!, /refused/);
  // whole ticks with fakes
  const files = new Map<string, string>(), log: string[] = [], posted: string[] = [], started: string[] = [];
  let clock = Date.UTC(2026, 11, 16, 3), sandboxUp = false, procsNow: Proc[] = [];
  const ranGit: string[][] = [];
  const cfg = parseConfig(JSON.stringify({ repo: 'o/r', pr: 3, steamRefDir: base.steamRef, eaRefDir: base.eaRef, toolsDir: base.tools, tokenFile: tok }), plat);
  const below = (p: string) => (k: string) => k.startsWith(p + sep);
  const fakeFs: Fs = { exists: p => files.has(p) || [...files.keys()].some(below(p)), read: p => files.get(p) ?? null, write: (p, t) => { files.set(p, t); },
    list: d => [...new Set([...files.keys()].filter(below(d)).map(k => k.slice(d.length + 1).split(sep)[0]))], mkdir: () => {},
    rm: p => { for (const k of [...files.keys()]) if (k === p || below(p)(k)) files.delete(k); }, copy: (a, b) => files.set(b, `copy of ${a}`), dirBytes: () => 1000 };
  const mkEnv = (over: Partial<TickEnv> = {}): TickEnv => ({
    cfg, ciDir: CI, queueDir: join(R, 'probe-out', 'queue'), mainRoot: R, selfDir: join(R, 'tools', 'ci'), dry: false,
    now: () => clock, sleep: async ms => { clock += ms; }, procs: () => procsNow, harnessBusy: () => [], fs: fakeFs,
    run: (cmd, args) => { ranGit.push([cmd, ...args]); return { code: 0, out: args.includes('ls-tree') ? ls : '' }; },
    launcher: { start: f => { started.push(f); sandboxUp = true; }, running: () => sandboxUp, stop: () => { sandboxUp = false; } },
    post: async (_r, _p, body) => { posted.push(body); return { ok: true, status: 201 }; }, token: () => 'ghp_' + 'x'.repeat(36), log: s => log.push(s),
    alive: () => false, pid: 42, heads: () => [{ branch: 'redemptor/a', sha, at: 1 }, { branch: 'redemptor/b', sha: sha2, at: 2 }], ...over });
  const stateNow = () => loadState(files.get(join(CI, 'state.json'))!);
  const good = { schema: 'ts3-ci-result/1', sha, steam: { verdict: 'PASS' }, ea: { verdict: 'PASS' }, selftest: { pass: 9, fail: 0, timeout: 0, skip: 1, ran: true }, failing: [], durationS: 500 };
  // the Sandbox "runs" for 3 ticks of 15 s, then writes result.json + done.flag and closes
  let ticks = 0;
  const finishes = (s: string, result: object, at = 3) => async (ms: number) => { clock += ms; if (sandboxUp && ++ticks === at) { files.set(join(run(s), 'out', 'result.json'), JSON.stringify(result)); files.set(join(run(s), 'out', 'done.flag'), 'done'); sandboxUp = false; } };
  let r = await tick(mkEnv({ sleep: finishes(sha, good) }));
  assert.equal(r, 'done: redemptor/a aaaaaaaaaaaa PASS');
  assert.deepEqual(started, [join(run(sha), 'run.wsb')]);
  assert.equal(posted.length, 1); assert.ok(posted[0].startsWith('**From Alienware build**') && posted[0].includes('selftest-all: 9 PASS, 0 FAIL'));
  assert.ok(![...files.keys()].some(below(join(CI, 'runs'))), 'run folder deleted');
  assert.ok(!files.has(join(CI, 'tick.lock', 'pid')), 'lock released');
  assert.equal(files.get(join(run(sha), 'stage', 'sandbox-run.ts')), undefined, 'stage deleted with the run');
  assert.equal(stateNow().done[sha].verdict, 'PASS'); assert.equal(stateNow().pending.length, 0); assert.equal(stateNow().starts.length, 1);
  assert.ok(ranGit.some(a => a.includes('archive')) && ranGit.some(a => a[0] === 'tar'), 'git archive + tar');
  // second tick: rate limit 2/h allows one more; the next head is b; it closes without done.flag
  ticks = 0; posted.length = 0;
  r = await tick(mkEnv({ sleep: async ms => { clock += ms; if (sandboxUp && ++ticks === 2) sandboxUp = false; } }));
  assert.equal(r, 'exited: redemptor/b bbbbbbbbbbbb FAIL'); assert.ok(posted[0].includes('Sandbox closed before the run finished'));
  // third: a new head but 2 starts this hour -> rate; an hour later both old heads -> idle
  const sha3 = 'c'.repeat(40), heads3 = () => [{ branch: 'redemptor/c', sha: sha3, at: 3 }];
  assert.match(await tick(mkEnv({ heads: heads3 })), /^rate: 2 run\(s\)/);
  clock += 61 * MIN;
  assert.match(await tick(mkEnv()), /^idle: 2 redemptor head/);
  // busy before start, off switch, a live tick lock: nothing started
  started.length = 0;
  assert.match(await tick(mkEnv({ heads: heads3, harnessBusy: () => ['job sb-1'] })), /^busy: job sb-1/); assert.equal(started.length, 0);
  files.set(join(CI, 'off'), ''); assert.match(await tick(mkEnv({ heads: heads3 })), /^off/); files.delete(join(CI, 'off'));
  files.set(join(CI, 'tick.lock', 'pid'), '7'); assert.match(await tick(mkEnv({ heads: heads3, alive: () => true })), /^skip: tick 7/); files.delete(join(CI, 'tick.lock', 'pid'));
  // game work starts mid-run: Sandbox stopped, no comment, sha not done
  posted.length = 0; let n = 0;
  r = await tick(mkEnv({ heads: heads3, sleep: async ms => { clock += ms; if (++n === 2) procsNow = [{ pid: 9, ppid: 1, name: 'TS3.exe', cmd: '' }]; } }));
  procsNow = [];
  assert.equal(r, 'aborted: game TS3.exe pid 9: cccccccccccc retried later, no comment'); assert.equal(posted.length, 0); assert.equal(sandboxUp, false);
  assert.equal(stateNow().done[sha3], undefined);
  // hard timeout: FAIL comment
  clock += 61 * MIN; posted.length = 0;
  r = await tick(mkEnv({ heads: heads3 }));
  assert.equal(r, 'timeout: redemptor/c cccccccccccc FAIL'); assert.ok(posted[0].includes('hard timeout after 30 min')); assert.equal(sandboxUp, false);
  // output over the cap: FAIL; a symlink in the tree: refused before any Sandbox
  clock += 61 * MIN; posted.length = 0; const sha4 = 'd'.repeat(40);
  r = await tick(mkEnv({ heads: () => [{ branch: 'redemptor/d', sha: sha4, at: 4 }], fs: { ...fakeFs, dirBytes: () => (cfg.maxOutMB << 20) + 1 } }));
  assert.equal(r, 'outsize: redemptor/d dddddddddddd FAIL');
  clock += 61 * MIN; posted.length = 0; started.length = 0; const sha5 = 'e'.repeat(40);
  r = await tick(mkEnv({ heads: () => [{ branch: 'redemptor/e', sha: sha5, at: 5 }], run: (_c, a) => ({ code: 0, out: a.includes('ls-tree') ? `120000 blob ${'3'.repeat(40)}      9\tx\n` : '' }) }));
  assert.match(r, /^refused redemptor\/e eeeeeeeeeeee: symlink/); assert.equal(started.length, 0); assert.ok(posted[0].includes('export refused: symlink in the tree'));
  // result.json lies about its sha: refused, FAIL
  clock += 61 * MIN; posted.length = 0; ticks = 0; const sha6 = 'f'.repeat(40);
  r = await tick(mkEnv({ heads: () => [{ branch: 'redemptor/f', sha: sha6, at: 6 }], sleep: finishes(sha6, { ...good, sha }, 1) }));
  assert.equal(r, 'done: redemptor/f ffffffffffff FAIL'); assert.ok(posted[0].includes('result.json refused: result sha'));
  // a green result with an EA build failure is FAIL
  clock += 61 * MIN; posted.length = 0; ticks = 0; const shaE = '6'.repeat(40);
  r = await tick(mkEnv({ heads: () => [{ branch: 'redemptor/ea', sha: shaE, at: 6 }], sleep: finishes(shaE, { ...good, sha: shaE, ea: { verdict: 'FAIL' } }, 1) }));
  assert.equal(r, 'done: redemptor/ea 666666666666 FAIL');
  // a failed post stays pending and goes out on the next tick
  clock += 61 * MIN; const sha7 = '7'.repeat(40); ticks = 0; let ok = false; posted.length = 0;
  const post: Post = async (_a, _b, body) => { posted.push(body); return { ok, status: ok ? 201 : 502 }; };
  await tick(mkEnv({ heads: () => [{ branch: 'redemptor/g', sha: sha7, at: 7 }], post, sleep: async ms => { clock += ms; if (sandboxUp && ++ticks === 2) sandboxUp = false; } }));
  assert.equal(stateNow().pending.length, 1); ok = true;
  await tick(mkEnv({ heads: () => [{ branch: 'redemptor/g', sha: sha7, at: 7 }], post }));
  assert.equal(stateNow().pending.length, 0); assert.equal(posted.length, 2);
  // the Sandbox never comes up: no comment until the third try
  const sha8 = '9'.repeat(40), h8 = () => [{ branch: 'redemptor/n', sha: sha8, at: 9 }], dead = { start: () => {}, running: () => false, stop: () => {} };
  for (let i = 1; i <= 3; i++) {
    clock += 61 * MIN; posted.length = 0;
    assert.equal(await tick(mkEnv({ heads: h8, launcher: dead })), 'no-start: 999999999999 retried later, no comment');
    assert.equal(posted.length, i === 3 ? 1 : 0, `try ${i}`);
  }
  assert.ok(posted[0].includes('Windows Sandbox did not start (3 tries)'));
  // the dry run starts nothing, writes nothing, posts nothing
  const before = [...files.keys()]; started.length = 0; posted.length = 0; log.length = 0;
  r = await tick(mkEnv({ dry: true, heads: () => [{ branch: 'redemptor/h', sha: '8'.repeat(40), at: 8 }] }));
  assert.equal(r, 'dry: would build redemptor/h 888888888888'); assert.equal(started.length, 0); assert.equal(posted.length, 0);
  assert.deepEqual([...files.keys()], before); assert.ok(log.some(l => l.includes('<Networking>Disable</Networking>')));
  // cleanup refuses anything outside probe-out/ci/runs
  assert.throws(() => cleanup(mkEnv(), join(R, 'probe-out', 'queue')), /refusing/);
  assert.throws(() => cleanup(mkEnv(), join(CI, 'runs')), /refusing/);
  console.log('mod-poller self-check ok');
}

if (process.argv[1] && fileURLToPath(import.meta.url) === process.argv[1]) {
  const { values, positionals } = parseArgs({ allowPositionals: true, options: { 'self-check': { type: 'boolean' }, 'dry-run': { type: 'boolean' }, config: { type: 'string' }, local: { type: 'string' } } });
  if (values['self-check']) await selfCheck();
  else if (values['dry-run'] || positionals[0] === 'tick') {
    const e = await realEnv(!!values['dry-run'], values.config ?? join(CI_DIR, 'config.json'), values.local);
    if (!values['dry-run'] && process.platform !== 'win32') { console.error('tick runs on Windows only; use --dry-run'); process.exit(3); }
    console.log(await tick(e));
  } else if (positionals[0] === 'status') {
    const st = loadState(realFs.read(join(CI_DIR, 'state.json')));
    console.log(`off: ${existsSync(join(CI_DIR, 'off')) ? 'yes' : 'no'}; done: ${Object.keys(st.done).length}; pending comments: ${st.pending.length}; starts last hour: ${st.starts.filter(t => Date.now() - t < 60 * MIN).length}`);
    for (const [s, d] of Object.entries(st.done).slice(-10)) console.log(`  ${s.slice(0, 12)} ${d.branch} ${d.verdict} ${new Date(d.at).toISOString().slice(0, 16)}Z`);
  } else console.log('usage: node tools/ci/mod-poller.ts tick | --dry-run | status | --self-check');
}
