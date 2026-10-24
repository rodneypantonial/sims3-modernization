// What runs now and what is left, without reading logs by hand. Read-only.
//   node tools/harness/status.ts                                  newest queue run (newest job log under probe-out/queue)
//   node tools/harness/status.ts --queue <name> [--date YYYY-MM-DD] that queue's newest (or given) run
//   node tools/harness/status.ts --chain probe-out/queue/<chain>.log  every queue the chain started ('== <stage>' lines and the
//                                                                  queue lines after them) plus the queues its .sh/.ps1 still runs
//   [--root <dir>]...  also search <dir>/probe-out/queue (a worktree's runs); default root = TS3_REPO or this checkout
//   node tools/harness/status.ts --self-check
// Per queue: finished jobs with PASS / FAIL / VOID (run-verdict.ts classify; queue rows only, no profile files), the running job
// with its start and expected end (profile minutes, per repro window, + the overhead measured on this run's finished profile jobs,
// default 1.7 min; other jobs: timeoutMin, default 60), its machine-load verdict (machine-load.ts summarize on its -machine.jsonl),
// jobs left, and 'done ~HH:MM PHT' (PHT = UTC+8; harness logs are UTC). A queue whose job log and machine file have not changed for
// 5 min counts as not running (no ETA). Job list from tools/harness/queues/<name>.json; a queue file kept elsewhere shows only
// what ran.
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, join, resolve } from 'node:path';
import { summarize } from './machine-load.ts';
import { classify, jsonlRows } from './run-verdict.ts';

const ROOT = process.env.TS3_REPO ?? join(import.meta.dirname, '..', '..');
const DEFS = join(import.meta.dirname, 'queues');
const OVERHEAD_MIN = 1.7, STALE_MS = 5 * 60000;
const RUN_LOG = /^(.+)-(\d{4}-\d\d-\d\d)-(.+)\.log$/;

export const pht = (ms: number) => new Date(ms + 8 * 3600000).toISOString().slice(11, 16);
const mtime = (f: string) => existsSync(f) ? statSync(f).mtimeMs : 0;
type Def = { id: string; timeoutMin?: number; run?: { profile?: { minutes?: number; repros?: (string | { id: string; minutes?: number })[] } } };
const defJobs = (name: string, defs: string): Def[] | null => { const f = join(defs, `${name}.json`); if (!existsSync(f)) return null; const q = JSON.parse(readFileSync(f, 'utf8')); return q.jobs ?? q; };
const profMin = (j: Def) => { const p = j.run?.profile; if (!p?.minutes) return null; return p.repros?.length ? p.repros.reduce((s, r) => s + ((typeof r === 'object' && r.minutes) || p.minutes!), 0) : p.minutes; };
export const estMin = (j: Def, overhead: number) => { const p = profMin(j); return p !== null ? p + overhead : j.timeoutMin ?? 60; };

export type JobState = { id: string; state: 'PASS' | 'FAIL' | 'VOID' | 'running' | 'stopped' | 'left'; start?: number; end?: number; min?: number; why?: string; machine?: string };
export type QStatus = { name: string; date: string; dir: string; jobs: JobState[]; alive: boolean; last: number; eta: number | null; overhead: number };

// one run of a queue: <dir>/<name>-<date>.jsonl rows + <name>-<date>-<job>.log files
export function queueStatus(name: string, date: string, dir: string, now = Date.now(), defs = DEFS): QStatus {
  const pre = `${name}-${date}-`, rows = jsonlRows(join(dir, `${name}-${date}.jsonl`));
  const logged = readdirSync(dir).filter(f => f.startsWith(pre) && f.endsWith('.log') && !/-(probe|ts3native)\.log$/.test(f)).map(f => f.slice(pre.length, -4));
  const def = defJobs(name, defs), ids = def ? def.map(j => j.id) : [...new Set([...rows.map(r => r.job), ...logged])];
  const byId = new Map(def?.map(j => [j.id, j] as const) ?? []);
  // overhead measured on this run: queue minutes minus profile minutes of finished plain profile jobs
  const ov = rows.flatMap(r => { const j = byId.get(r.job), p = j && !j.run?.profile?.repros ? profMin(j) : null; return p !== null && typeof r.minutes === 'number' && r.minutes >= p ? [r.minutes - p] : []; });
  const overhead = ov.length ? ov.reduce((a, b) => a + b, 0) / ov.length : OVERHEAD_MIN;
  const machineOf = (id: string) => readdirSync(dir).filter(f => f.startsWith(`${pre}${id}-`) && /-\d{4}-machine\.jsonl$/.test(f) && f.slice(pre.length + id.length + 1).match(/^\d{4}-machine/)).sort().at(-1);
  let last = 0;
  const jobs: JobState[] = ids.map(id => {
    const row = rows.filter(r => r.job === id).at(-1), log = join(dir, `${pre}${id}.log`), mf = machineOf(id);
    last = Math.max(last, mtime(log), mf ? mtime(join(dir, mf)) : 0);
    if (row) { const v = classify(row); return { id, state: v.v, start: Date.parse(row.time), end: row.end ? Date.parse(row.end) : undefined, min: row.minutes, why: v.why }; }
    if (!logged.includes(id)) return { id, state: 'left' };
    const iso = /\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(\.\d+)?Z/.exec(readFileSync(log, 'utf8'))?.[0];
    const start = iso ? Date.parse(iso) : statSync(log).birthtimeMs, j = byId.get(id);
    const s = mf ? summarize(join(dir, mf)) : null;
    return { id, state: 'running', start, end: j ? start + estMin(j, overhead) * 60000 : undefined, machine: s ? `${s.ok ? 'ok' : 'NOT comparable'}; ${s.short}` : 'no machine samples yet' };
  });
  const alive = now - last < STALE_MS && jobs.some(j => j.state === 'running');
  for (const j of jobs) if (j.state === 'running' && !alive) j.state = 'stopped';
  let eta: number | null = null;
  if (alive) {
    eta = Math.max(now, ...jobs.filter(j => j.state === 'running').map(j => j.end ?? now));
    for (const j of jobs) if (j.state === 'left') { const d = byId.get(j.id); j.start = eta; eta += (d ? estMin(d, overhead) : 60) * 60000; j.end = eta; }
  }
  return { name, date, dir, jobs, alive, last, eta, overhead };
}

const cell = (s = '') => s.replace(/\|/g, '\\|').replace(/\n/g, ' ').slice(0, 160);
export function render(q: QStatus): string {
  const n = (s: string) => q.jobs.filter(j => j.state === s).length;
  const out = [`### ${q.name} ${q.date}: ${n('PASS')} PASS, ${n('FAIL')} FAIL, ${n('VOID')} VOID, ${n('running')} running, ${n('left')} left${n('stopped') ? `, ${n('stopped')} stopped` : ''} (overhead ${q.overhead.toFixed(1)} min/job)`, '',
    '| Job | State | Start PHT | End PHT | min | Reason / machine |', '|---|---|---|---|---|---|'];
  for (const j of q.jobs) {
    const end = j.end === undefined ? '' : j.state === 'PASS' || j.state === 'FAIL' || j.state === 'VOID' ? pht(j.end) : `~${pht(j.end)}`;
    out.push(`| ${j.id} | ${j.state === 'PASS' || j.state === 'left' ? j.state : `**${j.state}**`} | ${j.start ? pht(j.start) : ''} | ${end} | ${j.min ?? ''} | ${cell(j.machine ?? j.why)} |`);
  }
  out.push('', q.alive ? `done ~${pht(q.eta!)} PHT` : `not running (last activity ${q.last ? `${pht(q.last)} PHT` : 'none'})`);
  return out.join('\n');
}

// queue + date of a per-job log path, when <name> is a known queue (job ids hold dashes too)
export function runOfLog(file: string, defs = DEFS): { name: string; date: string } | null {
  const m = RUN_LOG.exec(basename(file));
  return m && existsSync(join(defs, `${m[1]}.json`)) ? { name: m[1], date: m[2] } : null;
}
const qDirs = (roots: string[]) => roots.map(r => join(r, 'probe-out', 'queue')).filter(existsSync);
function newestRun(dirs: string[], name?: string, date?: string): { name: string; date: string; dir: string } | null {
  let best: { name: string; date: string; dir: string; t: number } | null = null;
  for (const dir of dirs) for (const f of readdirSync(dir)) {
    const r = /^(.+)-(\d{4}-\d\d-\d\d)\.jsonl$/.exec(f) ? { name: f.slice(0, -17), date: f.slice(-16, -6) } : runOfLog(f);
    if (!r || (name && r.name !== name) || (date && r.date !== date)) continue;
    const t = mtime(join(dir, f)); if (!best || t > best.t) best = { ...r, dir, t };
  }
  return best;
}

// chain log: '== <stage>' lines, queue lines 'queue: == <job> (n/N)...; log <path>' (which queue run) and 'queue: results:' (done);
// the chain's own .sh/.ps1 beside the log names the queue files still to run
export function chainRuns(text: string, script: string | null, defs = DEFS) {
  const stages: { label: string; runs: { name: string; date: string }[] }[] = [];
  let open = false; // inside a queue run its jobs print '== ' lines of their own (save matrix cases): not chain stages
  for (const l of text.split(/\r?\n/)) {
    const s = /^\d\d:\d\d:\d\d == (.+)$/.exec(l), q = /queue: == .*; log (.+\.log)\s*$/.exec(l);
    if (/queue: results: |another queue is running/.test(l)) open = false;
    if (q) open = true;
    if (s && !open) stages.push({ label: s[1], runs: [] });
    else if (q && stages.length) { const r = runOfLog(q[1].replace(/\\/g, '/'), defs); if (r && !stages.at(-1)!.runs.some(x => x.name === r.name)) stages.at(-1)!.runs.push(r); }
  }
  // a stage named after a queue file that has not logged a job yet (and was not run by an earlier stage): that queue, newest run
  const seen = new Set<string>();
  for (const st of stages) { if (!st.runs.length && !seen.has(st.label) && existsSync(join(defs, `${st.label}.json`))) st.runs.push({ name: st.label, date: '' }); st.runs.forEach(r => seen.add(r.name)); }
  const pending = script ? [...script.matchAll(/queues[\\/]([\w.-]+)\.json/g)].map(m => m[1]).filter(n => !seen.has(n) && (seen.add(n), true)) : [];
  return { stages, pending };
}

function selfCheck() {
  const tmp = mkdtempSync(join(tmpdir(), 'ts3-status-')), dir = join(tmp, 'q'), defs = join(tmp, 'defs');
  try {
    mkdirSync(dir); mkdirSync(defs);
    writeFileSync(join(defs, 'demo-q.json'), JSON.stringify({ jobs: [
      { id: 'bp-a', run: { profile: { minutes: 10 } } }, { id: 'ip-b', run: { profile: { minutes: 10, repros: ['r1', { id: 'r2', minutes: 5 }] } } },
      { id: 'sv-c', run: { matrix: {} }, timeoutMin: 30 }, { id: 'sv-d', run: { profile: { minutes: 45 } } }] }));
    const t0 = Date.parse('2026-10-24T04:00:00Z');
    writeFileSync(join(dir, 'demo-q-2026-10-24.jsonl'), JSON.stringify({ time: '2026-10-24T04:00:00.000Z', job: 'bp-a', pass: true, exitCode: 0, verdict: ['PASS: profile 10 min'], end: '2026-10-24T04:12:00.000Z', minutes: 12 }) + '\n');
    writeFileSync(join(dir, 'demo-q-2026-10-24-ip-b.log'), '\n2026-10-24T04:12:30.000Z $ node cycle.ts\n');
    writeFileSync(join(dir, 'demo-q-2026-10-24-ip-b-1212-machine.jsonl'), JSON.stringify({ t: t0, other: 2, ts3w: 11, perf: 180, top: ['x 1'], og: 1, oo: 9 }) + '\n');
    const now = mtime(join(dir, 'demo-q-2026-10-24-ip-b.log')) + 1000, q = queueStatus('demo-q', '2026-10-24', dir, now, defs);
    assert.equal(q.overhead, 2);
    assert.deepEqual(q.jobs.map(j => j.state), ['PASS', 'running', 'left', 'left']);
    assert.equal(q.jobs[1].end, Date.parse('2026-10-24T04:12:30Z') + (10 + 5 + 2) * 60000); // r1 10 + r2 5 + overhead 2
    assert.match(q.jobs[1].machine!, /^ok; noise: low/);
    assert.equal(q.eta, Math.max(now, q.jobs[1].end!) + (30 + 47) * 60000);
    assert.match(render(q), /done ~\d\d:\d\d PHT$/);
    assert.equal(queueStatus('demo-q', '2026-10-24', dir, now + STALE_MS + 1, defs).jobs[1].state, 'stopped');
    assert.deepEqual(runOfLog('C:/x/probe-out/queue/demo-q-2026-10-24-ip-b.log', defs), { name: 'demo-q', date: '2026-10-24' });
    const c = chainRuns('16:45:10 == stage one\n04:12:30 queue: == ip-b (2/4): note; log C:\\x\\demo-q-2026-10-24-ip-b.log\n04:13:00 == overwrite: a job line\n04:40:00 queue: results: x.jsonl\n16:50:00 == demo-q\n', 'node queue.ts tools/harness/queues/demo-q.json\nnode queue.ts tools/harness/queues/other.json\n', defs);
    assert.deepEqual(c.stages.map(s => s.runs.map(r => r.name)), [['demo-q'], []]); // stage 2 names demo-q, already run by stage 1
    assert.deepEqual(c.pending, ['other']);
    assert.equal(pht(Date.parse('2026-10-24T05:52:53Z')), '13:52');
    console.log('status self-check ok');
  } finally { rmSync(tmp, { recursive: true, force: true }); }
}

if (import.meta.main) {
  const args = process.argv.slice(2), opt = (k: string) => { const i = args.indexOf(k); return i < 0 ? undefined : args.splice(i, 2)[1]; };
  if (args.includes('--self-check')) { selfCheck(); process.exit(0); }
  const roots = [ROOT]; for (let r; (r = opt('--root')); ) roots.push(resolve(r));
  const dirs = qDirs(roots), chain = opt('--chain'), name = opt('--queue'), date = opt('--date');
  // a queue run's dir: the first root that has its files
  const dirOf = (n: string, d: string) => dirs.find(x => existsSync(join(x, `${n}-${d}.jsonl`)) || readdirSync(x).some(f => f.startsWith(`${n}-${d}-`))) ?? null;
  const blocks: string[] = []; let eta: number | null = null;
  if (chain) {
    const text = readFileSync(chain, 'utf8'), sf = ['.sh', '.ps1'].map(e => chain.replace(/\.log$/, e)).find(existsSync) ?? null;
    const { stages, pending } = chainRuns(text, sf ? readFileSync(sf, 'utf8') : null);
    let anyAlive = false;
    for (const st of stages) {
      if (!st.runs.length) { blocks.push(`### stage "${st.label}": no queue run started`); continue; }
      for (const r of st.runs) {
        const run = r.date ? (() => { const d = dirOf(r.name, r.date); return d ? { ...r, dir: d } : null; })() : newestRun(dirs, r.name);
        if (!run) { blocks.push(`### stage "${st.label}": ${r.name} has no files yet`); continue; }
        const q = queueStatus(run.name, run.date, run.dir); blocks.push(`stage "${st.label}"\n${render(q)}`);
        if (q.alive) { anyAlive = true; eta = q.eta; }
      }
    }
    if (pending.length) {
      let t = eta ?? Date.now();
      const rows = pending.map(n => { const js = defJobs(n, DEFS) ?? []; const m = js.reduce((s, j) => s + estMin(j, OVERHEAD_MIN), 0); t += m * 60000; return `| ${n} | ${js.length} | ${m.toFixed(0)} | ~${pht(t)} |`; });
      blocks.push(`### still to run (${basename(sf!)})\n\n| Queue | jobs | est min | done PHT |\n|---|---|---|---|\n${rows.join('\n')}`);
      if (anyAlive || eta === null) eta = t;
    }
    blocks.push(anyAlive || pending.length ? `chain done ~${pht(eta!)} PHT${anyAlive ? '' : ' (no queue running now: from now)'}` : 'chain: no queue running, nothing left in its script');
  } else {
    const run = name && date ? (() => { const d = dirOf(name, date); return d ? { name, date, dir: d } : null; })() : newestRun(dirs, name, date);
    if (!run) { console.log(`no queue run found${name ? ` for ${name}` : ''} under ${dirs.join(', ')} (set TS3_REPO from a worktree)`); process.exit(1); }
    blocks.push(render(queueStatus(run.name, run.date, run.dir)));
  }
  console.log(blocks.join('\n\n'));
}
