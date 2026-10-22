// Visible freezes and camera stutter from one profile run (docs/162). Reads only; never talks to the game.
//   node tools/harness/freeze-report.ts <tag> [<tag> ...] [--min 300] [--top 10]
//   node tools/harness/freeze-report.ts --self-check
// Inputs in probe-out/profile (profile-world.ts): <tag>-<secs>-freezes.jsonl (sim publish gaps >= 50 ms), -hitches.jsonl,
// -seconds.csv (stutter-profile.js, QPC ms), -frames.csv (frame-times.js, QPC + epoch ms), <tag>-nativelog.jsonl (sync-plan lines
// of ts3native.log stamped with epoch ms), <tag>-managed.jsonl (C# stacks, minutes 1-4 only, placed by stall-split.ts alignRun).
// Visible freeze = time between two FrameDb_PublishFrame calls (the renderer holds the newest frame until the next one). Camera
// stutter = presented frame time on the main thread. Real only (docs/161 §6, worst-hitches.ts exclusion): first minute, profiler
// edge, repro steps, samplers, agent calls and render-paced gaps are excluded and listed by reason; a noisy/cut/crashed run is
// marked INVALID. Each freeze >= --min ms gets worst-hitches.ts cause() of its longest iteration (class, lead bucket,
// longest route-job wait), the sync plan logged in it (reason) and the managed category sampled in it.
// Set TS3_REPO=<main checkout> when running from a git worktree.
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { baseWins, cause, exclAdd, exclTable, exclusion, runContext, type ExclRow, type RunCtx } from './worst-hitches.ts';
import { alignRun, category } from './stall-split.ts';

const ROOT = process.env.TS3_REPO ?? join(import.meta.dirname, '..', '..');
const PROFILE = join(ROOT, 'probe-out', 'profile');
const LOG_MS = 50;
// thresholds shared with hitch-ab.ts (keep the same lists there)
export const FREEZE_MS = [100, 300, 500, 1000, 2000], FRAME_MS = [50, 100, 300];

type R = Record<string, any>;
export type Freeze = { t0: number; t1: number; gapMs: number; prevGapMs: number; n: number; iters: number };
export type Frame = { epoch: number; q: number; ms: number; fg: number };
export type Run = { tag: string; secs: number; rows: R[]; hitches: R[]; freezes: Freeze[]; frames: Frame[]; nlog: { t: number; line: string }[]; managed: string[][]; ctx?: RunCtx };

// nearest-rank percentile when only the values >= LOG_MS are known: null = below LOG_MS
export function tailPct(tail: number[], total: number, p: number): number | null {
  if (!total) return null;
  const s = [...tail].sort((a, b) => a - b), i = Math.max(0, Math.ceil(p * total) - 1), lo = total - s.length;
  return i >= lo ? s[i - lo] : null;
}
const nearest = (xs: number[], p: number) => { const s = [...xs].sort((a, b) => a - b); return s.length ? s[Math.max(0, Math.ceil(p * s.length) - 1)] : NaN; };
const per10 = (xs: number[], mins: number, ths: number[], gt = false) => Object.fromEntries(ths.map(m => [m, mins ? xs.filter(x => gt ? x > m : x >= m).length * 10 / mins : 0]));

// the sync plan line (and its script stack) logged in a freeze; t = epoch ms stamped by profile-world within ~1 s after the write
export function syncPlans(nlog: Run['nlog']) {
  const out: { t: number; ms: number; ic: string; reason: string; entry: string; stack: string }[] = [];
  for (const { t, line } of nlog) {
    const m = /^route async: sync plan (\d+) ms, IC (\S+), reason (\S+), entry (\S+?),/.exec(line);
    if (m) out.push({ t, ms: Number(m[1]), ic: m[2], reason: m[3], entry: m[4], stack: '' });
    else if (out.length && /^route async: script stack/.test(line)) out[out.length - 1].stack ||= line.replace(/^.*?:\s*[^:]*:\s*/, '').split(' < ').slice(0, 3).join(' < ');
  }
  return out;
}

// Real vs excluded (worst-hitches.ts exclusion, docs/161 §6): seconds rows inside an excluded window (first minute, profiler
// edge, repro step, sampler, probe call) leave the minutes, publishes and frames; a gap is excluded by its own window, its row's,
// or as render-paced (no sim iteration >= 50 ms inside); counts, percentiles and causes are over real gaps only
export function analyze(r: Run, minMs = 300) {
  const ctx = r.ctx ?? { wins: baseWins(r.rows), foreground: false, invalid: null, offSrc: 'none' };
  const t0 = r.rows[0]?.t ?? r.freezes[0]?.t0 ?? 0;
  const rowWhy = r.rows.map((x, i) => exclusion({ a: i ? r.rows[i - 1].t : x.t - 1000, b: x.t }, ctx)?.why ?? null);
  const excl = new Map<string, ExclRow>(); rowWhy.forEach(w => w && exclAdd(excl, w, 0, 1));
  const rowOf = (t: number) => r.rows.findIndex(x => x.t >= t);
  const rows = r.rows.filter((_, i) => !rowWhy[i]), mins = rows.length / 60;
  const hasPub = rows.some(x => 'publishes' in x);
  let pubs = rows.reduce((s, x) => s + (x.publishes ?? 0), 0);
  const iters = rows.reduce((s, x) => s + (x.iters ?? 0), 0);
  // frames in excluded windows leave the frame stats too: the sampler windows also slow the main thread (render jobs the
  // suspended sim thread's pump runs, docs/41); counted apart by reason
  const frameExcl = new Map<string, ExclRow>();
  const frames = r.frames.filter(f => { const w = exclusion({ a: f.q - f.ms, b: f.q }, ctx)?.why; if (w) exclAdd(frameExcl, w, f.ms); return !w; }), fms = frames.map(f => f.ms);
  // epoch - QPC from the frame log (both stamped in the same call); without frames the sync-plan join is skipped
  const off = r.frames.length ? nearest(r.frames.map(f => f.epoch - f.q), 0.5) : NaN;
  const plans = syncPlans(r.nlog);
  const tl = new Map<number, R>(); for (const h of r.hitches) if (h.n !== undefined) tl.set(h.n, h);
  const ma = r.managed.length && r.rows.length > 30 ? alignRun(r.tag, r.managed, r.rows, r.hitches, r.secs) : null;
  const itersOf = (f: Freeze) => f.n !== undefined && tl.size ? Array.from({ length: f.iters + 1 }, (_, k) => tl.get(f.n - f.iters + k)).filter(Boolean) as R[]
    : r.hitches.filter(h => h.t - h.wallMs < f.t1 && h.t > f.t0); // older hitches without n: by time
  const fz = r.freezes.filter(f => {
    const ri = rowOf(f.t1), longest = Math.max(0, ...itersOf(f).map(h => h.wallMs));
    const why = exclusion({ a: f.t0, b: f.t1, gap: { longestIterMs: longest, iters: f.iters } }, ctx)?.why ?? (ri < 0 ? 'profiler edge' : rowWhy[ri]);
    if (!why) return true;
    exclAdd(excl, why, f.gapMs);
    if (ri >= 0 && !rowWhy[ri]) pubs--; // an excluded gap in a kept row leaves the publish count too
    return false;
  }), gaps = fz.map(f => f.gapMs);
  const detail = fz.filter(f => f.gapMs >= LOG_MS).map(f => {
    const its = itersOf(f), main = its.sort((a, b) => b.wallMs - a.wallMs)[0];
    const c = main ? cause(main as any, (main.t - t0) / 1000, null) : null;
    const plan = isNaN(off) ? null : plans.filter(p => p.t >= f.t0 + off && p.t <= f.t1 + off + 1500 && p.ms <= f.gapMs + 50).sort((a, b) => b.ms - a.ms)[0] ?? null;
    const mIdx = ma && ma.r >= 0.2 ? ma.times.flatMap((t, j) => t >= f.t0 && t <= f.t1 ? [j] : []) : [];
    const cats = new Map<string, number>(); for (const j of mIdx) cats.set(category(r.managed[j]), (cats.get(category(r.managed[j])) ?? 0) + 1);
    return { f, main, longestIterMs: main?.wallMs ?? 0, cls: c ? c.cls : `no iteration >= ${LOG_MS} ms (publish skipped)`, lead: c?.lead ?? '', wait: c?.wait ?? '', plans: c?.plans ?? '', tasks: c?.tasks ?? '', topTask: c?.topTask ?? '',
      plan, managed: [...cats].sort((a, b) => b[1] - a[1])[0]?.[0] ?? '' };
  });
  const big = detail.filter(d => d.f.gapMs >= minMs);
  const causes = new Map<string, typeof big>(); for (const d of big) causes.set(d.cls, [...(causes.get(d.cls) ?? []), d]);
  const over100 = detail.filter(d => d.f.gapMs >= 100);
  return {
    tag: r.tag, t0, mins, minMs, excl, frameExcl, invalid: ctx.invalid, foreground: ctx.foreground, freezes: per10(gaps, mins, FREEZE_MS), hasPub, pubs, iters,
    gap: { p99: hasPub ? tailPct(gaps, pubs, 0.99) : NaN, p999: hasPub ? tailPct(gaps, pubs, 0.999) : NaN, max: gaps.length ? Math.max(...gaps) : 0 },
    frames: { n: frames.length, fps: fms.length ? fms.length / (fms.reduce((a, b) => a + b, 0) / 1000) : 0, p99: nearest(fms, 0.99), p999: nearest(fms, 0.999), max: fms.length ? Math.max(...fms) : NaN,
      over: per10(fms, mins, FRAME_MS, true), focused: frames.length ? frames.filter(f => f.fg).length / frames.length : 0 },
    // gap vs iteration (docs/162 §2): how much longer the screen holds than the longest sim iteration inside
    vsIter: { n: over100.length, extraP50: nearest(over100.map(d => d.f.gapMs - d.longestIterMs), 0.5), extraP90: nearest(over100.map(d => d.f.gapMs - d.longestIterMs), 0.9),
      noLongIter: over100.filter(d => !d.main).length, multiIter: over100.filter(d => d.f.iters >= 2).length, prevGapP50: nearest(fz.map(f => f.prevGapMs), 0.5) },
    causes: [...causes].map(([cls, ds]) => {
      const top = (k: (d: typeof ds[number]) => string) => { const m = new Map<string, number>(); ds.forEach(d => { const v = k(d); if (v) m.set(v, (m.get(v) ?? 0) + 1); }); return [...m].sort((a, b) => b[1] - a[1]).slice(0, 2).map(([v, n]) => `${v} (${n})`).join('; '); };
      return { cls, n: ds.length, ms: ds.reduce((s, d) => s + d.f.gapMs, 0), med: nearest(ds.map(d => d.f.gapMs), 0.5), max: Math.max(...ds.map(d => d.f.gapMs)),
        lead: top(d => d.lead), wait: top(d => d.wait.replace(/ \d+ ms$/, '')), reason: top(d => d.plan ? `${d.plan.reason} ${d.plan.ic}` : ''), managed: top(d => d.managed), task: top(d => d.topTask) };
    }).sort((a, b) => b.ms - a.ms),
    worst: [...big].sort((a, b) => b.f.gapMs - a.f.gapMs),
    syncJoin: isNaN(off) ? 'no frames.csv: sync-plan join skipped' : `${plans.length} sync plan lines`, managedJoin: ma ? `managed r ${ma.r.toFixed(2)}` : 'no managed samples',
  };
}

const f0 = (x: number | null) => x === null ? `< ${LOG_MS}` : Number.isFinite(x) ? String(Math.round(x)) : '-';
const f1 = (x: number) => x.toFixed(1);
export function report(a: ReturnType<typeof analyze>, topN = 10) {
  const L = [`## ${a.tag} (${f1(a.mins)} real min)`, ''];
  if (a.invalid) L.push(`**RUN INVALID: ${a.invalid}** (numbers below shown for reading only; left out of pair means)`, '');
  L.push(`Visible Sim freezes (publish gaps) per 10 min: ${FREEZE_MS.map(m => `>= ${m} ms ${f1(a.freezes[m])}`).join(', ')}`);
  L.push(`Publish gap p99 ${f0(a.gap.p99)} / p99.9 ${f0(a.gap.p999)} / max ${f0(a.gap.max)} ms` + (a.hasPub ? ` (${a.pubs} publishes, ${a.iters} iterations, ${(a.pubs / Math.max(1, a.iters)).toFixed(2)} per iteration)` : ' (no publishes column: profiler older than docs/162, percentiles unknown)'));
  L.push(a.frames.n ? `Presented frames: ${a.frames.n} (${f1(a.frames.fps)} FPS, focused ${Math.round(100 * a.frames.focused)}%), p99 ${f0(a.frames.p99)} / p99.9 ${f0(a.frames.p999)} / max ${f0(a.frames.max)} ms; per 10 min ${FRAME_MS.map(m => `> ${m} ms ${f1(a.frames.over[m])}`).join(', ')}; excluded frames ${[...a.frameExcl].map(([k, x]) => `${k} ${x.n} (${x.n ? f1(x.n / (x.ms / 1000)) : '-'} FPS)`).join(', ') || 'none'}`
    : 'Presented frames: none (no frames.csv)');
  L.push(`Gap vs iteration (gaps >= 100 ms, ${a.vsIter.n}): gap - longest iteration inside p50 ${f0(a.vsIter.extraP50)} / p90 ${f0(a.vsIter.extraP90)} ms; no iteration >= ${LOG_MS} ms inside ${a.vsIter.noLongIter}; spanning >= 2 iteration boundaries ${a.vsIter.multiIter}; previous gap p50 ${f0(a.vsIter.prevGapP50)} ms (interpolation slack, docs/162 §2)`);
  L.push(`Joins: ${a.syncJoin}; ${a.managedJoin}; ForegroundRender ${a.foreground ? 'on' : 'off (gaps with no iteration >= 50 ms = render-paced)'}`, '');
  L.push(exclTable(a.excl, 'publish gaps'), '');
  L.push(`### Top causes, freezes >= ${a.minMs} ms`, '', '| Cause (longest iteration) | n | ms | median | max | lead bucket | longest route-job wait | sync plan reason | slowest script run | managed |', '|---|---|---|---|---|---|---|---|---|---|');
  for (const c of a.causes) L.push(`| ${c.cls} | ${c.n} | ${Math.round(c.ms)} | ${Math.round(c.med)} | ${Math.round(c.max)} | ${c.lead} | ${c.wait} | ${c.reason} | ${c.task} | ${c.managed} |`);
  L.push('', `### Worst ${topN}`, '', '| s | gap ms | iterations | longest iteration ms | cause | lead | wait | plans (n/ms) | sync plan | slowest script runs (ms) | managed |', '|---|---|---|---|---|---|---|---|---|---|---|');
  for (const d of a.worst.slice(0, topN)) L.push(`| ${Math.round((d.f.t1 - a.t0) / 1000)} | ${Math.round(d.f.gapMs)} | ${d.f.iters + 1} | ${Math.round(d.longestIterMs)} | ${d.cls} | ${d.lead} | ${d.wait} | ${d.plans} | ${d.plan ? `${d.plan.ms} ms ${d.plan.reason} ${d.plan.ic} ${d.plan.stack}` : ''} | ${d.tasks} | ${d.managed} |`);
  return L.join('\n');
}

const jsonl = (f: string) => existsSync(f) ? readFileSync(f, 'utf8').split('\n').filter(Boolean).flatMap(l => { try { return [JSON.parse(l)]; } catch { return []; } }) : [];
const csv = (f: string) => {
  if (!existsSync(f)) return [] as R[];
  const [head, ...ls] = readFileSync(f, 'utf8').trim().split(/\r?\n/), c = head.split(',');
  return ls.filter(Boolean).map(l => Object.fromEntries(l.split(',').map((v, i) => [c[i], Number(v)])));
};
export function load(tag: string): Run {
  const f = readdirSync(PROFILE).find(n => n.startsWith(`${tag}-`) && /^\d+-freezes\.jsonl$/.test(n.slice(tag.length + 1)));
  if (!f) throw new Error(`no ${tag}-<secs>-freezes.jsonl in ${PROFILE} (profiler older than docs/162, or set TS3_REPO from a worktree)`);
  const base = join(PROFILE, f.replace(/-freezes\.jsonl$/, '')), secs = Number(/-(\d+)-freezes/.exec(f)![1]), rows = csv(`${base}-seconds.csv`);
  const frames = csv(`${base}-frames.csv`).map(x => ({ epoch: x.epochMs, q: x.qpcMs, ms: x.frameMs, fg: x.fg })).filter(x => Number.isFinite(x.q) && Number.isFinite(x.ms));
  // the frame log stamps epoch and QPC in one call: the exact clock offset for the harness windows
  const ctx = runContext(tag, rows, secs, frames.length ? nearest(frames.map(x => x.epoch - x.q), 0.5) : NaN);
  return { tag, secs, rows, hitches: jsonl(`${base}-hitches.jsonl`), freezes: jsonl(`${base}-freezes.jsonl`), frames, ctx,
    nlog: jsonl(join(PROFILE, `${tag}-nativelog.jsonl`)), managed: jsonl(join(PROFILE, `${tag}-managed.jsonl`)) };
}

function selfCheck() {
  assert.equal(tailPct([60, 400], 1000, 0.99), null); // rank 990 of 1000 lies below the two logged gaps
  assert.equal(tailPct([60, 400], 1000, 0.999), 60); assert.equal(tailPct([60, 400], 1000, 1), 400); assert.equal(tailPct([], 0, 0.99), null);
  const sp = syncPlans([{ t: 5, line: 'route async: sync plan 84 ms, IC Plan, reason Los, entry nojob, route 2579B9B2, caller 41782227 (0 lines rate-limited before)' },
    { t: 5, line: 'route async: script stack of route 2579B9B2 (innermost first): A.B < C.D < E.F < G.H' }]);
  assert.deepEqual(sp, [{ t: 5, ms: 84, ic: 'Plan', reason: 'Los', entry: 'nojob', stack: 'A.B < C.D < E.F' }]);
  // 3 min run: rows every s from QPC 1000; epoch = QPC + 1e6. Freezes: one in the first minute (excluded), a 450 ms route freeze
  // over iterations 200-201 with a sync plan logged 0.6 s later, a 120 ms and a 60 ms gap with no long iteration (render-paced
  // unless ForegroundRender and >= 2 boundaries). Rows 60-179 are real (2.0 min; the last 2 s are the profiler edge)
  const rows = Array.from({ length: 182 }, (_, i) => ({ t: 1000 + i * 1000, iters: 40, publishes: 30 }));
  const run: Run = { tag: 'fx-bp', secs: 180, rows, managed: [],
    freezes: [{ t0: 10_000, t1: 10_900, gapMs: 900, prevGapMs: 30, n: 5, iters: 1 }, { t0: 100_000, t1: 100_450, gapMs: 450, prevGapMs: 33, n: 201, iters: 1 },
      { t0: 120_000, t1: 120_120, gapMs: 120, prevGapMs: 30, n: 300, iters: 2 }, { t0: 130_000, t1: 130_060, gapMs: 60, prevGapMs: 30, n: 400, iters: 0 }],
    hitches: [{ t: 100_430, wallMs: 440, n: 201, steps: 3, threaded: 420, route: 400, rtLock: 10, rtMaxMs: 10, rtMaxKey: '0x00760bff', byEntry: { Route_Plan: { n: 1, ms: 390 } },
        tasks: [{ stage: 'threaded', name: 'ScriptProxy>Sims3.Gameplay.Actors.Sim', ms: 395, to: 'A.DoRoute < B.Run' }] },
      { t: 99_990, wallMs: 20, n: 200 }],
    frames: [...Array.from({ length: 6000 }, (_, i) => ({ epoch: 1_000_000 + 61_000 + i * 16, q: 61_000 + i * 16, ms: 16, fg: 0 })), { epoch: 1_000_000 + 160_000, q: 160_000, ms: 350, fg: 0 }],
    nlog: [{ t: 1_000_000 + 101_050, line: 'route async: sync plan 390 ms, IC Plan, reason NoStart, entry own, route 1, caller 2 (0 lines rate-limited before)' },
      { t: 1_000_000 + 101_050, line: 'route async: sync plan 900 ms, IC Plan, reason Los, entry own, route 1, caller 2 (0 lines rate-limited before)' }] };
  const a = analyze(run, 300);
  assert.equal(a.mins, 2);
  assert.deepEqual(a.freezes, { 100: 5, 300: 5, 500: 0, 1000: 0, 2000: 0 }); // 1 real freeze in 2 min
  assert.equal(a.pubs, 30 * 120 - 2); assert.equal(a.gap.p99, null); assert.equal(a.gap.max, 450); // 1 real logged of 3598: p99 below 50 ms
  assert.deepEqual([...a.excl].map(([k, x]) => [k, x.n, x.ms, x.secs]), [['first minute', 1, 900, 60], ['profiler edge', 0, 0, 2], ['render-paced', 2, 180, 0]]);
  assert.equal(a.frames.max, 350); assert.equal(a.frames.over[300], 5); assert.equal(a.frames.over[50], 5);
  assert.equal(a.vsIter.n, 1); assert.equal(a.vsIter.noLongIter, 0); assert.equal(a.vsIter.multiIter, 0);
  // ForegroundRender=1: the 120 ms gap over 2 publish-less boundaries is sim-side and stays; a sampler window over 95-105 s
  // drops 10 rows and the 450 ms freeze with them
  const fg = analyze({ ...run, ctx: { wins: baseWins(rows), foreground: true, invalid: null, offSrc: 'x' } }, 300);
  assert.deepEqual(fg.freezes, { 100: 10, 300: 5, 500: 0, 1000: 0, 2000: 0 }); assert.equal(fg.excl.get('render-paced')!.n, 1);
  const sm = analyze({ ...run, ctx: { wins: [...baseWins(rows), { a: 95_000, b: 105_000, why: 'sampler', what: 'native' }], foreground: false, invalid: 'noisy machine (x)', offSrc: 'x' } }, 300);
  assert.equal(sm.mins, 110 / 60); assert.deepEqual([sm.excl.get('sampler')!.n, sm.excl.get('sampler')!.secs], [1, 10]); assert.equal(sm.gap.max, 0);
  assert.match(report(sm), /RUN INVALID: noisy machine/);
  assert.equal(sm.frameExcl.get('sampler')!.n, 625); assert.match(report(sm), /excluded frames .*sampler 625 \(62\.5 FPS\)/); // 10 s of 16 ms frames
  assert.equal(a.causes.length, 1); assert.equal(a.causes[0].cls, 'route search'); assert.equal(a.causes[0].lead, 'route (1)');
  assert.equal(a.causes[0].reason, 'NoStart Plan (1)'); // the 900 ms line is longer than the gap: not this freeze's plan
  assert.match(a.causes[0].wait, /^gate 10 goal step/);
  assert.equal(a.causes[0].task, 'ScriptProxy>Sims3.Gameplay.Actors.Sim (1)'); // task attribution (docs/166)
  const txt = report(a);
  assert.match(txt, /p99 < 50 \/ p99\.9 < 50 \/ max 450 ms/); assert.match(txt, /\| route search \| 1 \| 450 \|/); assert.match(txt, /\| ScriptProxy>Sims3\.Gameplay\.Actors\.Sim 395 \(yield A\.DoRoute\) \|/);
  console.log('freeze-report self-check ok');
}

if (resolve(process.argv[1] ?? '') === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2);
  if (args.includes('--self-check')) selfCheck();
  else {
    const opt = (k: string, d: string) => { const i = args.indexOf(k); return i < 0 ? d : args[i + 1]; };
    const tags = args.filter((x, i) => !x.startsWith('--') && !['--min', '--top'].includes(args[i - 1]));
    if (!tags.length) { console.error('usage: node tools/harness/freeze-report.ts <tag> [...] [--min 300] [--top 10] | --self-check'); process.exit(2); }
    console.log(tags.map(t => report(analyze(load(t), Number(opt('--min', '300'))), Number(opt('--top', '10')))).join('\n\n'));
  }
}
