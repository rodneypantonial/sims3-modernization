// Hitches players notice, per run and per A/B arm (docs/161). Reads only; never talks to the game.
//   node tools/harness/hitch-ab.ts <tag or tag prefix> [...]           per arm: iterations, p99, p99.9, max, counts >= 100/300/500/1000/2000 ms
//   node tools/harness/hitch-ab.ts --causes [--wh worst-hitches.json] [--arms off,all] <tag or prefix> [...]   cause ranking of >= 300 / >= 1000 ms
//   node tools/harness/hitch-ab.ts --pool <label> [--wh worst-hitches.json] [--arms off,all] <tag or prefix> [...]   one row: those arms of every run pooled
//   node tools/harness/hitch-ab.ts --self-check
// Inputs: probe-out/profile/<tag>-<secs>-hitches.jsonl (one line per Simulate iteration >= HITCH_MS) and -seconds.csv (iters per
// second: the total count, so p99 is over every iteration, not only the slow ones), <tag>-ab.json (--ab slices), and for --causes
// probe-out/queue/<tag>-HHMM-ts3native.log ('sync plan N ms, IC X, reason R' lines, no time stamp: matched to a hitch by duration)
// plus worst-hitches.ts --json (managed task roots per hitch, aligned there).
// Arms: an --ab run gives on/off (profile-compare.mjs rules: warm-up slice 0 out, 15 s after each switch out, a last slice under
// half length out); any other run gives 'all' (first 60 s out: load). Pairs: <base>-offfirst + <base>-onfirst (both orders: pair
// means, on - off), <base>-off[-N] + <base>-on[-N] (two loads: on - off).
// Import hitchReport(tags) from queue result notes. Set TS3_REPO=<main checkout> when running from a git worktree.
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { keyName } from './hitch-attr-report.ts';
import { baseWins, exclAdd, exclTable, exclusion, runContext, type ExclRow, type RunCtx } from './worst-hitches.ts';

const ROOT = process.env.TS3_REPO ?? join(import.meta.dirname, '..', '..');
const PROFILE = join(ROOT, 'probe-out', 'profile'), QUEUE = join(ROOT, 'probe-out', 'queue');
export const HITCH_MS = 50; // profile-world.ts starts stutter-profile.js with hitchMs 50: faster iterations are not in hitches.jsonl
export const THRESH = [100, 300, 500, 1000, 2000];
const SKIP_S = 60, SETTLE_S = 15;

type H = Record<string, any> & { t: number; wallMs: number };
type Row = Record<string, number>;
type Slice = { from: number; on: boolean };
export type Arm = { iters: number; secs: number; hitches: H[]; excl: Map<string, ExclRow> }; // hitches = real ones only
type Pct = { ms: number; bounded: boolean };

// arm of each seconds row (row i ~ second i of the run); without slices every row is 'all' (the first minute goes out as an
// excluded window in splitRun, so its hitches are listed)
export function rowArms(n: number, slices?: Slice[]): (string | null)[] {
  if (!slices) return Array.from({ length: n }, () => 'all');
  const len = slices.length > 1 ? slices[1].from - slices[0].from : Infinity;
  const keep = slices.map((sl, i) => i > 0 && (i < slices.length - 1 || n - sl.from >= len / 2));
  return Array.from({ length: n }, (_, i) => {
    let cur = -1; slices.forEach((sl, k) => { if (i >= sl.from) cur = k; });
    return cur >= 0 && keep[cur] && i - slices[cur].from >= SETTLE_S ? (slices[cur].on ? 'on' : 'off') : null;
  });
}

// a hitch belongs to the first row whose t (QPC ms, end of that second) is >= its own t. Real vs excluded (worst-hitches.ts
// exclusion, docs/161 §6): a row inside an excluded window leaves the arm (its seconds counted by reason); a hitch is excluded
// by its own window or its row's; an excluded hitch in a kept row also leaves the iteration count, so p99 is over real ones
export function splitRun(rows: Row[], hitches: H[], slices?: Slice[], ctx: Pick<RunCtx, 'wins' | 'foreground'> = { wins: baseWins(rows), foreground: false }): Record<string, Arm> {
  const arms = rowArms(rows.length, slices), out: Record<string, Arm> = {};
  const rowWhy = rows.map((r, i) => exclusion({ a: i ? rows[i - 1].t : r.t - 1000, b: r.t }, ctx)?.why ?? null);
  rows.forEach((r, i) => {
    const a = arms[i]; if (!a) return;
    const x = out[a] ??= { iters: 0, secs: 0, hitches: [], excl: new Map() };
    if (rowWhy[i]) exclAdd(x.excl, rowWhy[i]!, 0, 1); else { x.iters += r.iters; x.secs++; }
  });
  let i = 0;
  for (const h of [...hitches].sort((a, b) => a.t - b.t)) {
    while (i < rows.length && rows[i].t < h.t) i++;
    const a = arms[i], x = a ? out[a] : undefined; if (!x) continue;
    const why = exclusion({ a: h.t - h.wallMs, b: h.t, wallMs: h.wallMs, steps: h.steps }, ctx)?.why ?? rowWhy[i];
    if (!why) { x.hitches.push(h); continue; }
    exclAdd(x.excl, why, h.wallMs);
    if (!rowWhy[i]) x.iters--;
  }
  return out;
}

// nearest rank over all iterations; ranks below the slowest HITCH_MS-filtered ones are only known to be < HITCH_MS
export function armStats(a: Arm) {
  const w = a.hitches.map(h => h.wallMs).sort((x, y) => y - x), N = a.iters;
  const pct = (p: number): Pct => { const k = N - Math.ceil(p * N); return k >= 0 && k < w.length ? { ms: w[k], bounded: false } : { ms: HITCH_MS, bounded: true }; };
  const counts = THRESH.map(t => w.filter(x => x >= t).length);
  return { iters: N, mins: a.secs / 60, p99: pct(0.99), p999: pct(0.999), max: w[0] ?? 0, counts, per10: counts.map(c => a.secs ? c * 600 / a.secs : 0) };
}
export type Stats = ReturnType<typeof armStats>;

const jsonl = (f: string) => existsSync(f) ? readFileSync(f, 'utf8').split('\n').filter(Boolean).flatMap(l => { try { return [JSON.parse(l)]; } catch { return []; } }) : [];
const csvRows = (text: string) => { const [head, ...ls] = text.trim().split(/\r?\n/); const c = head.split(','); return ls.filter(Boolean).map(l => Object.fromEntries(l.split(',').map((v, i) => [c[i], Number(v)]))); };

export function loadRun(tag: string) {
  // a tag reused for two lengths: the newest file wins
  const hf = readdirSync(PROFILE).filter(f => f.startsWith(`${tag}-`) && /^\d+-hitches\.jsonl$/.test(f.slice(tag.length + 1)))
    .sort((a, b) => statSync(join(PROFILE, b)).mtimeMs - statSync(join(PROFILE, a)).mtimeMs)[0];
  if (!hf) throw new Error(`no ${tag}-<secs>-hitches.jsonl in ${PROFILE}`);
  const rows = csvRows(readFileSync(join(PROFILE, hf.replace('-hitches.jsonl', '-seconds.csv')), 'utf8')), hitches: H[] = jsonl(join(PROFILE, hf));
  const abf = join(PROFILE, `${tag}-ab.json`), slices = existsSync(abf) ? JSON.parse(readFileSync(abf, 'utf8')).slices as Slice[] : undefined;
  const secs = Number(/-(\d+)-hitches/.exec(hf)![1]), ctx = runContext(tag, rows, secs);
  // invalid: profiler cut short, noisy machine, crash (worst-hitches.ts runInvalid): shown, left out of pairs and pools
  return { tag, secs, rows, hitches, slices, ctx, arms: splitRun(rows, hitches, slices, ctx), invalid: ctx.invalid };
}

// tags given as full tags or prefixes of profile tags
export function expandTags(args: string[]) {
  const all = [...new Set(readdirSync(PROFILE).filter(f => /-\d+-hitches\.jsonl$/.test(f)).map(f => f.replace(/-\d+-hitches\.jsonl$/, '')))];
  return [...new Set(args.flatMap(a => all.includes(a) ? [a] : all.filter(t => t.startsWith(a)).sort()))];
}

const f0 = (x: number) => x.toFixed(0), f1 = (x: number) => x.toFixed(1);
const pc = (p: Pct) => p.bounded ? `<${HITCH_MS}` : f0(p.ms);
const HEAD = `| Run | Arm | iters | min | p99 ms | p99.9 ms | max ms | ${THRESH.map(t => `>=${t}`).join(' | ')} | per 10 min ${THRESH.join('/')} | excluded n (>= 300) |\n|${'---|'.repeat(9 + THRESH.length)}`;
const exN = (a: Arm) => { let n = 0, n3 = 0; for (const r of a.excl.values()) { n += r.n; n3 += r.n300; } return `${n} (${n3})`; };
const line = (name: string, arm: string, s: Stats, a: Arm) => `| ${name} | ${arm} | ${s.iters} | ${f1(s.mins)} | ${pc(s.p99)} | ${pc(s.p999)} | ${f0(s.max)} | ${s.counts.join(' | ')} | ${s.per10.map(f1).join('/')} | ${exN(a)} |`;
export const mergeExcl = (arms: Arm[]) => {
  const t = new Map<string, ExclRow>();
  for (const a of arms) for (const [k, r] of a.excl) { const x = t.get(k) ?? { n: 0, ms: 0, n300: 0, n1000: 0, max: 0, secs: 0 }; t.set(k, { n: x.n + r.n, ms: x.ms + r.ms, n300: x.n300 + r.n300, n1000: x.n1000 + r.n1000, max: Math.max(x.max, r.max), secs: x.secs + r.secs }); }
  return t;
};

// mean of several arm stats; a bounded percentile counts as HITCH_MS and the mean is marked '<='
function meanStats(xs: Stats[]) {
  const m = (f: (s: Stats) => number) => xs.reduce((a, s) => a + f(s), 0) / xs.length;
  const mp = (k: 'p99' | 'p999') => ({ ms: m(s => s[k].ms), bounded: xs.some(s => s[k].bounded) });
  return { p99: mp('p99'), p999: mp('p999'), max: m(s => s.max), per10: THRESH.map((_, i) => m(s => s.per10[i])) };
}
const mp = (p: Pct) => `${p.bounded ? '<=' : ''}${f0(p.ms)}`;
const delta = (on: number, off: number) => `${on - off >= 0 ? '+' : ''}${f1(on - off)}${off ? ` (${on - off >= 0 ? '+' : ''}${f0(100 * (on - off) / off)}%)` : ''}`;

export function hitchReport(args: string[]): string {
  const loaded = expandTags(args).map(loadRun), bad = loaded.filter(r => r.invalid).map(r => `${r.tag} (${r.invalid})`);
  const runs = new Map(loaded.filter(r => !r.invalid).map(r => [r.tag, r])), tags = [...runs.keys()];
  const out = [HEAD], shown: Arm[] = [];
  for (const r of loaded) for (const a of ['all', 'off', 'on']) if (r.arms[a]) { out.push(line(r.invalid ? `${r.tag} (INVALID)` : r.tag, a, armStats(r.arms[a]), r.arms[a])); if (!r.invalid) shown.push(r.arms[a]); }
  const pairs: string[] = [];
  const pair = (title: string, on: Stats[], off: Stats[]) => {
    const a = meanStats(on), b = meanStats(off);
    pairs.push(`| ${title} | ${mp(b.p99)} / ${mp(a.p99)} | ${mp(b.p999)} / ${mp(a.p999)} | ${f0(b.max)} / ${f0(a.max)} (${delta(a.max, b.max)}) | ${THRESH.map((_, i) => `${f1(b.per10[i])} / ${f1(a.per10[i])} (${delta(a.per10[i], b.per10[i])})`).join(' | ')} |`);
  };
  for (const t of tags) {
    const m = /^(.*)-offfirst$/.exec(t), on1 = m && runs.get(`${m[1]}-onfirst`), off1 = runs.get(t)!;
    if (m && on1 && off1.arms.on && off1.arms.off && on1.arms.on && on1.arms.off)
      pair(`${m[1]} (both orders, pair mean)`, [off1.arms.on, on1.arms.on].map(armStats), [off1.arms.off, on1.arms.off].map(armStats));
    const n = /^(.*)-off(-\d+)?$/.exec(t), onT = n && runs.get(`${n[1]}-on${n[2] ?? ''}`);
    if (n && onT && off1.arms.all && onT.arms.all) pair(`${n[1]}${n[2] ?? ''} (two loads)`, [armStats(onT.arms.all)], [armStats(off1.arms.all)]);
  }
  if (pairs.length) out.push('', `| Pair | p99 off / on | p99.9 off / on | max off / on | ${THRESH.map(t => `>=${t} per 10 min off / on`).join(' | ')} |\n|${'---|'.repeat(4 + THRESH.length)}`, ...pairs);
  out.push('', exclTable(mergeExcl(shown)));
  if (bad.length) out.push('', `invalid runs (shown, left out of pairs and of the excluded table): ${bad.join(', ')}`);
  out.push('', `p99 / p99.9 over every iteration (seconds.csv iters); '<${HITCH_MS}' = that rank lies below the profiler's ${HITCH_MS} ms hitch threshold, so only bounded.`);
  return out.join('\n');
}

// worst-hitches.ts --json records by '<tag>|<hitch t>' (only iterations >= its --min)
export function loadWh(whFile?: string) {
  const wh = new Map<string, any>();
  if (whFile) for (const x of JSON.parse(readFileSync(whFile, 'utf8'))) wh.set(`${String(x.tag).replace(/@\d+$/, '')}|${x.h.t}`, x);
  return wh;
}

// one row for the chosen arms of every given run pooled (iterations, seconds and hitches summed); with whFile, iterations it
// classes as a harness step are dropped (only those >= its --min are known)
// real-only: excluded points (exclusion()) and invalid runs out; returns the row, then its excluded table and the invalid runs
export function poolReport(label: string, args: string[], armsWanted: string[]): string {
  const all = expandTags(args).map(loadRun), runs = all.filter(r => !r.invalid), pool: Arm = { iters: 0, secs: 0, hitches: [], excl: new Map() };
  for (const r of runs) for (const a of armsWanted) { const x = r.arms[a]; if (x) { pool.iters += x.iters; pool.secs += x.secs; pool.hitches.push(...x.hitches); pool.excl = mergeExcl([pool, x]); } }
  const bad = all.filter(r => r.invalid).map(r => `${r.tag} (${r.invalid})`);
  return `${line(`${label} (${runs.length} runs)`, armsWanted.join(','), armStats(pool), pool)}\n\n${exclTable(pool.excl)}\n\ninvalid runs left out (${bad.length}): ${bad.join(', ') || 'none'}`;
}

// ---- causes: which work leads each >= 300 ms iteration
export type SyncPlan = { ms: number; ic: string; reason: string; used?: boolean };
export function syncPlans(log: string): SyncPlan[] {
  return [...log.matchAll(/sync plan (\d+) ms, (IC \w+), reason (\w+)/g)].map(m => ({ ms: Number(m[1]), ic: m[2], reason: m[3] }));
}
// closest unused logged sync plan within max(10 ms, 10%) of the iteration's longest plan entry [inferred: no shared clock]
export function matchPlan(plans: SyncPlan[], ms: number) {
  let best: SyncPlan | null = null;
  for (const p of plans) if (!p.used && Math.abs(p.ms - ms) <= Math.max(10, 0.1 * ms) && (!best || Math.abs(p.ms - ms) < Math.abs(best.ms - ms))) best = p;
  if (best) best.used = true;
  return best;
}

// the largest of the disjoint shares of one iteration (route and route-job waits are nested in the script stages)
export function causeOf(h: H, plan: SyncPlan | null, roots: string[] = [], logged = true): string {
  const g = (k: string) => h[k] ?? 0, wait = g('rtLock') + g('rtOtherLock') + g('rtJob') + g('rtPlanWait');
  const route = Math.max(0, g('route') - g('rtPlanWait'));
  const script = Math.max(0, g('taskObjects') + g('threaded') + g('oneShot') + g('script') - g('route') - g('rtLock') - g('rtOtherLock') - g('rtJob'));
  const parts: [string, number][] = [['route', route], ['wait', wait], ['gc', g('gcMark') + g('fin')], ['script', script],
    ['locomotion', g('locomotion')], ['animation', g('animSacs') + g('animPose')]];
  const timed = parts.reduce((a, [, v]) => a + v, 0);
  parts.push(['other', h.wallMs - timed]);
  const [k] = parts.sort((a, b) => b[1] - a[1])[0];
  const entry = Object.entries(h.byEntry ?? {}).sort((a: any, b: any) => b[1].ms - a[1].ms)[0]?.[0] ?? '?';
  if (k === 'route') return `sync route plan: ${plan ? `${plan.ic} ${plan.reason}` : `${entry}, ${logged ? 'no logged fallback of that length' : 'reason not logged'}`}`;
  if (k === 'wait') return `route job wait: ${keyName(h.rtMaxKey || '?')}`;
  if (k === 'gc') return 'GC';
  if (k === 'script') {
    if (h.tasks?.length) return `script: ${h.tasks[0].name}`; // timed per run by the profiler (docs/166): no sampler needed
    const c = new Map<string, number>(); roots.forEach(r => c.set(r, (c.get(r) ?? 0) + 1));
    return `script: ${[...c].sort((a, b) => b[1] - a[1])[0]?.[0] ?? `${g('taskObjects') >= g('threaded') ? 'TaskObjects' : 'ThreadedObjects'} stage, no managed sample`}`;
  }
  return k === 'other' ? 'other (not in a timed stage)' : k;
}

export function causeReport(args: string[], armsWanted: string[], whFile?: string): string {
  const wh = loadWh(whFile);
  const n300 = new Map<string, number>(), n1000 = new Map<string, number>(), ms = new Map<string, number>(), where = new Map<string, Set<string>>();
  let mins = 0;
  const used: Arm[] = [], bad: string[] = [];
  for (const tag of expandTags(args)) {
    const r = loadRun(tag);
    if (r.invalid) { bad.push(`${tag} (${r.invalid})`); continue; }
    const logs = existsSync(QUEUE) ? readdirSync(QUEUE).filter(f => f.startsWith(`${tag}-`) && /^\d{4}-ts3native\.log$/.test(f.slice(tag.length + 1))) : [];
    const plans = logs.flatMap(f => syncPlans(readFileSync(join(QUEUE, f), 'utf8'))), logged = plans.length > 0;
    for (const a of armsWanted) {
      const arm = r.arms[a]; if (!arm) continue;
      mins += arm.secs / 60; used.push(arm);
      for (const h of arm.hitches.filter(x => x.wallMs >= 300).sort((x, y) => y.wallMs - x.wallMs)) {
        const rec = wh.get(`${tag}|${h.t}`);
        const longest = Math.max(0, ...Object.values(h.byEntry ?? {}).map((v: any) => v.ms ?? 0));
        const c = causeOf(h, null, rec?.roots, logged);
        const plan = c.startsWith('sync route plan') && logged ? matchPlan(plans, longest || h.route) : null;
        const cause = plan ? causeOf(h, plan) : c;
        n300.set(cause, (n300.get(cause) ?? 0) + 1); ms.set(cause, (ms.get(cause) ?? 0) + h.wallMs);
        if (h.wallMs >= 1000) n1000.set(cause, (n1000.get(cause) ?? 0) + 1);
        (where.get(cause) ?? where.set(cause, new Set()).get(cause)!).add((/-(bp|ip|sv)-/.exec(tag) ?? [])[1] ?? '?');
      }
    }
  }
  const out = [`${f0(mins)} real profiled minutes (arms ${armsWanted.join(',')}); excluded points and invalid runs below the table\n| Cause | >= 300 ms | >= 1000 ms | per 10 min >= 300 | ms | worlds |\n|---|---|---|---|---|---|`];
  for (const [k, v] of [...n300].sort((a, b) => (n1000.get(b[0]) ?? 0) - (n1000.get(a[0]) ?? 0) || b[1] - a[1]))
    out.push(`| ${k} | ${v} | ${n1000.get(k) ?? 0} | ${f1(v * 10 / (mins || 1))} | ${f0(ms.get(k)!)} | ${[...where.get(k)!].sort().join(' ')} |`);
  out.push('', exclTable(mergeExcl(used)), '', `invalid runs left out (${bad.length}): ${bad.join(', ') || 'none'}`);
  return out.join('\n');
}

function selfCheck() {
  // 200 s run, 50 it/s; hitches: 2 in the load minute, 30 x 120 ms + 1 x 1500 ms after it, 1 x 300 ms in the profiler's stop edge
  const rows = Array.from({ length: 200 }, (_, i) => ({ iters: 50, t: 1000 * (i + 1) }));
  const hs = [500, 900].map(t => ({ t, wallMs: 400 })).concat(Array.from({ length: 30 }, (_, i) => ({ t: 70_000 + 3000 * i + 500, wallMs: 120 })), [{ t: 190_500, wallMs: 1500 }, { t: 199_500, wallMs: 300 }]);
  const a = splitRun(rows, hs);
  // first minute (rows 0-59) and the last 2 s (rows 198-199) out: 138 s
  assert.equal(a.all.iters, 138 * 50); assert.equal(a.all.secs, 138); assert.equal(a.all.hitches.length, 31);
  assert.deepEqual([...a.all.excl].map(([k, r]) => [k, r.n, r.ms, r.secs]), [['first minute', 2, 800, 60], ['profiler edge', 1, 300, 2]]);
  const s = armStats(a.all);
  // 6900 iterations: p99 rank from the top = 69 > 31 recorded -> bounded; p99.9 rank 6 -> 120 ms; max 1500
  assert.deepEqual(s.p99, { ms: HITCH_MS, bounded: true }); assert.deepEqual(s.p999, { ms: 120, bounded: false });
  assert.equal(s.max, 1500); assert.deepEqual(s.counts, [31, 1, 1, 1, 0]); assert.equal(s.per10[0], 31 * 600 / 138);
  // harness windows: a sampler window over 100-130 s drops 30 rows (QPC 101-130 s) and the hitches in it; a repro step hitch in
  // a kept row leaves the iteration count; a 0-step 1.2 s iteration is a save
  const w = splitRun(rows, [...hs, { t: 150_500, wallMs: 2500, steps: 3 }, { t: 160_500, wallMs: 1200, steps: 0 }], undefined,
    { wins: [...baseWins(rows), { a: 100_000, b: 130_000, why: 'sampler', what: 'native' }, { a: 149_000, b: 149_500, why: 'repro-triggered', what: 'sim_route_to' }], foreground: false });
  // the repro window also drops the row QPC 149-150 s
  assert.equal(w.all.secs, 138 - 31); assert.equal(w.all.iters, (138 - 31) * 50 - 2);
  assert.equal(w.all.excl.get('sampler')!.n, 10); assert.equal(w.all.excl.get('sampler')!.secs, 30);
  assert.equal(w.all.excl.get('repro-triggered')!.n, 2); assert.equal(w.all.excl.get('repro-triggered')!.n1000, 2);
  assert.equal(armStats(w.all).max, 1500); assert.match(exclTable(w.all.excl), /\| repro-triggered \| 2 \| 3700 \| 2 \| 2 \| 2500 \| 0\.0 \|/);
  // --ab: slices of 60 s from 0 (warm-up), on/off/on; 15 s settle; last slice 180-200 is under half length -> out
  const ab = splitRun(rows, hs, [{ from: 0, on: true }, { from: 60, on: false }, { from: 120, on: true }, { from: 180, on: false }]);
  assert.equal(ab.off.secs, 45); assert.equal(ab.on.secs, 45); assert.equal(ab.off.hitches.length, 15); assert.equal(ab.on.hitches.length, 8);
  // causes
  assert.equal(causeOf({ t: 0, wallMs: 900, route: 800, threaded: 850, byEntry: {} }, { ms: 790, ic: 'IC Plan', reason: 'NoStart' }), 'sync route plan: IC Plan NoStart');
  assert.equal(causeOf({ t: 0, wallMs: 400, threaded: 380, rtLock: 300, rtMaxKey: '0x00760bff' }, null), 'route job wait: gate 10 goal step (sync plan)');
  assert.equal(causeOf({ t: 0, wallMs: 400, taskObjects: 390 }, null, ['A.Run', 'B.Run', 'A.Run']), 'script: A.Run');
  assert.equal(causeOf({ t: 0, wallMs: 400, taskObjects: 390, tasks: [{ stage: 'taskObjects', name: 'FunctionTask>N.X.Run', ms: 300 }] }, null, ['A.Run']), 'script: FunctionTask>N.X.Run');
  assert.equal(causeOf({ t: 0, wallMs: 600, gcMark: 500 }, null), 'GC');
  const pl = syncPlans('route async: sync plan 84 ms, IC Plan, reason Los, entry nojob\nroute async: sync plan 1313 ms, IC Plan, reason NoStart, entry nojob');
  assert.equal(matchPlan(pl, 1250)?.reason, 'NoStart'); assert.equal(matchPlan(pl, 1250), null); assert.equal(matchPlan(pl, 300), null);
  // one real result folder, when the data is here: arms add up and every recorded hitch is placed or in a dropped second
  const real = 'clean-night-0.2.0-2026-10-21-bp-fb-play-onfirst';
  if (existsSync(PROFILE) && expandTags([real]).length) {
    const r = loadRun(real), on = armStats(r.arms.on), off = armStats(r.arms.off);
    const total = r.rows.reduce((x, y) => x + y.iters, 0);
    assert.ok(on.iters > 0 && off.iters > 0 && on.iters + off.iters < total, 'real arms');
    assert.ok(r.arms.on.hitches.length + r.arms.off.hitches.length <= r.hitches.length, 'real hitches');
    for (const x of [on, off]) assert.ok(x.counts.every((c, i) => i === 0 || c <= x.counts[i - 1]) && x.max >= x.p999.ms, 'real monotonic');
    console.log(`real ${real}: on ${on.iters} it, off ${off.iters} it of ${total}`);
  } else console.log('real folder not found (set TS3_REPO): fixture only');
  console.log('hitch-ab self-check ok');
}

if (resolve(process.argv[1] ?? '') === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2), opt = (k: string) => { const i = args.indexOf(k); return i < 0 ? undefined : args.splice(i, 2)[1]; };
  if (args.includes('--self-check')) selfCheck();
  else if (args.includes('--causes')) {
    args.splice(args.indexOf('--causes'), 1);
    const wh = opt('--wh'), arms = (opt('--arms') ?? 'off,all').split(',');
    console.log(causeReport(args, arms, wh));
  } else if (args.includes('--pool')) {
    const label = opt('--pool')!, arms = (opt('--arms') ?? 'off,all').split(',');
    if (opt('--wh')) console.log('--wh is not used by --pool any more: exclusion() decides (docs/161 §6)');
    console.log(`${HEAD}\n${poolReport(label, args, arms)}`);
  } else console.log(hitchReport(args));
}
