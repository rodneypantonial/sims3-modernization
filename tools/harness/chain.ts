// A chain of game test queues run one at a time, outside any AI session (replaces the hand-written probe-out/queue/chain-*.sh).
//   node tools/harness/chain.ts start <name> [--stop-on-fail] [--replace] [--after <chain>[,<chain>]] <queue-spec>...   detach, print PID and log path
//     an existing name (running, ended or stopped) is refused; --replace stops a chain of that name that still waits (not one running a queue).
//     Arming runs preflight.ts on every queue (about 1 min per queue, progress printed): never wrap it in `timeout 60`, use `timeout 900`.
//     --after: wait until each named chain has ended, stopped or died before the first queue (Phase B after Phase A lanes)
//   node tools/harness/chain.ts status <name>                                   current queue, done / left, exit codes
//   node tools/harness/chain.ts stop <name>                                     kill the queue child and EVERY live `chain.ts run <name>` process, by PID only
//   node tools/harness/chain.ts --self-test
// queue-spec: `path/to/queue.json` (relative to this checkout's repo root) or `<worktree-dir>:<queue.json path>` (the queue lives in
// that worktree; it runs with cwd = the worktree, so its own queue.ts, game-copy junction and pinned builds are used). A relative
// worktree-dir is resolved from the repo root.
// Before each queue the chain waits (poll 30 s) until `track.ts status` shows no job, no game and no queue, then runs
// `node tools/harness/queue.ts <q> < /dev/null`. A FAIL (non-zero exit) goes on to the next queue unless --stop-on-fail.
// State probe-out/queue/chain-<name>.json, log chain-<name>.log (hold.ts QUEUE_DIR: shared by all worktrees). track.ts lists the
// running chain in "chains:" as chain-<name>.ts and `track.ts stop|switch` kills it like a chain script. Two chains never start
// a queue at the same moment: chain-run.lock (mkdir, holder pid) is held while a queue runs.
import { execFileSync, spawn, spawnSync } from 'node:child_process';
import { closeSync, existsSync, mkdirSync, openSync, readdirSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { isAbsolute, join, resolve } from 'node:path';
import { QUEUE_DIR } from './hold.ts';
import { classify, type Proc, realProcs } from './track.ts';
import { failed, preflight, type Row, PREFLIGHT_EXIT, report as preflightReport } from './preflight.ts';

const HERE = import.meta.dirname, ROOT = resolve(HERE, '..', '..');
const stamp = () => new Date().toISOString().replace('T', ' ').slice(0, 19);
const sleep = (ms: number) => new Promise(r => setTimeout(r, ms));

export type Q = { spec: string; cwd: string; queue: string; status: 'wait' | 'run' | 'done'; preflight?: string; start?: string; end?: string; exit?: number };
export type State = { name: string; pid: number; child?: number; stopOnFail: boolean; after?: string[]; started: string; ended?: string; stopped?: string; queues: Q[] };

// `C:\x\wt:tools/..json` has a drive colon: split at the last colon that is not a drive letter prefix
export function parseSpec(spec: string, root = ROOT): { cwd: string; queue: string } {
  if (!/\.json$/i.test(spec)) throw new Error(`queue spec "${spec}": expected path/to/queue.json or <worktree-dir>:<queue.json>`);
  const m = /^((?:[A-Za-z]:)?[^:]+?):(?![\\/])(.+)$/.exec(spec); // an optional drive colon (C:\) is not the separator
  if (!m) return { cwd: root, queue: spec };
  return { cwd: isAbsolute(m[1]) ? resolve(m[1]) : resolve(root, m[1]), queue: m[2] };
}

// track.ts status text -> what is busy ('' = idle)
export function busyFrom(statusText: string): string {
  const busy: string[] = [];
  for (const k of ['job', 'game', 'queues']) { const m = new RegExp(`^${k}:\\s+(.*)$`, 'm').exec(statusText); if (!m) return `no "${k}:" line in track.ts status`; if (m[1].trim() !== '-') busy.push(`${k} ${m[1].trim()}`); }
  return busy.join('; ');
}

const paths = (name: string, dir = QUEUE_DIR) => ({ state: join(dir, `chain-${name}.json`), log: join(dir, `chain-${name}.log`), lock: join(dir, 'chain-run.lock') });
const readState = (f: string): State | null => { try { return JSON.parse(readFileSync(f, 'utf8')); } catch { return null; } };
const writeState = (f: string, s: State) => { writeFileSync(f + '.tmp', JSON.stringify(s, null, 1)); renameSync(f + '.tmp', f); };
const alive = (pid: number) => { try { process.kill(pid, 0); return true; } catch (e: any) { return e.code === 'EPERM'; } };

export type Deps = { afterBusy?: (names: string[]) => string; idle: () => string; runQueue: (q: Q, onPid: (pid: number) => void) => Promise<number>; sleep: (ms: number) => Promise<void>; log: (m: string) => void; save: (s: State) => void; lock: () => boolean; unlock: () => void; pollMs: number; preflight?: (q: Q) => string };
export async function runChain(s: State, d: Deps): Promise<State> {
  for (let n = 0; s.after?.length && d.afterBusy; n++) {
    const why = d.afterBusy(s.after); if (!why) break;
    if (n % 20 === 0) d.log(`waiting for chain(s) to end: ${why}`);
    await d.sleep(d.pollMs);
  }
  for (const q of s.queues) {
    for (let n = 0; ; n++) {
      const why = d.idle();
      if (!why && d.lock()) break;
      if (n % 20 === 0) d.log(`waiting before ${q.queue}: ${why || 'another chain starts a queue'}`);
      await d.sleep(d.pollMs);
    }
    q.status = 'run'; q.start = stamp(); d.save(s);
    // preflight.ts with this chain's copy (the queue's own worktree may predate it): FAIL = FAIL-preflight, the queue never starts
    const pf = d.preflight?.(q) ?? '';
    if (pf) { q.exit = PREFLIGHT_EXIT; q.preflight = pf; d.unlock(); d.log(`FAIL-preflight ${q.queue}: ${pf}`); }
    else {
      d.log(`start ${q.queue} (cwd ${q.cwd})`);
      try { q.exit = await d.runQueue(q, pid => { s.child = pid; d.save(s); }); } finally { d.unlock(); }
    }
    q.status = 'done'; q.end = stamp(); s.child = undefined; d.save(s);
    d.log(`end ${q.queue} exit=${q.exit}`);
    if (q.exit !== 0 && s.stopOnFail) { d.log(`stop: ${q.queue} failed and --stop-on-fail`); break; }
  }
  s.ended = stamp(); s.child = undefined; d.save(s); d.log('chain done');
  return s;
}

export const summary = (s: State) => {
  const cur = s.queues.find(q => q.status === 'run'), left = s.queues.filter(q => q.status === 'wait'), done = s.queues.filter(q => q.status === 'done');
  const up = !s.ended && !s.stopped && alive(s.pid);
  return [`chain ${s.name}: ${s.ended ? `ended ${s.ended}` : s.stopped ? `stopped ${s.stopped}` : up ? `running (pid ${s.pid}${s.child ? `, queue pid ${s.child}` : ''})` : 'DEAD (process gone without ending)'}`,
    `current:  ${cur ? `${cur.queue} since ${cur.start}` : '-'}`, `done:     ${done.length}${done.length ? ` ${done.map(q => `${q.queue.replace(/^.*[\\/]/, '').replace(/\.json$/, '')}=${q.exit}`).join(' ')}` : ''}`,
    `left:     ${left.length}${left.length ? ` ${left.map(q => q.queue.replace(/^.*[\\/]/, '').replace(/\.json$/, '')).join(' ')}` : ''}`];
};

function killPid(pid: number) { // by PID only, with its children
  try { if (process.platform === 'win32') execFileSync('taskkill', ['/T', '/F', '/PID', String(pid)], { windowsHide: true, stdio: 'ignore', timeout: 15000 }); else process.kill(pid, 'SIGTERM'); return true; } catch { return false; }
}

// arm-time preflight with progress (each queue takes about a minute: a silent arm looked hung and got wrapped in `timeout 60`)
export function armPreflight(queues: Q[], run: (q: Q) => Row[], out: (m: string) => void, now: () => number = Date.now): { q: Q; rows: Row[] } | null {
  for (const q of queues) {
    const t0 = now(); out(`preflight ${q.queue} ...`);
    const rows = run(q);
    if (failed(rows)) return { q, rows };
    out(`preflight ${q.queue}: ok (${Math.round((now() - t0) / 1000)} s)`);
  }
  return null;
}

// every live `node chain.ts run <name>` process, not only the pid in the state file (2026-12-04: a re-armed chain left the old waiting
// one alive; both then started the same queues)
export const runProcs = (all: Proc[], name: string, self = process.pid): Proc[] => classify(all, self).chains.filter(p => p.script === `chain-${name}.ts`);

// start guard: an existing chain name (running, ended or stopped) is refused unless --replace; --replace only takes over a chain that
// still WAITS (no queue running) and names every process to kill. { error } = refuse, else { kill: pids }
export function armCheck(name: string, old: State | null, replace: boolean, procs: Proc[], isAlive: (pid: number) => boolean = alive): { error?: string; kill: number[] } {
  const live = [...new Set([...(old && !old.ended && !old.stopped && old.pid && isAlive(old.pid) ? [old.pid] : []), ...procs.map(p => p.pid)])];
  const what = !old ? `${live.length} stray process(es)` : old.ended ? `ended ${old.ended}` : old.stopped ? `stopped ${old.stopped}` : live.length ? `running (pid ${live.join(', ')})` : 'DEAD';
  if (!old && !live.length) return { kill: [] };
  if (!replace) return { error: `chain ${name} exists (${what}): pick another name, or --replace (stops it first, only while it still waits)`, kill: [] };
  const busy = old?.queues.filter(q => q.status === 'run').map(q => q.queue) ?? [];
  if (live.length && (busy.length || (old?.child && isAlive(old.child)))) return { error: `chain ${name} runs a queue now (${busy.join(', ') || `pid ${old?.child}`}): --replace only takes over a waiting chain; node tools/harness/chain.ts stop ${name} first`, kill: [] };
  return { kill: live };
}
// stop: the queue child, the state pid and every other live `chain.ts run <name>` process
export const stopTargets = (s: State | null, procs: Proc[]): { label: string; pid: number }[] => {
  const seen = new Set<number>(), out: { label: string; pid: number }[] = [];
  for (const [label, pid] of [['queue', s?.child], ['chain', s?.pid], ...procs.map(p => ['chain', p.pid] as const)] as [string, number | undefined][]) if (pid && !seen.has(pid)) { seen.add(pid); out.push({ label, pid }); }
  return out;
};

function realDeps(name: string): Deps {
  const p = paths(name);
  return {
    afterBusy: names => names.filter(n => { const o = readState(paths(n).state); return o && !o.ended && !o.stopped && alive(o.pid); }).join(' '),
    pollMs: 30000, sleep, save: s => writeState(p.state, s), log: m => console.log(`${stamp()} chain ${name}: ${m}`),
    idle: () => { const r = spawnSync(process.execPath, [join(HERE, 'track.ts'), 'status'], { windowsHide: true, encoding: 'utf8', timeout: 90000, stdio: ['ignore', 'pipe', 'pipe'] }); return r.error || r.status !== 0 ? `track.ts status failed (${r.error?.message ?? `exit ${r.status}`})` : busyFrom(r.stdout); },
    lock: () => {
      try { mkdirSync(p.lock); } catch (e: any) {
        if (e.code !== 'EEXIST') throw e;
        const pid = Number(readFileSync(join(p.lock, 'pid'), 'utf8').trim());
        if (pid && alive(pid)) return false;
        rmSync(p.lock, { recursive: true, force: true }); try { mkdirSync(p.lock); } catch { return false; }
      }
      writeFileSync(join(p.lock, 'pid'), String(process.pid)); return true;
    },
    unlock: () => rmSync(p.lock, { recursive: true, force: true }),
    preflight: q => { try { const rows = preflight(resolve(q.cwd, q.queue), { cwd: q.cwd }); return failed(rows) ? preflightReport(rows).filter(l => /^s+FAIL/.test(l)).map(l => l.trim()).join(' | ') : ''; } catch (e) { return `preflight error: ${e}`; } },
    runQueue: (q, onPid) => new Promise(res => {
      const c = spawn(process.execPath, ['tools/harness/queue.ts', q.queue], { windowsHide: true, cwd: q.cwd, stdio: ['ignore', 'inherit', 'inherit'] });
      if (c.pid) onPid(c.pid);
      c.on('error', e => { console.log(`${stamp()} chain ${name}: spawn failed: ${e.message}`); res(127); });
      c.on('exit', (code, sig) => res(code ?? (sig ? 128 : 1)));
    }),
  };
}

// A detached chain has no console, so every child_process call without windowsHide flashes a new console window on Windows.
// Returns "file:line" for each spawn/exec call in `src` that lacks windowsHide, unless a `// visible: <reason>` comment sits on its first or last line.
export function lintHide(src: string, file = ''): string[] {
  const bad: string[] = [], lines = src.split('\n'), re = /(?<![\w.])(?:(?:cp|child_process)\.)?\b(?:spawn|spawnSync|execFile|execFileSync|exec|execSync)\(/g;
  for (let m: RegExpExecArray | null; (m = re.exec(src));) {
    let i = re.lastIndex, d = 1, q = '';
    for (; i < src.length && d > 0; i++) { const c = src[i]; // shortcut: quote-aware paren match, a regex literal with an unbalanced quote or paren would confuse it; the self-test scans the real files
      if (q) { if (c === '\\') i++; else if (c === q) q = ''; } else if (c === '\'' || c === '"' || c === '`') q = c; else if (c === '(') d++; else if (c === ')') d--; }
    if (/windowsHide/.test(src.slice(m.index, i))) continue;
    const a = src.slice(0, m.index).split('\n').length, b = a + src.slice(m.index, i).split('\n').length - 1;
    if (/\/\/ visible: \S/.test(lines[a - 1] + (lines[b - 1] ?? ''))) continue;
    bad.push(`${file}:${a}`);
  }
  return bad;
}

const [cmd, ...rest] = process.argv.slice(2);
if (cmd === '--self-test') {
  const assert = (await import('node:assert')).strict;
  const SP = 'spawn('; // built from parts so the lint does not flag its own test text
  assert.deepEqual(lintHide(`exec${'FileSync'}('a', [], { windowsHide: true });`), []);
  assert.deepEqual(lintHide(`x
${SP}'a', ['b'], {
  stdio: 'ignore' });`, 'f'), ['f:2']);
  assert.deepEqual(lintHide(`${SP}'a'); // visible: GUI app`), []); assert.deepEqual(lintHide(`${SP}'a'); // visible:`), [':1']);
  { const bad = readdirSync(HERE).filter(f => f.endsWith('.ts')).flatMap(f => lintHide(readFileSync(join(HERE, f), 'utf8'), `tools/harness/${f}`));
    assert.deepEqual(bad, [], `child_process calls without windowsHide (add it, or a "// visible: <reason>" comment for GUI launches): ${bad.join(' ')}`); }
  assert.deepEqual(parseSpec('tools/harness/queues/a.json', '/r'), { cwd: '/r', queue: 'tools/harness/queues/a.json' });
  assert.deepEqual(parseSpec('/x/wt:tools/harness/queues/a.json', '/r'), { cwd: resolve('/x/wt'), queue: 'tools/harness/queues/a.json' });
  if (process.platform === 'win32') assert.deepEqual(parseSpec('C:\\x\\wt:tools/q/a.json', 'C:\\r'), { cwd: resolve('C:\\x\\wt'), queue: 'tools/q/a.json' });
  assert.deepEqual(parseSpec('C:\\r\\q\\a.json', 'C:\\r'), { cwd: 'C:\\r', queue: 'C:\\r\\q\\a.json' });
  assert.deepEqual(parseSpec('.claude/worktrees/w:q/a.json', '/r'), { cwd: resolve('/r', '.claude/worktrees/w'), queue: 'q/a.json' });
  assert.throws(() => parseSpec('/x/wt:q/a.txt', '/r'), /\.json/); assert.throws(() => parseSpec('nope', '/r'), /expected/);
  const st = (j: string, g: string, q: string) => `hold:        -\njob:         ${j}\ngame:        ${g}\nchains:      -\nqueues:      ${q}\nmain.lock:   -\n`;
  assert.equal(busyFrom(st('-', '-', '-')), '');
  assert.equal(busyFrom(st('x pid 5 alive', '-', 'a.json pid 9')), 'job x pid 5 alive; queues a.json pid 9');
  assert.equal(busyFrom(st('-', 'TS3W.exe 4', '-')), 'game TS3W.exe 4'); assert.match(busyFrom('garbage'), /no "job:" line/);
  const mkS = (stop: boolean): State => ({ name: 't', pid: process.pid, stopOnFail: stop, started: stamp(), queues: ['a', 'b', 'c'].map(n => ({ spec: n, cwd: '/r', queue: `${n}.json`, status: 'wait' as const })) });
  let pfBad = '';
  const mkD = (exits: number[], busyFor = 0) => { const ev: string[] = []; let b = busyFor, locked = false, saves = 0;
    const d: Deps = { pollMs: 0, sleep: async () => { ev.push('sleep'); }, log: m => ev.push(m), save: () => { saves++; }, idle: () => (b-- > 0 ? 'job x' : ''), lock: () => { assert.equal(locked, false); locked = true; return true; }, unlock: () => { locked = false; },
      runQueue: async (q, onPid) => { onPid(77); return exits.shift()!; } };
    d.preflight = q => (q.queue === pfBad ? 'atlas.log require /x/ matches no format' : '');
    return { d, ev, saves: () => saves, locked: () => locked }; };
  { const m = mkD([0, 3, 0], 2), r = await runChain(mkS(false), m.d);
    assert.deepEqual(r.queues.map(q => q.exit), [0, 3, 0], 'FAIL does not stop the chain'); assert.ok(r.ended && !r.child && !m.locked());
    assert.equal(m.ev.filter(e => e === 'sleep').length, 2, 'waited 2 polls while busy'); assert.ok(m.saves() >= 7); assert.deepEqual(summary(r)[3], 'left:     0'); }
  { const m = mkD([0, 3, 0]), r = await runChain(mkS(true), m.d);
    assert.deepEqual(r.queues.map(q => q.status), ['done', 'done', 'wait'], '--stop-on-fail stops after the failure'); assert.match(summary(r)[3], /^left:     1 c$/); assert.match(summary(r)[2], /^done:     2 a=0 b=3$/); }
  { pfBad = 'b.json'; const m = mkD([0, 0]), r = await runChain(mkS(false), m.d); pfBad = '';
    assert.deepEqual(r.queues.map(q => q.exit), [0, PREFLIGHT_EXIT, 0], 'preflight FAIL: queue skipped, chain goes on'); assert.ok(m.ev.some(e => /^FAIL-preflight b.json/.test(e)) && !m.locked()); }
  { pfBad = 'a.json'; const m = mkD([]), r = await runChain(mkS(true), m.d); pfBad = '';
    assert.deepEqual(r.queues.map(q => q.status), ['done', 'wait', 'wait'], 'preflight FAIL + --stop-on-fail stops'); }
  { const m = mkD([0, 0, 0]); let w = 2; m.d.afterBusy = n => (w-- > 0 ? n.join(' ') : ''); const s = mkS(false); s.after = ['p']; await runChain(s, m.d);
    assert.equal(m.ev.filter(e => e === 'sleep').length, 2, '--after waits until the named chain ends'); assert.match(m.ev[0], /waiting for chain\(s\) to end: p/); }
  { // state file + lock round trip in a temp queue dir
    const d = join(QUEUE_DIR, '..', `chain-selftest-${process.pid}`); mkdirSync(d, { recursive: true });
    try { const p = paths('t', d); writeState(p.state, mkS(false)); assert.equal(readState(p.state)!.queues.length, 3); assert.equal(readState(join(d, 'none.json')), null);
      mkdirSync(p.lock); writeFileSync(join(p.lock, 'pid'), String(process.pid)); assert.ok(existsSync(p.lock)); } finally { rmSync(d, { recursive: true, force: true }); } }
  { // guard: chain names (2026-12-04) and stop-all, fake process list
    const np = (pid: number, name: string, cmd = `node C:/r/tools/harness/chain.ts run ${name}`): Proc => ({ pid, ppid: 1, name: 'node.exe', cmd });
    const procs = [np(10, 'n1'), np(11, 'n1'), np(12, 'other'), { pid: 13, ppid: 1, name: 'node.exe', cmd: 'node tools/harness/chain.ts status n1' }, { pid: 14, ppid: 1, name: 'node.exe', cmd: 'node tools/harness/chain.ts run n10' }];
    assert.deepEqual(runProcs(procs, 'n1', 0).map(p => p.pid), [10, 11], 'only chain.ts run <exact name>');
    const st = (x: Partial<State>): State => ({ ...mkS(false), name: 'n1', pid: 10, ...x });
    const up = (pid: number) => [10, 11, 12].includes(pid);
    assert.deepEqual(armCheck('new', null, false, [], up), { kill: [] }, 'free name');
    assert.match(armCheck('n1', st({ ended: 'x' }), false, [], up).error!, /exists \(ended x\).*--replace/, 'ended chain: name refused');
    assert.match(armCheck('n1', st({ stopped: 'x' }), false, [], up).error!, /exists \(stopped x\)/);
    assert.match(armCheck('n1', st({}), false, runProcs(procs, 'n1', 0), up).error!, /running \(pid 10, 11\)/);
    assert.match(armCheck('n1', null, false, runProcs(procs, 'n1', 0), up).error!, /stray/, 'state file gone, process left');
    assert.deepEqual(armCheck('n1', st({ ended: 'x' }), true, [], up), { kill: [] }, '--replace of an ended chain: nothing to kill');
    assert.deepEqual(armCheck('n1', st({}), true, runProcs(procs, 'n1', 0), up).kill.sort(), [10, 11], '--replace kills the state pid and the duplicate');
    const busy = st({ child: 12, queues: [{ ...mkS(false).queues[0], status: 'run' }] });
    assert.match(armCheck('n1', busy, true, runProcs(procs, 'n1', 0), up).error!, /runs a queue now/, '--replace never takes over a running queue');
    assert.deepEqual(stopTargets(st({ child: 12 }), runProcs(procs, 'n1', 0)), [{ label: 'queue', pid: 12 }, { label: 'chain', pid: 10 }, { label: 'chain', pid: 11 }], 'stop: child, state pid, duplicate');
    assert.deepEqual(stopTargets(null, runProcs(procs, 'n1', 0)).map(t => t.pid), [10, 11]);
  }
  { // guard: arm-time preflight prints progress per queue, stops at the first FAIL
    const out: string[] = [], qs = mkS(false).queues; let t = 0;
    assert.equal(armPreflight(qs, () => [], m => out.push(m), () => (t += 61000)), null);
    assert.deepEqual(out, ['preflight a.json ...', 'preflight a.json: ok (61 s)', 'preflight b.json ...', 'preflight b.json: ok (61 s)', 'preflight c.json ...', 'preflight c.json: ok (61 s)']);
    out.length = 0; const r = armPreflight(qs, q => (q.queue === 'b.json' ? [{ job: 'j', level: 'FAIL', what: 'x' }] : []), m => out.push(m));
    assert.equal(r?.q.queue, 'b.json'); assert.equal(out.length, 3, 'no ok line for the failed queue, c never runs');
  }
  console.log('chain self-test ok');
} else if (cmd === 'run') { // internal: the detached process
  const name = rest[0], p = paths(name), s = readState(p.state);
  if (!s) { console.error(`no state ${p.state}`); process.exit(2); }
  s.pid = process.pid; writeState(p.state, s);
  await runChain(s, realDeps(name));
} else if (cmd === 'start') {
  const ai = rest.indexOf('--after'), after = ai >= 0 ? rest.splice(ai, 2)[1]?.split(',').filter(Boolean) ?? [] : [];
  if (ai >= 0 && !after.length) { console.error('--after needs <chain>[,<chain>]'); process.exit(2); }
  for (const a of after) if (!readState(paths(a).state)) { console.error(`--after: no chain "${a}" (${paths(a).state})`); process.exit(2); }
  const stopOnFail = rest.includes('--stop-on-fail'), noPreflight = rest.includes('--no-preflight'), replace = rest.includes('--replace'), [name, ...specs] = rest.filter(a => a !== '--stop-on-fail' && a !== '--no-preflight' && a !== '--replace');
  if (!name || !/^[\w.-]+$/.test(name) || !specs.length) { console.error('usage: node tools/harness/chain.ts start <name> [--stop-on-fail] [--replace] [--after <chain>[,<chain>]] <queue-spec>...'); process.exit(2); }
  const p = paths(name), old = readState(p.state);
  const gate = armCheck(name, old, replace, runProcs(realProcs(), name));
  if (gate.error) { console.error(gate.error); process.exit(2); }
  const queues: Q[] = specs.map(spec => { const { cwd, queue } = parseSpec(spec); const f = resolve(cwd, queue); if (!existsSync(f)) { console.error(`queue not found: ${f}`); process.exit(2); } return { spec, cwd, queue, status: 'wait' as const }; });
  // preflight.ts at arm time: a FAIL refuses to arm the chain (--no-preflight skips; the run still checks each queue before it starts)
  if (!noPreflight) {
    const bad = armPreflight(queues, q => preflight(resolve(q.cwd, q.queue), { cwd: q.cwd }), m => console.log(m));
    if (bad) { console.error(`refusing to arm ${name}: preflight FAIL in ${bad.q.queue}`); for (const l of preflightReport(bad.rows)) console.error(`  ${l}`); process.exit(2); }
  }
  for (const pid of gate.kill) console.log(`--replace: chain ${name} pid ${pid}: ${killPid(pid) ? 'stopped' : 'not running'}`);
  mkdirSync(QUEUE_DIR, { recursive: true });
  writeState(p.state, { name, pid: 0, stopOnFail, ...(after.length ? { after } : {}), started: stamp(), queues });
  const out = openSync(p.log, 'a');
  const c = spawn(process.execPath, [join(HERE, 'chain.ts'), 'run', name], { detached: true, stdio: ['ignore', out, out], cwd: ROOT, windowsHide: true });
  c.unref(); closeSync(out);
  const s = readState(p.state)!; s.pid = c.pid ?? 0; writeState(p.state, s);
  console.log(`chain ${name}: pid ${c.pid}, ${queues.length} queue(s), log ${p.log}`);
} else if (cmd === 'status') {
  const s = readState(paths(rest[0] ?? '').state); if (!s) { console.error(`no chain "${rest[0]}" (${paths(rest[0] ?? '').state})`); process.exit(2); }
  for (const l of summary(s)) console.log(l);
} else if (cmd === 'stop') {
  const p = paths(rest[0] ?? ''), s = readState(p.state), procs = runProcs(realProcs(), rest[0] ?? ''); if (!s && !procs.length) { console.error(`no chain "${rest[0]}"`); process.exit(2); }
  const did = stopTargets(s, procs).map(t => `${t.label} ${t.pid}: ${killPid(t.pid) ? 'killed' : 'not running'}`);
  if (!s) { console.log(did.join('; ') || 'nothing running'); process.exit(0); }
  s.stopped = stamp(); s.child = undefined; for (const q of s.queues) if (q.status === 'run') { q.status = 'done'; q.exit = 130; q.end = stamp(); }
  writeState(p.state, s); rmSync(p.lock, { recursive: true, force: true });
  console.log(did.join('; ') || 'nothing running'); console.log('a running game is not closed here: node tools/harness/track.ts stop --after-job is the clean stop');
} else { console.error('usage: node tools/harness/chain.ts start <name> [--stop-on-fail] [--replace] [--after <chain>[,<chain>]] <queue-spec>... | status <name> | stop <name> | --self-test'); process.exit(2); }
