// One-screen verdict of a finished queue (or chain) by our rules, so no agent has to read results to learn "passed" (AGENTS.md
// "Token discipline" (2)/(4)). READ-ONLY and SUGGESTIONS ONLY: the only output is stdout; it never edits an ini, a queue, builds.json
// or verified-switches and never merges (the self-test asserts the script has no write call outside the self-test).
//   node tools/harness/verdict.ts <results.md | queue name | chain name> [--json]
//   node tools/harness/verdict.ts --self-test      (also runs the golden set, tools/harness/fixtures/verdict/*.json)
// Per job (last row of the queue jsonl, probe-out/queue/<queue>-<date>.jsonl):
//   PASS      queue.ts verdict PASS, and the proof fired
//   FAIL      verdict FAIL, crash, timeout, new script errors (classify() of run-verdict.ts)
//   HOLLOW    nothing proven: a "hollow" verdict line; every work counter of a switch family the job names stayed 0 (fixActivity of the
//             row, or the `mark ... fixes:` lines of the job log for `--fixes-report fam`); a repro line "rule not met" / "0 events";
//             proof counters of fixesRequire / nativeRequire at 0; a single-repro job without its "repro events fired" line.
//             A family named by the job is a counter prefix before "_" (error / fail / refused counters do not count as work).
//   VOID      cancelled, noisy machine, refused or errored before the game ran, job has no row
//   MISMATCH  a mismatch counter (...mismatch, dfMisA, autshadow_a1..a3) or verdict line above 0: a shadow compare found a difference
// Suggestion: PASS -> "suggest ON", FAIL / MISMATCH -> "suggest OFF", HOLLOW / VOID -> "RERUN"; a measuring job (id has "profile", no
// switch under test) gets none. Several switches in one job are judged one by one (verdict lines "PASS: <switch>-check: ..." and counter
// families). `needs agent: yes` for FAIL, MISMATCH, HOLLOW, VOID with errors and anything unclear; no only for PASS and plain VOID.
// A chain name reads probe-out/queue/chain-<name>.json (a list of queue names, or { queues: [...] }; chain.ts writes it).
// Inputs are searched in TS3_REPO, this checkout, the main checkout and the other worktrees (results stay in the worktree that ran).
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { basename, dirname, join, resolve } from 'node:path';
import { classify, jsonlRows } from './run-verdict.ts';

const HERE = join(import.meta.dirname, '..', '..');
const mainRoot = (() => { try { return dirname(execFileSync('git', ['rev-parse', '--path-format=absolute', '--git-common-dir'], { cwd: HERE, encoding: 'utf8', timeout: 15000 }).trim()); } catch { return HERE; } })();
const worktreeRoots = () => { const d = join(mainRoot, '.claude', 'worktrees'); return existsSync(d) ? readdirSync(d).map(x => join(d, x)).filter(x => existsSync(join(x, 'probe-out', 'queue'))) : []; };
const baseRoots = () => [...new Set([process.env.TS3_REPO, HERE, mainRoot, ...worktreeRoots()].filter((x): x is string => !!x).map(x => resolve(x)))];

export type Kind = 'PASS' | 'FAIL' | 'HOLLOW' | 'VOID' | 'MISMATCH';
export type SwitchV = { sw: string; kind: Kind; why: string };
export type JobVerdict = { queue: string; job: string; kind: Kind; suggest: string; switch: string; why: string; unclear?: boolean; voidErr?: boolean; measuring?: boolean; switches: SwitchV[] };
export const SUGGEST: Record<Kind, string> = { PASS: 'suggest ON', FAIL: 'suggest OFF', MISMATCH: 'suggest OFF', HOLLOW: 'RERUN', VOID: 'RERUN' };
const RANK: Kind[] = ['MISMATCH', 'FAIL', 'HOLLOW', 'VOID', 'PASS'];

// counters (name -> delta) of a row: /native deltas plus ts3fixes activity (after - before, as fixes:<name>)
export function deltas(row: any): Record<string, number> {
  const out: Record<string, number> = {};
  for (const [k, v] of Object.entries(row?.counters?.delta ?? {})) if (typeof v === 'number') out[k] = v;
  for (const [k, v] of Object.entries(row?.fixActivity?.counters ?? {})) { const c = v as any; if (typeof c?.after === 'number' && typeof c?.before === 'number') out[`fixes:${k}`] = c.after - c.before; }
  return out;
}
// "name>=1,name<5000" -> names with a lower bound (a counter that must move)
export const proofNames = (rule: unknown): string[] =>
  typeof rule !== 'string' ? [] : rule.split(',').map(s => /^\s*([\w.]+)\s*(>=|>|=>)\s*(-?\d+)/.exec(s)).filter((m): m is RegExpExecArray => !!m && Number(m[3]) >= (m[2] === '>' ? 0 : 1)).map(m => m[1]);
const MIS_KEY = /mismatch|Mis(?!s)[A-Z0-9_]|^(?:fixes:)?autshadow_a[123]$/;
// a verdict line that talks about mismatches, unless it says there are none ("0 mismatches", "mismatches 0", "no mismatch")
const MIS_LINE = /mismatch\w*[^\n]{0,30}?(?<![A-Za-z0-9])[1-9]\d*|(?<![A-Za-z0-9.])[1-9]\d*\s+mismatch/i, MIS_NONE = /\b0 mismatch|mismatch\w*[:=]? 0\b|\bno mismatch/i;
const NOT_WORK = /error|fail|refus|false|logged|noplan/i; // counters that rise when the switch is broken, not when it works
const INFRA = /^(owchain|owspread|stuckcheck|stuckcheckasync|etspread|errortrap|ts3fixes)$/; // always-on background families
const norm = (s: string) => s.toLowerCase().replace(/[^a-z0-9]/g, '');
const NEVER_RAN = /refused before touching the game|asi missing|job refuses/;

// counter series per family: name -> max value seen (fixActivity after, every `mark <n> fixes: k=v ...` line of the job log)
export function familyCounters(row: any, log?: string): Map<string, Record<string, number>> {
  const out = new Map<string, Record<string, number>>(), put = (k: string, v: number) => {
    const f = k.split('_')[0]; if (!k.includes('_') || !Number.isFinite(v)) return;
    const o = out.get(f) ?? {}; o[k] = Math.max(o[k] ?? 0, v); out.set(f, o);
  };
  for (const [k, c] of Object.entries(row?.fixActivity?.counters ?? {})) put(k, Number((c as any)?.after));
  for (const l of (log ?? '').split('\n')) if (/(?:^|\s)mark \S+ fixes: /.test(l)) for (const m of l.split(' fixes: ')[1].matchAll(/([A-Za-z0-9]+_[A-Za-z0-9_]+)=(-?\d+)/g)) put(m[1], Number(m[2]));
  return out;
}
const workSum = (o: Record<string, number>) => { const w = Object.entries(o).filter(([k]) => !NOT_WORK.test(k)); return w.length ? w.reduce((a, [, v]) => a + v, 0) : undefined; };

// the switches of one job, each judged: verdict lines "PASS: <switch>-check: ..." plus the counter families the job names
export function switchVerdicts(row: any, job: any, log?: string): SwitchV[] {
  const lines: string[] = row?.verdict ?? [], jobText = norm(JSON.stringify(job ?? {}));
  const sw = new Map<string, SwitchV>();
  for (const l of lines) {
    const m = /^(PASS|FAIL)[^:]*: ([A-Za-z][\w.-]*?)(?:-check|-force)?: (.*)$/.exec(l);
    if (!m) continue;
    const hollow = /rule not met|\b0 events\b|\b0 of \d+ events/.test(m[3]);
    sw.set(m[2], { sw: m[2], kind: m[1] === 'FAIL' ? 'FAIL' : hollow ? 'HOLLOW' : 'PASS', why: hollow ? m[3].slice(0, 110) : '' });
  }
  const fams = familyCounters(row, log), reported = [...String(JSON.stringify(job?.run?.script ?? []).match(/--fixes-report","([^"]+)/)?.[1] ?? '').split(','), ...String(job?.run?.profile?.fixesReport ?? '').split(',')].filter(Boolean);
  for (const [f, o] of fams) {
    if (!(jobText.includes(norm(f)) || reported.includes(f)) || (INFRA.test(f) && !reported.includes(f))) continue;
    const sum = workSum(o);
    if (sum === undefined) continue;
    const key = [...sw.keys()].find(k => norm(k).includes(norm(f)) || norm(f).includes(norm(k))) ?? f, cur = sw.get(key);
    const hollow = sum === 0, why = hollow ? `family ${f}: work counters stayed 0${Object.keys(o).some(k => NOT_WORK.test(k) && o[k] > 0) ? ' (error counters rose)' : ''}` : '';
    if (!cur) sw.set(key, { sw: key, kind: hollow ? 'HOLLOW' : 'PASS', why });
    else if (cur.kind === 'PASS' && hollow) sw.set(key, { sw: key, kind: 'HOLLOW', why });
  }
  return [...sw.values()];
}

// one row (+ its queue job, + the job log text) -> verdict
export function judge(queue: string, row: any, job?: any, log?: string): JobVerdict {
  const id = String(row?.job ?? job?.id ?? '?'), prof = job?.run?.profile ?? {};
  const sw0 = String(prof.ab ?? prof.fixesOn ?? (typeof prof.repro === 'string' ? prof.repro : '') ?? '') || id;
  const measuring = /profile/.test(id) && !prof.ab && !prof.fixesOn;
  const mk = (kind: Kind, why: string, x: Partial<JobVerdict> = {}): JobVerdict => ({ queue, job: id, kind, suggest: measuring && kind === 'PASS' ? 'none (measuring job)' : SUGGEST[kind], switch: sw0, why: why.slice(0, 160), measuring, switches: [], ...x });
  if (!row) return mk('VOID', 'no row: job not run');
  const lines: string[] = [...(row.verdict ?? []), ...(row.error ? [String(row.error)] : [])];
  const d = deltas(row);
  const misKeys = Object.entries(d).filter(([k, v]) => MIS_KEY.test(k) && v > 0).map(([k, v]) => `${k}=${v}`);
  const misLine = lines.find(l => MIS_LINE.test(l) && !MIS_NONE.test(l) && !/^PASS/.test(l));
  if (misKeys.length || misLine) return mk('MISMATCH', misKeys.length ? misKeys.join(', ') : misLine!);
  if (row.error && NEVER_RAN.test(String(row.error))) return mk('VOID', `never reached the game: ${String(row.error).split('\n')[0]}`, { voidErr: true });
  const base = classify(row);
  const hollowLine = lines.find(l => /hollow/i.test(l));
  if (hollowLine) return mk('HOLLOW', hollowLine);
  if (base.v === 'VOID') { const quiet = (s: string) => /noisy machine|machine load|cancel/i.test(s); return mk('VOID', base.why, { voidErr: (!!row.error && !quiet(String(row.error))) || (!lines.some(quiet) && lines.some(l => /^FAIL/.test(l))) }); } // noise / cancel alone is plain VOID; other errors need a look
  if (base.v === 'N/A') return mk('VOID', base.why || 'N/A: not applicable here', { unclear: !base.why });
  if (base.v === 'FAIL') return mk('FAIL', base.why, { unclear: !base.why || /^exit code \?$/.test(base.why) });
  // PASS: did the proof fire?
  const switches = switchVerdicts(row, job, log);
  const bad = switches.filter(s => s.kind !== 'PASS');
  if (bad.length) return mk(bad.some(s => s.kind === 'FAIL') ? 'FAIL' : 'HOLLOW', bad.map(s => `${s.sw}: ${s.why || s.kind}`).join('; '), { switches });
  const names = [...proofNames(prof.fixesRequire), ...proofNames(job?.nativeRequire), ...(prof.repros ?? []).flatMap((r: any) => proofNames(r?.fixesRequire))];
  const known = names.filter(n => (n in d) || (`fixes:${n}` in d));
  if (known.length && known.every(n => !((d[n] ?? d[`fixes:${n}`]) > 0))) return mk('HOLLOW', `proof counters stayed 0: ${known.join(', ')}`, { switches });
  if (typeof prof.repro === 'string' && prof.repro && !lines.some(l => /repro events fired/.test(l))) return mk('HOLLOW', `repro ${prof.repro}: no "repro events fired" line`, { switches });
  if (!lines.length) return mk('PASS', 'no verdict lines', { unclear: true, switches });
  return mk('PASS', lines.find(l => /^ts3fixes activity/.test(l)) ?? lines[0], { switches });
}

// ---- input resolution
export type Src = { name: string; jsonl?: string; queueJson?: any };
const parseMd = (f: string) => { const m = /^(\d{4}-\d\d-\d\d)-queue-([\w-]+?)(?:\.[A-Za-z0-9-]+)?\.md$/.exec(basename(f)); return m ? { date: m[1], name: m[2] } : undefined; };
export function newestJsonl(name: string, roots: string[], date?: string): string | undefined {
  const re = new RegExp(`^${name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}-(\\d{4}-\\d\\d-\\d\\d)\\.jsonl$`);
  const hits = roots.flatMap(r => { const d = join(r, 'probe-out', 'queue'); return existsSync(d) ? readdirSync(d).filter(f => re.test(f)).map(f => ({ f: join(d, f), date: re.exec(f)![1] })) : []; })
    .filter(h => !date || h.date === date).sort((a, b) => a.date.localeCompare(b.date) || (a.f < b.f ? -1 : 1));
  return hits.at(-1)?.f;
}
export function loadQueueJson(name: string, roots: string[]): any {
  for (const r of roots) { const f = join(r, 'tools', 'harness', 'queues', `${name}.json`); if (existsSync(f)) try { return JSON.parse(readFileSync(f, 'utf8')); } catch { /* next */ } }
  return undefined;
}
export function chainQueues(name: string, roots: string[]): string[] | undefined {
  for (const r of roots) {
    const f = join(r, 'probe-out', 'queue', `chain-${name}.json`);
    if (!existsSync(f)) continue;
    const j = JSON.parse(readFileSync(f, 'utf8')), l = Array.isArray(j) ? j : (j.queues ?? j.jobs ?? []);
    return l.map((x: any) => typeof x === 'string' ? x : x.queue ?? x.name).filter(Boolean);
  }
  return undefined;
}
// the job log next to the jsonl: <queue>-<date>-<job>.log (its `mark <n> fixes:` lines)
const jobLog = (jsonl: string, queue: string, job: string) => {
  const date = /-(\d{4}-\d\d-\d\d)\.jsonl$/.exec(jsonl)?.[1], f = join(dirname(jsonl), `${queue}-${date}-${job}.log`);
  try { return existsSync(f) ? readFileSync(f, 'utf8') : undefined; } catch { return undefined; }
};
export function verdictQueue(name: string, jsonl: string | undefined, qj: any): JobVerdict[] {
  const rows = jsonl ? jsonlRows(jsonl) : [];
  const last = new Map<string, any>(); for (const r of rows) last.set(String(r.job), r);
  const jobs: any[] = qj ? (Array.isArray(qj) ? qj : qj.jobs ?? []) : [];
  const byId = new Map(jobs.map(j => [String(j.id), j]));
  const order = jobs.length && rows.length ? jobs.map(j => String(j.id)) : [...last.keys()];
  if (!rows.length) return [{ queue: name, job: '*', kind: 'VOID', suggest: 'RERUN', switch: name, why: 'no results rows (queue not run, or wrong checkout: set TS3_REPO)', switches: [] }];
  return order.map(id => judge(name, last.get(id), byId.get(id) ?? { id }, last.get(id) ? jobLog(jsonl!, name, id) : undefined));
}
// no agent for PASS and plain VOID; FAIL, MISMATCH, HOLLOW, VOID with errors and anything unclear need one
export const needsAgent = (v: JobVerdict[]) => v.some(x => x.kind === 'FAIL' || x.kind === 'MISMATCH' || x.kind === 'HOLLOW' || x.unclear || (x.kind === 'VOID' && x.voidErr));

export function resolve3(arg: string): { name: string; queues: Src[] } {
  const roots = baseRoots();
  if (/\.md$/i.test(arg)) {
    const f = resolve(arg), p = parseMd(f);
    if (!p) throw new Error(`${arg}: not a results md (<date>-queue-<name>.md)`);
    const root = resolve(dirname(f), '..', '..', '..'), rs = [root, ...roots];
    return { name: p.name, queues: [{ name: p.name, jsonl: newestJsonl(p.name, rs, p.date) ?? newestJsonl(p.name, rs), queueJson: loadQueueJson(p.name, rs) }] };
  }
  const names = chainQueues(arg, roots) ?? [arg];
  return { name: arg, queues: names.map(n => ({ name: n, jsonl: newestJsonl(n, roots), queueJson: loadQueueJson(n, roots) })) };
}

export function render(all: JobVerdict[]): string {
  const out: string[] = [];
  for (const v of all) {
    out.push(`${v.queue}/${v.job}: ${v.kind} -> ${v.suggest}${v.measuring || v.switches.length > 1 ? '' : ` [${v.switch}]`} ${v.why}`);
    if (v.switches.length > 1) for (const s of v.switches) out.push(`    ${s.sw}: ${s.kind} -> ${SUGGEST[s.kind]}${s.why ? ` (${s.why})` : ''}`);
  }
  out.push(RANK.slice().reverse().map(k => `${all.filter(v => v.kind === k).length} ${k}`).join(', '), `needs agent: ${needsAgent(all) ? 'yes' : 'no'}`);
  return out.join('\n');
}

// ---- self-test: unit cases, then the golden set (real past rows, compacted; tools/harness/fixtures/verdict/*.json)
export const FIXTURES = join(import.meta.dirname, 'fixtures', 'verdict');
function selfTest() {
  const fs = process.getBuiltinModule('node:fs'), os = process.getBuiltinModule('node:os');
  // read-only: no write call in the code above this function (the only output is stdout)
  const src = readFileSync(import.meta.filename, 'utf8'), code = src.slice(0, src.indexOf('function selfTest()'));
  assert.doesNotMatch(code.replace(/^\s*\/\/.*$/gm, ''), /\b(write|append|rm|rename|copyFile|unlink|mkdir|truncate|chmod|symlink)\w*\s*\(|\bexecFileSync\(\s*'(?:gh|git)',\s*\[\s*'(?:commit|push|merge|add)'/, 'verdict.ts must stay read-only');
  const base = { job: 'a', exitCode: 0, pass: true, start: 'fresh' };
  const J = (row: any, job?: any, log?: string) => judge('q', { ...base, ...row }, job, log);
  assert.equal(J({ verdict: ['PASS: profile 10 min', 'ts3fixes activity: x 0->3', 'PASS: repro events fired'] }).kind, 'PASS');
  assert.equal(J({ verdict: ['PASS: profile 10 min'] }).suggest, 'suggest ON');
  assert.equal(J({ pass: false, crashed: true, crash: 'fault at 0x1', verdict: [] }).kind, 'FAIL');
  assert.equal(J({ pass: false, verdict: ['FAIL: 2 new script errors (max 0)'] }).suggest, 'suggest OFF');
  assert.equal(J({ pass: false, verdict: ['VOID: runInvalid: noisy machine (other CPU 14% >= 10%); noise high'] }).kind, 'VOID');
  assert.equal(J({ pass: false, error: 'asi missing: x (refused before touching the game)' }).voidErr, true);
  assert.equal(judge('q', undefined, { id: 'z' }).kind, 'VOID');
  assert.equal(J({ na: true, verdict: ['N/A: vanilla'] }).kind, 'VOID');
  assert.equal(J({ pass: false, verdict: ['FAIL: hollow repro: the P4 internal calls were never registered'] }).kind, 'HOLLOW');
  const prof = (p: any) => ({ id: 'a', run: { profile: { minutes: 5, ...p } } });
  const zero = { fixActivity: { counters: { doormirror_builds: { before: 0, after: 0 }, other_x: { before: 0, after: 9 } } }, verdict: ['PASS: profile'] };
  assert.equal(J(zero, prof({ fixesRequire: 'doormirror_builds>=1' })).kind, 'HOLLOW');
  assert.equal(J(zero, prof({ fixesRequire: 'other_x>=1,doormirror_builds>=1' })).kind, 'HOLLOW'); // the named family doormirror never worked, even though other_x moved
  assert.equal(J(zero, prof({ fixesRequire: 'other_x<5000' })).kind, 'PASS'); // upper bound only: not a proof counter
  assert.equal(J({ verdict: ['PASS: profile'] }, prof({ repro: 'doorfast' })).kind, 'HOLLOW');
  assert.equal(J({ verdict: ['PASS: profile', 'PASS: repro events fired'] }, prof({ repro: 'doorfast' })).kind, 'PASS');
  // switch families of the job: all-zero work counters (errors do not count) = HOLLOW, even when the queue said PASS
  const fam = { fixActivity: { counters: { barsvc_served: { before: 0, after: 0 }, barsvc_errors: { before: 0, after: 7 } } }, verdict: ['PASS: profile', 'PASS: repro events fired'] };
  const hf = J(fam, { id: 'a', run: { script: ['x.ts', '--fixes-report', 'barsvc'] } });
  assert.deepEqual([hf.kind, hf.suggest], ['HOLLOW', 'RERUN']); assert.match(hf.why, /barsvc: family barsvc: work counters stayed 0 \(error counters rose\)/);
  assert.equal(J(fam, { id: 'a', run: { script: ['x.ts'] } }).kind, 'PASS'); // job does not name the family
  const log = 'x mark sr-pre fixes: barsvc_served=0 barsvc_errors=22\nx mark sr-end fixes: barsvc_served=0 barsvc_errors=31\n';
  assert.equal(J({ verdict: ['PASS: x'] }, { id: 'a', run: { script: ['x.ts', '--fixes-report', 'etspread,barsvc'] } }, log).kind, 'HOLLOW');
  assert.equal(J({ verdict: ['PASS: x'] }, { id: 'a', run: { script: ['x.ts', '--fixes-report', 'barsvc'] } }, log.replace('served=0 barsvc_errors=31', 'served=4 barsvc_errors=31')).kind, 'PASS');
  // several switches in one job, judged one by one
  const multi = J({ verdict: ['PASS: aa-check: profile 2 min', 'PASS: bb-check: profile 2 min', 'PASS: cc-loop: loop cap reached: 0 events after 9 min, rule not met'] }, { id: 'a', run: {} });
  assert.deepEqual(multi.switches.map(s => `${s.sw}:${s.kind}`), ['aa:PASS', 'bb:PASS', 'cc-loop:HOLLOW']);
  assert.equal(multi.kind, 'HOLLOW');
  // MISMATCH: counters (dfMisA, Mode R lines, a fixes counter), not dfMissRec / "0 mismatches"
  const mis = J({ counters: { delta: { dfMisA: 2, dfMissRec: 108 } }, verdict: ['PASS: profile'] });
  assert.deepEqual([mis.kind, mis.suggest, mis.why], ['MISMATCH', 'suggest OFF', 'dfMisA=2']);
  assert.equal(J({ counters: { delta: { dfMisA: 0, dfMissRec: 108, dfMisB: 0 } }, verdict: ['PASS: profile', 'ts3fixes activity: a 0->1'] }).kind, 'PASS');
  assert.equal(J({ pass: false, verdict: ['FAIL: [AutShadow] Mode R mismatch: A1 3, A3 1 (must be 0)'] }).kind, 'MISMATCH');
  assert.equal(J({ verdict: ['PASS: 0 mismatches, 120 pairs'] }).kind, 'PASS');
  assert.equal(J({ pass: false, verdict: ['FAIL: world alt compare mismatches 0, events not fired'] }).kind, 'FAIL');
  assert.equal(J({ pass: false, verdict: ['FAIL: world alt compare: pairs 120, mismatches 3'] }).kind, 'MISMATCH');
  assert.equal(J({ fixActivity: { counters: { autshadow_a2: { before: 0, after: 4 } } }, verdict: ['PASS'] }).kind, 'MISMATCH');
  assert.equal(J({ fixActivity: { counters: { widget_mismatch: { before: 1, after: 1 } } }, verdict: ['PASS: x'] }).kind, 'PASS');
  // measuring job: PASS, no switch suggestion
  const me = J({ job: 'bp-lot-profile', verdict: ['PASS: profile 10 min', 'PASS: repro events fired'] }, { id: 'bp-lot-profile', run: { profile: { repro: 'et-lot-cycle' } } });
  assert.deepEqual([me.kind, me.suggest], ['PASS', 'none (measuring job)']);
  // needs agent: no for PASS and plain VOID; yes for FAIL / MISMATCH / HOLLOW / VOID with errors / unclear
  assert.equal(needsAgent([J({ verdict: ['PASS: a'] }), J({ pass: false, verdict: ['VOID: noisy machine'] })]), false);
  for (const r of [{ pass: false, exitCode: undefined, verdict: [] }, { verdict: [] }, { pass: false, crashed: true, crash: 'x', verdict: [] }, { counters: { delta: { dfMisB: 1 } } },
    { pass: false, verdict: ['FAIL: hollow repro: x'] }, { pass: false, error: 'asi missing: x (refused before touching the game)' }]) assert.equal(needsAgent([J(r)]), true, JSON.stringify(r));
  assert.match(render([J({ verdict: ['PASS: a'] })]), /needs agent: no$/);
  assert.doesNotMatch(render([J({ verdict: ['PASS: a'] })]), /-> ON\b/); // suggestions only
  assert.equal(J({ verdict: ['PASS: a'] }, prof({ ab: 'yieldbodies' })).switch, 'yieldbodies');
  assert.deepEqual(parseMd('x/2026-11-29-queue-doorfast-shadow-ip-1129.md'), { date: '2026-11-29', name: 'doorfast-shadow-ip-1129' });
  assert.deepEqual(parseMd('2026-11-29-queue-jit-yb-correct-1129.ea-laptop.md'), { date: '2026-11-29', name: 'jit-yb-correct-1129' });
  assert.equal(parseMd('notes.md'), undefined);
  const t = fs.mkdtempSync(join(os.tmpdir(), 'verdict-'));
  try {
    for (const d of ['probe-out/queue', 'docs/data/results', 'tools/harness/queues']) fs.mkdirSync(join(t, d), { recursive: true });
    const rows = [{ job: 'a', pass: true, exitCode: 0, start: 1, verdict: ['PASS: x', 'ts3fixes activity: k 0->2'] }, { job: 'b', pass: false, exitCode: 1, start: 1, verdict: ['FAIL: boom'] }, { job: 'b', pass: true, exitCode: 0, start: 1, verdict: ['PASS: rerun'] }];
    fs.writeFileSync(join(t, 'probe-out/queue/qq-2026-11-29.jsonl'), rows.map(r => JSON.stringify(r)).join('\n') + '\n');
    fs.writeFileSync(join(t, 'probe-out/queue/qq-2026-11-28.jsonl'), '{"job":"a","pass":false,"verdict":["FAIL: old"]}\n');
    fs.writeFileSync(join(t, 'docs/data/results/2026-11-29-queue-qq.md'), '# q');
    fs.writeFileSync(join(t, 'tools/harness/queues/qq.json'), JSON.stringify({ jobs: [{ id: 'a' }, { id: 'b' }, { id: 'c' }] }));
    fs.writeFileSync(join(t, 'probe-out/queue/chain-nightx.json'), JSON.stringify({ queues: ['qq', 'qq2'] }));
    const r = resolve3(join(t, 'docs/data/results/2026-11-29-queue-qq.md'));
    const v = verdictQueue(r.name, r.queues[0].jsonl, r.queues[0].queueJson);
    assert.deepEqual(v.map(x => `${x.job}:${x.kind}`), ['a:PASS', 'b:PASS', 'c:VOID']); // last row per job; c has no row
    assert.equal(newestJsonl('qq', [t]), join(t, 'probe-out/queue/qq-2026-11-29.jsonl'));
    assert.deepEqual(chainQueues('nightx', [t]), ['qq', 'qq2']);
    assert.equal(chainQueues('nope', [t]), undefined);
    assert.equal(verdictQueue('qq2', undefined, undefined)[0].kind, 'VOID');
  } finally { fs.rmSync(t, { recursive: true, force: true }); }
  // golden set: real past rows, each with the verdict our rules must give (per job, per switch, needs agent)
  const files = readdirSync(FIXTURES).filter(f => f.endsWith('.json')).sort();
  assert.ok(files.length >= 10, `golden set: ${files.length} fixtures, want >= 10`);
  for (const f of files) {
    const x = JSON.parse(readFileSync(join(FIXTURES, f), 'utf8')), v = judge(x.queue, x.row, x.job, x.log), e = x.expect;
    assert.equal(v.kind, e.kind, `${f}: kind ${v.kind} (${v.why}), want ${e.kind}`);
    assert.equal(v.suggest, e.suggest, `${f}: suggest ${v.suggest}, want ${e.suggest}`);
    assert.equal(needsAgent([v]), e.agent, `${f}: needs agent`);
    for (const [sw, k] of Object.entries(e.switches ?? {})) assert.equal(v.switches.find(s => s.sw === sw || norm(s.sw).includes(norm(sw)))?.kind, k, `${f}: switch ${sw} (${JSON.stringify(v.switches)})`);
  }
  console.log(`verdict self-test: ok (golden set ${files.length} fixtures)`);
}

if (import.meta.main) {
  const args = process.argv.slice(2);
  if (args.includes('--self-test')) selfTest();
  else {
    const arg = args.find(a => !a.startsWith('--'));
    if (!arg) { console.error('usage: node tools/harness/verdict.ts <results.md | queue name | chain name> [--json]'); process.exit(2); }
    const r = resolve3(arg), all = r.queues.flatMap(q => verdictQueue(q.name, q.jsonl, q.queueJson));
    console.log(args.includes('--json') ? JSON.stringify({ input: arg, jobs: all, needsAgent: needsAgent(all) }, null, 1) : render(all));
  }
}
