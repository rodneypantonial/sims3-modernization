// Chain backlog + idle watchdog (docs/409; Rodney 2026-12-11): the game machine idled overnight twice (12-08, 12-10) because the
// next chain was written "don't start" or waited on a question. Fold/lane agents drop chain scripts into the backlog instead;
// a scheduled task ticks every 10 min and starts the head of the backlog when the machine is idle.
//   probe-out/queue/backlog/<NN>-<name>.sh   NN = priority (lowest first); optional sidecar <NN>-<name>.json:
//     { "after": "<chain name or END line>", "needs": ["<path relative to the main checkout>", ...] }
//     after, a name ([\w.-]+): met when <name>.out, chain-<name>.out/.json/.log exists in probe-out/queue (the chain ran; it is not
//       running, else the tick is busy); otherwise (or a line): met when a probe-out/queue *.out/*.markers/*.log changed in the
//       last 3 days contains it. needs: every path exists (a build output, a save).
//   node tools/harness/idle-idle-watchdog.ts tick        one pass (the scheduled task); never from inside a chain (TS3_CHAIN set: refused)
//   node tools/harness/idle-watchdog.ts status      backlog (ready / why not) and the last ticks
//   node tools/harness/idle-watchdog.ts install     Windows scheduled task "TS3 Idle Watchdog": tick every 10 min (schtasks, conhost --headless)
//   node tools/harness/idle-watchdog.ts uninstall   remove it
//   node tools/harness/idle-watchdog.ts --self-check
// tick: busy (chain, queue.ts, game, live job-running, live chain-run.lock, main.lock < 30 min, or a start < 3 min ago) -> nothing.
// Idle -> the first ready backlog item is moved to backlog/started/<UTC stamp>-<file> and started detached like `track.ts switch`
// (out: probe-out/queue/<name>.out, TS3_CHAIN=<name>). A running build (cl, link, csc, msbuild, dotnet build) defers the start,
// at most 30 min, then it starts anyway (logged). Idle > 20 min with nothing started: probe-out/queue/IDLE-ALERT.md (main reads
// and deletes it at session start). A lock dir (watchdog.lock, stale after 10 min or a dead pid) keeps ticks from overlapping.
// Log: probe-out/watchdog/<date>.log; state: probe-out/watchdog/state.json.
import { strict as assert } from 'node:assert';
import { execFileSync } from 'node:child_process';
import { appendFileSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { MAIN_ROOT, QUEUE_DIR } from './hold.ts';
import { classify, realProcs, startChain, type Proc } from './track.ts';

const MIN = 60000, BUILD_WAIT = 30 * MIN, IDLE_ALERT = 20 * MIN, JUST_STARTED = 3 * MIN, LOCK_STALE = 10 * MIN, MAIN_LOCK = 30 * MIN;
export const TASK = 'TS3 Idle Watchdog';
export type Env = { dir: string; logDir: string; root: string; procs: () => Proc[]; now: () => number; start: (script: string, out: string, name: string) => number | undefined; self?: number };
type State = { idleSince?: number; buildSince?: number; lastStart?: { at: number; script: string; pid?: number }; ticks?: string[] };
export type Item = { file: string; nn: number; name: string; after?: string; needs?: string[]; bad?: string };

const read = (f: string) => { try { return readFileSync(f, 'utf8').trim(); } catch { return null; } };
const iso = (t: number) => new Date(t).toISOString().slice(0, 19) + 'Z';

// what keeps the machine busy; empty = idle. Also used by .claude/hooks/night-ask-guard.ts.
export function busyReasons(dir: string, all: Proc[], now = Date.now(), self = process.pid): string[] {
  const c = classify(all, self), r: string[] = [];
  const job = read(join(dir, 'job-running'));
  if (job && c.alive(Number(job.split(' ')[1]))) r.push(`job ${job.split(' ')[0]}`);
  const crl = read(join(dir, 'chain-run.lock', 'pid'));
  if (crl && c.alive(Number(crl))) r.push(`chain-run.lock pid ${crl}`);
  try { if (now - statSync(join(dir, 'main.lock')).mtimeMs < MAIN_LOCK) r.push('main.lock'); } catch { /* none */ }
  for (const ch of c.chains) r.push(`chain ${ch.script}`);
  for (const q of c.queues) r.push(`queue.ts ${q.queue}`);
  for (const g of c.game) r.push(`game pid ${g.pid}`);
  return r;
}
export const buildsRunning = (all: Proc[]) => all.filter(p => /^(cl|link|csc|msbuild)\.exe$/i.test(p.name) || (/^dotnet(\.exe)?$/i.test(p.name) && /\s(build|msbuild|publish)\b/i.test(p.cmd)));

export function backlog(dir: string): Item[] {
  const b = join(dir, 'backlog');
  if (!existsSync(b)) return [];
  const items: Item[] = [];
  for (const f of readdirSync(b)) {
    const m = /^(\d+)-([\w.-]+)\.sh$/.exec(f);
    if (!m) continue;
    const it: Item = { file: f, nn: Number(m[1]), name: m[2] }, side = join(b, f.replace(/\.sh$/, '.json'));
    if (existsSync(side)) {
      try { const j = JSON.parse(readFileSync(side, 'utf8')); it.after = j.after || undefined; it.needs = Array.isArray(j.needs) ? j.needs : undefined; }
      catch (e) { it.bad = `bad sidecar: ${(e as Error).message}`; }
    }
    items.push(it);
  }
  return items.sort((a, b) => a.nn - b.nn || a.name.localeCompare(b.name));
}

// null = ready, else why not
export function notReady(dir: string, root: string, it: Item, now = Date.now()): string | null {
  if (it.bad) return it.bad;
  const miss = (it.needs ?? []).filter(p => !existsSync(join(root, p)));
  if (miss.length) return `needs missing: ${miss.join(', ')}`;
  const a = it.after;
  if (!a) return null;
  if (/^[\w.-]+$/.test(a)) {
    const n = a.replace(/\.(sh|ts)$/, '');
    if ([`${n}.out`, `chain-${n}.out`, `chain-${n}.json`, `chain-${n}.log`].some(f => existsSync(join(dir, f)))) return null;
  }
  for (const f of readdirSync(dir)) {
    if (!/\.(out|markers|log)$/.test(f)) continue;
    const p = join(dir, f);
    try { if (now - statSync(p).mtimeMs < 3 * 24 * 60 * MIN && readFileSync(p, 'utf8').includes(a)) return null; } catch { /* gone */ }
  }
  return `after "${a}" not seen yet`;
}

function lock(e: Env): boolean {
  const l = join(e.dir, 'watchdog.lock');
  try { mkdirSync(l); } catch {
    const pid = Number(read(join(l, 'pid'))), age = (() => { try { return Date.now() - statSync(l).mtimeMs; } catch { return 0; } })();
    let alive = false; try { process.kill(pid, 0); alive = true; } catch { /* dead */ }
    if (alive && age < LOCK_STALE) return false;
    rmSync(l, { recursive: true, force: true });
    try { mkdirSync(l); } catch { return false; }
  }
  writeFileSync(join(l, 'pid'), String(process.pid));
  return true;
}

export function tick(e: Env): string {
  if (!lock(e)) return 'locked: another tick runs';
  try {
    mkdirSync(e.logDir, { recursive: true });
    const sf = join(e.logDir, 'state.json'), now = e.now();
    let st: State = {}; try { st = JSON.parse(readFileSync(sf, 'utf8')); } catch { /* fresh */ }
    const all = e.procs(), busy = busyReasons(e.dir, all, now, e.self);
    if (st.lastStart && now - st.lastStart.at < JUST_STARTED) busy.push(`just started ${st.lastStart.script}`);
    let res: string;
    if (busy.length) { st.idleSince = st.buildSince = undefined; res = `busy: ${busy.join(', ')}`; }
    else {
      const items = backlog(e.dir), why = items.map(it => ({ it, no: notReady(e.dir, e.root, it, now) })), ready = why.find(w => !w.no)?.it;
      if (!ready) {
        st.idleSince ??= now;
        res = items.length ? `idle, nothing ready: ${why.map(w => `${w.it.file} (${w.no})`).join('; ')}` : 'idle, backlog empty';
        if (now - st.idleSince >= IDLE_ALERT) {
          const min = Math.round((now - st.idleSince) / MIN);
          writeFileSync(join(e.dir, 'IDLE-ALERT.md'), `# IDLE ALERT\n\nGame machine idle ${min} min since ${iso(st.idleSince)} (last tick ${iso(now)}): ${res}.\n\nQueue the next chain into probe-out/queue/backlog/<NN>-<name>.sh (docs/409), then delete this file.\n`);
          res += `; IDLE-ALERT (${min} min idle)`;
        }
      } else {
        const builds = buildsRunning(all);
        if (builds.length) st.buildSince ??= now;
        if (builds.length && now - st.buildSince! < BUILD_WAIT) res = `deferred ${ready.file}: build running (${[...new Set(builds.map(b => b.name))].join(', ')}) since ${iso(st.buildSince!)}`;
        else {
          const sdir = join(e.dir, 'backlog', 'started'), stamp = iso(now).replace(/[-:]/g, ''), moved = join(sdir, `${stamp}-${ready.file}`);
          mkdirSync(sdir, { recursive: true });
          renameSync(join(e.dir, 'backlog', ready.file), moved);
          const side = join(e.dir, 'backlog', ready.file.replace(/\.sh$/, '.json'));
          if (existsSync(side)) renameSync(side, moved.replace(/\.sh$/, '.json'));
          const out = join(e.dir, `${ready.name}.out`), pid = e.start(moved, out, ready.name);
          st.lastStart = { at: now, script: ready.file, pid };
          st.idleSince = st.buildSince = undefined;
          res = `started ${ready.file} pid ${pid} out ${out}${builds.length ? ' (build still running after 30 min: started anyway)' : ''}`;
        }
      }
    }
    st.ticks = [...(st.ticks ?? []), `${iso(now)} ${res}`].slice(-20);
    writeFileSync(sf, JSON.stringify(st, null, 1));
    appendFileSync(join(e.logDir, `${iso(now).slice(0, 10)}.log`), `${iso(now)} ${res}\n`);
    return res;
  } finally { rmSync(join(e.dir, 'watchdog.lock'), { recursive: true, force: true }); }
}

function status(e: Env) {
  const items = backlog(e.dir);
  console.log(`backlog (${join(e.dir, 'backlog')}): ${items.length ? '' : 'empty'}`);
  for (const it of items) console.log(`  ${it.file}: ${notReady(e.dir, e.root, it) ?? 'ready'}`);
  let st: State = {}; try { st = JSON.parse(readFileSync(join(e.logDir, 'state.json'), 'utf8')); } catch { /* none */ }
  console.log(`last ticks:${st.ticks?.length ? '' : ' none'}`);
  for (const t of (st.ticks ?? []).slice(-5)) console.log(`  ${t}`);
  if (existsSync(join(e.dir, 'IDLE-ALERT.md'))) console.log(`IDLE-ALERT.md present: ${join(e.dir, 'IDLE-ALERT.md')}`);
}

// schtasks /TR: conhost --headless so no console window pops up every 10 min; always the MAIN checkout's script (a worktree is deletable)
export const taskArgs = (node: string, script: string, windir = 'C:\\Windows') =>
  ['/Create', '/TN', TASK, '/SC', 'MINUTE', '/MO', '10', '/F', '/TR', `"${windir}\\System32\\conhost.exe" --headless "${node}" --no-warnings "${script}" tick`];

function selfCheck() {
  const d = mkdtempSync(join(tmpdir(), 'watchdog-')), q = join(d, 'queue'), root = join(d, 'root');
  try {
    mkdirSync(join(q, 'backlog'), { recursive: true }); mkdirSync(root);
    let now = Date.parse('2026-12-11T15:00:00Z'), ps: Proc[] = [];
    const started: string[] = [];
    const e: Env = { dir: q, logDir: join(d, 'wd'), root, procs: () => ps, now: () => now, self: 0, start: (s, _o, n) => { started.push(n); assert.ok(existsSync(s), 'starts the moved script'); return 4242; } };
    const drop = (f: string, side?: object) => { writeFileSync(join(q, 'backlog', f), 'echo hi\n'); if (side) writeFileSync(join(q, 'backlog', f.replace(/\.sh$/, '.json')), JSON.stringify(side)); };
    // empty backlog: no alert before 20 min, alert after
    assert.match(tick(e), /idle, backlog empty$/);
    now += 21 * MIN; assert.match(tick(e), /IDLE-ALERT \(21 min/); assert.ok(existsSync(join(q, 'IDLE-ALERT.md')));
    rmSync(join(q, 'IDLE-ALERT.md'));
    // busy: a chain runs -> nothing starts
    drop('20-b.sh'); drop('10-a.sh');
    ps = [{ pid: 10, ppid: 1, name: 'bash.exe', cmd: 'bash probe-out/queue/chain-x.sh' }];
    assert.match(tick(e), /^busy: chain chain-x\.sh/); assert.deepEqual(started, []);
    ps = [{ pid: 11, ppid: 1, name: 'TS3W.exe', cmd: 'TS3W.exe' }]; assert.match(tick(e), /^busy: game/);
    ps = [{ pid: 12, ppid: 1, name: 'node.exe', cmd: 'node tools/harness/queue.ts --queue q1.json' }]; assert.match(tick(e), /^busy: queue\.ts/);
    ps = [{ pid: 13, ppid: 1, name: 'node.exe', cmd: 'node x' }];
    writeFileSync(join(q, 'job-running'), 'job1 13'); assert.match(tick(e), /^busy: job job1/);
    writeFileSync(join(q, 'job-running'), 'job1 99'); // dead pid: stale marker is not busy
    // idle + build running: deferred until 30 min, then started anyway
    ps = [{ pid: 20, ppid: 1, name: 'cl.exe', cmd: 'cl /c x.cpp' }];
    assert.match(tick(e), /^deferred 10-a\.sh: build running \(cl\.exe\)/);
    now += 29 * MIN; assert.match(tick(e), /^deferred/);
    now += 2 * MIN; assert.match(tick(e), /^started 10-a\.sh pid 4242 .*started anyway/); assert.deepEqual(started, ['a']);
    assert.ok(!existsSync(join(q, 'backlog', '10-a.sh')) && readdirSync(join(q, 'backlog', 'started')).some(f => /^\d{8}T\d{6}Z-10-a\.sh$/.test(f)), 'moved to started/');
    // never two at once: right after a start the next tick is busy, even before the chain shows in the process list
    ps = []; now += MIN; assert.match(tick(e), /^busy: just started 10-a\.sh/); assert.deepEqual(started, ['a']);
    // lock held by a live process: the tick does nothing
    mkdirSync(join(q, 'watchdog.lock')); writeFileSync(join(q, 'watchdog.lock', 'pid'), String(process.pid));
    now += 5 * MIN; assert.equal(tick(e), 'locked: another tick runs'); assert.ok(existsSync(join(q, 'watchdog.lock')), 'a held lock stays');
    rmSync(join(q, 'watchdog.lock'), { recursive: true });
    // unmet after: nothing starts; met by name (.out exists) or by an END line in a .out
    writeFileSync(join(q, 'backlog', '20-b.json'), JSON.stringify({ after: 'night1' }));
    assert.match(tick(e), /^idle, nothing ready: 20-b\.sh \(after "night1" not seen yet\)/); assert.deepEqual(started, ['a']);
    writeFileSync(join(q, 'chain-night1.out'), 'x\n'); assert.match(tick(e), /^started 20-b\.sh/);
    drop('30-c.sh', { after: 'END chain-zz done' }); now += 5 * MIN;
    assert.match(tick(e), /not seen yet/);
    writeFileSync(join(q, 'chain-zz.out'), 'queue: a PASS\nEND chain-zz done 2026-12-11\n'); assert.match(tick(e), /^started 30-c\.sh/);
    // needs: a missing file blocks; NN order wins over name order
    drop('05-z.sh', { needs: ['build/x.dll'] }); drop('07-y.sh'); now += 5 * MIN;
    assert.match(tick(e), /^started 07-y\.sh/);
    now += 5 * MIN; assert.match(tick(e), /05-z\.sh \(needs missing: build\/x\.dll\)/);
    // bad sidecar is reported, not started
    drop('01-bad.sh'); writeFileSync(join(q, 'backlog', '01-bad.json'), '{oops'); assert.match(tick(e), /01-bad\.sh \(bad sidecar/);
    // chain-run.lock with a live pid and a fresh main.lock count as busy; dotnet build counts as a build
    mkdirSync(join(q, 'chain-run.lock')); writeFileSync(join(q, 'chain-run.lock', 'pid'), '13'); ps = [{ pid: 13, ppid: 1, name: 'node.exe', cmd: 'node chain.ts run n' }];
    assert.match(busyReasons(q, ps, now, 0).join(), /chain-run\.lock pid 13/);
    writeFileSync(join(q, 'main.lock'), ''); assert.ok(busyReasons(q, [], Date.now(), 0).includes('main.lock'));
    assert.equal(buildsRunning([{ pid: 1, ppid: 0, name: 'dotnet.exe', cmd: 'dotnet build x.csproj' }, { pid: 2, ppid: 0, name: 'dotnet.exe', cmd: 'dotnet x.dll' }]).length, 1);
    assert.ok(readFileSync(join(e.logDir, '2026-12-11.log'), 'utf8').includes('started 10-a.sh'), 'logged');
    const ta = taskArgs('C:\\node\\node.exe', 'C:\\r\\tools\\harness\\watchdog.ts');
    assert.ok(ta.at(-1)!.length < 261 && /conhost\.exe" --headless "C:\\node\\node\.exe" --no-warnings ".*watchdog\.ts" tick$/.test(ta.at(-1)!), 'schtasks /TR');
    console.log('watchdog self-check ok');
  } finally { rmSync(d, { recursive: true, force: true }); }
}

if (import.meta.main) {
  const cmd = process.argv[2];
  const e: Env = { dir: QUEUE_DIR, logDir: join(MAIN_ROOT, 'probe-out', 'watchdog'), root: MAIN_ROOT, procs: realProcs, now: Date.now,
    start: (s, out, name) => { const c = startChain(s, out, MAIN_ROOT, name); c.unref(); return c.pid; } };
  if (cmd === '--self-check') selfCheck();
  else if (cmd === 'tick') {
    // a tick inside a chain would not see that chain (classify skips ancestors) and could start a second one
    if (process.env.TS3_CHAIN) { console.log(`watchdog: refused inside chain ${process.env.TS3_CHAIN}`); process.exit(1); }
    console.log(`watchdog: ${tick(e)}`);
  } else if (cmd === 'status') status(e);
  else if (cmd === 'install' || cmd === 'uninstall') {
    if (process.platform !== 'win32') { console.log('watchdog: scheduled task is Windows-only; on Linux/macOS run `tick` from cron every 10 min'); process.exit(1); }
    const args = cmd === 'install' ? taskArgs(process.execPath, join(MAIN_ROOT, 'tools', 'harness', 'watchdog.ts'), process.env.WINDIR) : ['/Delete', '/TN', TASK, '/F'];
    execFileSync('schtasks.exe', args, { windowsHide: true, stdio: 'inherit', timeout: 30000 });
    console.log(`watchdog: ${cmd === 'install' ? `"${TASK}" ticks every 10 min` : `"${TASK}" removed`}`);
  } else { console.error('usage: node tools/harness/idle-idle-watchdog.ts tick | status | install | uninstall | --self-check'); process.exit(2); }
}
