// Switch evidence (rules-to-code L5): does a switch have proof (a PASS run) on a build, and does that proof still count.
//   node tools/switch-evidence.ts judge <feature> --queue <name|results.md|jsonl> --build <builds.json name> [--runs file.json] [--write]
//   node tools/switch-evidence.ts carry <feature> --to <rev> [--from <build name|rev>] [--write]
//   node tools/switch-evidence.ts sync [--write]            verified-switches.json status from the records (never downgrades, never touches blocked)
//   node tools/switch-evidence.ts check [--strict] [--diff <base>..<head>]
//   node tools/switch-evidence.ts --self-test
// Gain kinds (feature map tools/harness/feature-repros.json, field "gain"; design .claude/rules-to-code-design-1221.md item A):
//   counter {counter: "name>=N,name<=0", min, offZero}  every on-run meets it, off-runs have the >= counters at 0
//   crash   {repro, cleanRuns=2}                         repro fails with the switch off at least once, passes cleanRuns times on
//   memory  {metric, minDelta | floor:"auto"}            ABBA pairs {on,off} in the metric (lower is better), >=2 pairs, same sign, beyond the floor
//   timing  {metric, minDeltaPct}                        same, in percent of the off median
//   offload {metric, maxLossPct=2}                       no loss above maxLossPct, and runs.moved true (the proof counter shows the work moved)
//   none    {why}                                        never auto proven
// Numbers for counter/crash/memory/timing come from `--runs file.json`: {"runs":[{"arm":"on|off","counters":{},"result":"pass|fail|crash"}],
// "pairs":[{"on":n,"off":n}],"moved":true}; the queue itself must be all PASS (verdict.ts, not HOLLOW). Records go to docs/data/evidence/<feature>.json.
// check: FAIL = map feature without gain, verified-switches id without map feature, default-off tunable that is neither mapped nor in
// docs/data/evidence/uncovered-baseline.json (ratchet), verified status with a not-proven record. WARN = incomplete gain, verified without record.
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import assert from 'node:assert/strict';
import { changedFeatures, changedLines, type Feature, type FeatureMap } from './release-check.ts';

const ROOT = resolve(import.meta.dirname, '..');
const MAP = join(ROOT, 'tools', 'harness', 'feature-repros.json');
const VERIFIED = join(ROOT, 'docs', 'data', 'verified-switches.json');
const EVDIR = join(ROOT, 'docs', 'data', 'evidence');
const BASELINE = join(EVDIR, 'uncovered-baseline.json');
const git = (...a: string[]) => execFileSync('git', ['-C', ROOT, ...a], { windowsHide: true, encoding: 'utf8', maxBuffer: 256 << 20 });

export type Gain = { kind: 'counter' | 'crash' | 'memory' | 'timing' | 'offload' | 'none'; counter?: string; min?: number; offZero?: boolean; repro?: string;
  cleanRuns?: number; metric?: string; minDelta?: number; floor?: string; minDeltaPct?: number; maxLossPct?: number; why?: string; inferred?: boolean };
export type Run = { arm: 'on' | 'off'; counters?: Record<string, number>; result?: 'pass' | 'fail' | 'crash' };
export type Runs = { runs?: Run[]; pairs?: { on: number; off: number }[]; moved?: boolean };
export type Carried = { from: string; to: string; at: string; check: string };
export type Record_ = { feature: string; kind: string; result: 'proven' | 'not-proven' | 'hollow'; why: string; build?: string; commit?: string; queue?: string; time: string; numbers?: unknown; carried?: Carried[] };

// ---------------------------------------------------------------- gain declaration
const NEED: Record<Gain['kind'], string[]> = { counter: ['counter'], crash: ['repro'], memory: ['metric'], timing: ['metric'], offload: ['metric'], none: ['why'] };
export function gainProblems(g: Gain | undefined): string[] {
  if (!g) return ['no gain'];
  if (!NEED[g.kind]) return [`unknown gain kind ${g.kind}`];
  return NEED[g.kind].filter(k => !(g as any)[k]).map(k => `gain.${k} missing`);
}

// ---------------------------------------------------------------- judges (pure)
const median = (a: number[]) => { const s = [...a].sort((x, y) => x - y), m = s.length >> 1; return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2; };
export function evalRequire(expr: string, c: Record<string, number>, n = 1): { ok: boolean; zeroable: string[] } {
  let ok = true; const zeroable: string[] = [];
  for (const cl of expr.replace(/\{n\}/g, String(n)).split(',')) {
    const m = /^\s*(\w+)\s*(>=|<=|==|>|<)\s*(-?\d+(?:\.\d+)?)\s*$/.exec(cl);
    if (!m) throw new Error(`bad counter clause "${cl}"`);
    const v = c[m[1]] ?? 0, x = Number(m[3]);
    if (m[2] === '>=') zeroable.push(m[1]);
    if (!(m[2] === '>=' ? v >= x : m[2] === '<=' ? v <= x : m[2] === '==' ? v === x : m[2] === '>' ? v > x : v < x)) ok = false;
  }
  return { ok, zeroable };
}
export type Judged = { result: 'proven' | 'not-proven'; why: string };
export function judgeGain(g: Gain, r: Runs): Judged {
  const bad = gainProblems(g); if (bad.length) return { result: 'not-proven', why: `gain incomplete: ${bad.join(', ')}` };
  const no = (why: string): Judged => ({ result: 'not-proven', why });
  if (g.kind === 'none') return no(`gain kind none: ${g.why}`);
  if (g.kind === 'counter') {
    const on = (r.runs ?? []).filter(x => x.arm === 'on'), off = (r.runs ?? []).filter(x => x.arm === 'off');
    if (!on.length) return no('no on-run');
    for (const x of on) if (!evalRequire(g.counter!, x.counters ?? {}, g.min ?? 1).ok) return no(`on-run misses ${g.counter}`);
    if (g.offZero) for (const x of off) { const { zeroable } = evalRequire(g.counter!, x.counters ?? {}, g.min ?? 1); if (zeroable.some(k => (x.counters?.[k] ?? 0) !== 0)) return no('off-run counter not 0'); }
    return { result: 'proven', why: `${on.length} on-runs meet ${g.counter}` };
  }
  if (g.kind === 'crash') {
    const on = (r.runs ?? []).filter(x => x.arm === 'on'), off = (r.runs ?? []).filter(x => x.arm === 'off'), need = g.cleanRuns ?? 2;
    if (!off.some(x => x.result !== 'pass')) return no('repro never failed with the switch off (no proof it bites)');
    if (on.length < need || on.some(x => x.result !== 'pass')) return no(`need ${need} clean on-runs, all pass`);
    return { result: 'proven', why: `off fails, ${on.length} clean on-runs` };
  }
  const pairs = r.pairs ?? [];
  if (pairs.length < 2) return no('need at least 2 ABBA pairs');
  const d = pairs.map(p => p.on - p.off), offs = pairs.map(p => p.off), spread = Math.max(...offs) - Math.min(...offs), md = median(d);
  if (g.kind === 'offload') {
    if (!r.moved) return no('proof counter does not show the work moved');
    const loss = (md / median(offs)) * 100;
    return loss <= (g.maxLossPct ?? 2) ? { result: 'proven', why: `loss ${loss.toFixed(2)}% <= ${g.maxLossPct ?? 2}%` } : no(`loss ${loss.toFixed(2)}% above ${g.maxLossPct ?? 2}%`);
  }
  if (!d.every(x => x < 0)) return no('pairs do not all improve (same sign needed)');
  const floor = g.kind === 'memory' ? (g.minDelta ?? (g.floor === 'auto' ? 2 * spread : undefined)) : (g.minDeltaPct ?? 0) * median(offs) / 100 || 2 * spread;
  if (floor === undefined) return no('memory gain needs minDelta or floor:auto');
  return -md > floor ? { result: 'proven', why: `median delta ${md.toFixed(2)} beyond floor ${floor.toFixed(2)}` } : no(`median delta ${md.toFixed(2)} within floor ${floor.toFixed(2)}`);
}

// ---------------------------------------------------------------- store
export const loadMap = (): FeatureMap => JSON.parse(readFileSync(MAP, 'utf8'));
export const recPath = (f: string, dir = EVDIR) => join(dir, `${f}.json`);
export function loadRecord(f: string, dir = EVDIR): Record_ | undefined { const p = recPath(f, dir); return existsSync(p) ? JSON.parse(readFileSync(p, 'utf8')) : undefined; }
function saveRecord(r: Record_, dir = EVDIR) { mkdirSync(dir, { recursive: true }); writeFileSync(recPath(r.feature, dir), JSON.stringify(r, null, 2) + '\n'); }
const buildOf = (name: string) => (JSON.parse(readFileSync(join(ROOT, 'docs', 'data', 'builds.json'), 'utf8')).builds as any[]).find(b => b.name === name);

// ---------------------------------------------------------------- carry (item B)
export type CarryIn = { map: FeatureMap; feature: string; files: string[]; added: string[]; sharedLines: string[]; depFiles: string[]; sameCommit?: boolean; sameDigest?: boolean };
export type CarryOut = { verdict: 'CARRY' | 'CARRIED-WITH-DEP-CHANGE' | 'NO-CARRY'; why: string };
export function carryCheck(i: CarryIn): CarryOut {
  const f = i.map.features[i.feature];
  if (!f) return { verdict: 'NO-CARRY', why: 'no map entry (fail closed)' };
  if (gainProblems(f.gain as Gain | undefined).includes('no gain')) return { verdict: 'NO-CARRY', why: 'no gain declaration (fail closed)' };
  if (i.sameCommit) return { verdict: 'CARRY', why: 'same commit' };
  if (i.sameDigest && !f.native?.length && f.paths.every(p => p.startsWith('mods/ts3fixes/'))) return { verdict: 'CARRY', why: 'same ts3fixes srcDigest' };
  const hit = changedFeatures(i.map, i.files, i.sharedLines).get(i.feature);
  if (hit) return { verdict: 'NO-CARRY', why: `changed: ${hit}` };
  const stems = f.paths.map(p => p.replace(/\.[^./]+$/, ''));
  const add = i.added.filter(a => stems.some(s => a.startsWith(s)));
  if (add.length) return { verdict: 'NO-CARRY', why: `added: ${add.join(', ')}` };
  const dep = i.depFiles.filter(d => ((f as any).deps ?? []).includes(d));
  if (dep.length) return { verdict: 'CARRIED-WITH-DEP-CHANGE', why: `dep changed: ${dep.join(', ')} (one smoke job needed)` };
  return { verdict: 'CARRY', why: 'paths 0 lines, shared 0 matching lines, nothing added' };
}
function resolveRevOrBuild(x: string): { rev: string; digest?: string; name: string } {
  const b = buildOf(x);
  if (b) { if (!b.commit) throw new Error(`build ${x} has no commit`); return { rev: b.commit, digest: b.srcDigest, name: x }; }
  return { rev: x, name: x };
}
export function carryRange(map: FeatureMap, feature: string, from: string, to: string): CarryOut {
  const a = resolveRevOrBuild(from), b = resolveRevOrBuild(to), A = git('rev-parse', a.rev).trim(), B = git('rev-parse', b.rev).trim();
  const range = `${A}..${B}`, files = git('diff', '--name-only', range).split('\n').filter(Boolean);
  const added = git('diff', '--name-only', '--diff-filter=A', range).split('\n').filter(Boolean);
  const sharedLines = changedLines(git('diff', '-U0', range, '--', ...map.shared));
  return carryCheck({ map, feature, files, added, sharedLines, depFiles: files, sameCommit: A === B, sameDigest: !!a.digest && a.digest === b.digest });
}

// ---------------------------------------------------------------- check
export type Finding = { level: 'FAIL' | 'WARN'; msg: string };
export function checkAll(o: { map: FeatureMap; verified: any[]; records: Record<string, Record_ | undefined>; defaultOff: string[]; baseline: string[] }): Finding[] {
  const out: Finding[] = [], F = (msg: string) => out.push({ level: 'FAIL', msg }), W = (msg: string) => out.push({ level: 'WARN', msg });
  for (const [id, f] of Object.entries(o.map.features)) {
    const p = gainProblems(f.gain as Gain | undefined);
    if (p.includes('no gain')) F(`feature ${id}: no gain declaration`); else if (p.length) W(`feature ${id}: ${p.join(', ')}`);
  }
  for (const s of o.verified) {
    if (!o.map.features[s.id]) { F(`verified-switches id ${s.id}: no feature map entry`); continue; }
    const r = o.records[s.id];
    if (s.status === 'verified') { if (!r) W(`${s.id}: verified with legacy evidence only (no record)`); else if (r.result !== 'proven') F(`${s.id}: status verified but record is ${r.result}`); }
  }
  const mapped = new Set<string>();
  for (const f of Object.values(o.map.features)) { for (const t of f.on?.tuning ?? []) mapped.add(t); for (const t of (f.match ?? '').match(/\bk[A-Z]\w*/g) ?? []) mapped.add(t); }
  for (const k of o.defaultOff) if (!mapped.has(k) && !o.baseline.includes(k)) F(`default-off switch ${k}: no feature map entry with a gain (add one, do not extend the baseline)`);
  return out;
}
export const defaultOffTunables = (inst: string) => [...inst.matchAll(/\[Tunable\]\s*public static bool (k\w+)\s*=\s*false;/g)].map(m => m[1]);

// contributor check (I1): switches a diff adds
export function addedSwitches(instDiff: string, iniDiff: string): string[] {
  const t = [...instDiff.matchAll(/^\+.*\[Tunable\]\s*public static bool (k\w+)\s*=\s*(?:true|false);/gm)].map(m => m[1]);
  const k = [...iniDiff.matchAll(/^\+\s*(\w+)\s*=/gm)].map(m => m[1]);
  return [...t, ...k];
}
export function diffNeeds(map: FeatureMap, names: string[], records: Record<string, Record_ | undefined>): string[] {
  const out: string[] = [];
  for (const n of names) {
    const hit = Object.entries(map.features).find(([, f]) => (f.on?.tuning ?? []).includes(n) || (f.match ?? '').split('|').some(p => p === n || new RegExp(p).test(`+${n}=`)));
    if (!hit) { out.push(`${n}: no feature map entry with a gain`); continue; }
    const r = records[hit[0]];
    if (!r || r.result !== 'proven') out.push(`${n} (${hit[0]}): no proven record; returned OFF, bring counters and a repro run`);
  }
  return out;
}

// ---------------------------------------------------------------- cli
function records(map: FeatureMap) { return Object.fromEntries(Object.keys(map.features).map(f => [f, loadRecord(f)])); }
function arg(a: string[], k: string) { const i = a.indexOf(k); return i >= 0 ? a[i + 1] : undefined; }
async function main(a: string[]) {
  const cmd = a[0], map = loadMap();
  if (cmd === 'check') {
    const verified = JSON.parse(readFileSync(VERIFIED, 'utf8')).switches;
    const inst = readFileSync(join(ROOT, 'mods/ts3fixes/src/Instantiator.cs'), 'utf8');
    const baseline: string[] = existsSync(BASELINE) ? JSON.parse(readFileSync(BASELINE, 'utf8')).names : [];
    if (a.includes('--write-baseline')) {   // one-time ratchet seed: every default-off tunable not mapped yet; the list may only shrink
      const f0 = checkAll({ map, verified, records: {}, defaultOff: defaultOffTunables(inst), baseline: [] });
      const names = f0.flatMap(x => /^default-off switch (k\w+):/.exec(x.msg)?.[1] ?? []);
      mkdirSync(EVDIR, { recursive: true }); writeFileSync(BASELINE, JSON.stringify({ about: 'default-off tunables with no feature map gain yet (L5 ratchet): remove names as they get a map entry, never add', names }, null, 1) + '\n');
      console.log(`baseline: ${names.length} names`); return;
    }
    const f = checkAll({ map, verified, records: records(map), defaultOff: defaultOffTunables(inst), baseline });
    const diff = arg(a, '--diff');
    if (diff) {
      const need = diffNeeds(map, addedSwitches(git('diff', '-U0', diff, '--', 'mods/ts3fixes/src/Instantiator.cs'), git('diff', '-U0', diff, '--', 'native/ts3native/ts3native.ini')), records(map));
      for (const n of need) f.push({ level: 'FAIL', msg: `diff ${diff}: ${n}` });
    }
    for (const x of f) console.log(`${x.level} ${x.msg}`);
    const fails = f.filter(x => x.level === 'FAIL').length;
    console.log(`switch-evidence check: ${fails} FAIL, ${f.length - fails} WARN`);
    process.exit(fails || (a.includes('--strict') && f.length) ? 1 : 0);
  }
  if (cmd === 'judge') {
    const feat = a[1], f = map.features[feat], q = arg(a, '--queue'), build = arg(a, '--build');
    if (!f || !q || !build) { console.error('usage: judge <feature> --queue <q> --build <name> [--runs file.json] [--write]'); process.exit(2); }
    const v = await import('./harness/verdict.ts'), r = v.resolve3(q), jobs = r.queues.flatMap(x => v.verdictQueue(x.name, x.jsonl, x.queueJson, x.problem));
    const runs: Runs = arg(a, '--runs') ? JSON.parse(readFileSync(arg(a, '--runs')!, 'utf8')) : {};
    const hollow = jobs.some(j => j.kind === 'HOLLOW' || j.kind === 'VOID'), notPass = jobs.filter(j => j.kind !== 'PASS');
    const j: Judged = !jobs.length ? { result: 'not-proven', why: 'no jobs' } : hollow ? { result: 'not-proven', why: 'HOLLOW/VOID jobs' } : notPass.length ? { result: 'not-proven', why: `${notPass.length} job(s) not PASS` } : judgeGain(f.gain as Gain, runs);
    const rec: Record_ = { feature: feat, kind: (f.gain as Gain)?.kind, result: hollow ? 'hollow' : j.result, why: j.why, build, commit: buildOf(build)?.commit, queue: q, time: new Date().toISOString(), numbers: runs };
    console.log(JSON.stringify(rec, null, 1)); if (a.includes('--write')) saveRecord(rec);
    process.exit(0);
  }
  if (cmd === 'carry') {
    const feat = a[1], to = arg(a, '--to'), rec = loadRecord(feat), from = arg(a, '--from') ?? rec?.build;
    if (!to || !from) { console.error('usage: carry <feature> --to <rev> [--from <build|rev>] (no record: --from needed)'); process.exit(2); }
    if (!rec || rec.result !== 'proven') { console.log(`NO-CARRY ${feat}: ${rec ? `record is ${rec.result}` : 'no proven record'}`); process.exit(1); }
    const c = carryRange(map, feat, from, to); console.log(`${c.verdict} ${feat}: ${c.why}${c.verdict === 'CARRY' && !(map.features[feat] as any)?.deps ? ' (WARN: feature has no deps list, helper changes are not seen)' : ''}`);
    if (c.verdict !== 'NO-CARRY' && rec && a.includes('--write')) { rec.carried = [...(rec.carried ?? []), { from, to, at: new Date().toISOString(), check: c.why }]; saveRecord(rec); }
    process.exit(c.verdict === 'NO-CARRY' ? 1 : 0);
  }
  if (cmd === 'sync') {
    const doc = JSON.parse(readFileSync(VERIFIED, 'utf8')); let n = 0;
    for (const s of doc.switches) {
      const rec = loadRecord(s.id); if (!rec || rec.result !== 'proven' || s.status === 'blocked' || s.status === 'verified') continue;
      if (!rec.build && !rec.commit) { console.log(`${s.id}: record has no build or commit, cannot carry`); continue; }
      const c = carryRange(map, s.id, rec.build ?? rec.commit!, 'HEAD');
      console.log(`${s.id}: ${s.status} -> ${c.verdict === 'CARRY' ? 'verified' : 'unverified'} (${c.why})`);
      if (c.verdict === 'CARRY') { s.status = 'verified'; n++; }
    }
    if (a.includes('--write') && n) writeFileSync(VERIFIED, JSON.stringify(doc, null, 2) + '\n');
    console.log(`sync: ${n} to verified${a.includes('--write') ? ' (written)' : ' (dry run)'}`);
    return;
  }
  console.error('usage: switch-evidence.ts judge|carry|sync|check | --self-test'); process.exit(2);
}

// ---------------------------------------------------------------- self-test
function selfTest() {
  const ab = (on: number[], off: number[]) => ({ pairs: on.map((o, i) => ({ on: o, off: off[i] })) });
  // counter
  const c: Gain = { kind: 'counter', counter: 'asyncStarted>=20,fails<=0', offZero: true };
  const on = (x: Record<string, number>): Run => ({ arm: 'on', counters: x }), off = (x: Record<string, number>): Run => ({ arm: 'off', counters: x });
  assert.equal(judgeGain(c, { runs: [on({ asyncStarted: 25 }), off({})] }).result, 'proven');
  assert.equal(judgeGain(c, { runs: [on({ asyncStarted: 19 })] }).result, 'not-proven');          // mutant: >= off by one
  assert.equal(judgeGain(c, { runs: [on({ asyncStarted: 25, fails: 1 })] }).result, 'not-proven');
  assert.equal(judgeGain(c, { runs: [on({ asyncStarted: 25 }), off({ asyncStarted: 3 })] }).result, 'not-proven');   // offZero
  assert.equal(judgeGain(c, { runs: [off({})] }).result, 'not-proven');                             // no on-run
  assert.equal(judgeGain({ kind: 'counter', counter: 'saveCount>={n}', min: 3 }, { runs: [on({ saveCount: 3 })] }).result, 'proven');
  assert.throws(() => evalRequire('bad', {}));
  // crash
  const cr: Gain = { kind: 'crash', repro: 'r1' }, run = (arm: 'on' | 'off', result: Run['result']): Run => ({ arm, result });
  assert.equal(judgeGain(cr, { runs: [run('off', 'crash'), run('on', 'pass'), run('on', 'pass')] }).result, 'proven');
  assert.equal(judgeGain(cr, { runs: [run('off', 'pass'), run('on', 'pass'), run('on', 'pass')] }).result, 'not-proven');   // never bit
  assert.equal(judgeGain(cr, { runs: [run('off', 'crash'), run('on', 'pass')] }).result, 'not-proven');                      // too few
  assert.equal(judgeGain(cr, { runs: [run('off', 'fail'), run('on', 'pass'), run('on', 'fail')] }).result, 'not-proven');
  // memory / timing / offload
  const m: Gain = { kind: 'memory', metric: 'memAtLoad', floor: 'auto' };
  assert.equal(judgeGain(m, ab([90, 91, 90], [100, 101, 100])).result, 'proven');
  assert.equal(judgeGain(m, ab([99, 100], [100, 101])).result, 'not-proven');                      // inside 2x spread
  assert.equal(judgeGain(m, ab([90, 102], [100, 101])).result, 'not-proven');                      // sign flips
  assert.equal(judgeGain(m, ab([90], [100])).result, 'not-proven');                                // one pair
  assert.equal(judgeGain({ kind: 'memory', metric: 'x' }, ab([90, 91], [100, 100])).result, 'not-proven');   // no floor
  assert.equal(judgeGain({ kind: 'timing', metric: 'ms', minDeltaPct: 5 }, ab([90, 91], [100, 100])).result, 'proven');
  assert.equal(judgeGain({ kind: 'timing', metric: 'ms', minDeltaPct: 5 }, ab([97, 97], [100, 100])).result, 'not-proven');
  const o: Gain = { kind: 'offload', metric: 'ms' };
  assert.equal(judgeGain(o, { ...ab([101, 101], [100, 100]), moved: true }).result, 'proven');
  assert.equal(judgeGain(o, { ...ab([103, 103], [100, 100]), moved: true }).result, 'not-proven');
  assert.equal(judgeGain(o, ab([100, 100], [100, 100])).result, 'not-proven');                     // did not move
  assert.equal(judgeGain({ kind: 'none', why: 'x' }, {}).result, 'not-proven');
  assert.equal(judgeGain({ kind: 'timing' }, ab([1, 1], [9, 9])).result, 'not-proven');            // incomplete gain
  assert.deepEqual(gainProblems(undefined), ['no gain']);
  assert.deepEqual(gainProblems({ kind: 'crash' }), ['gain.repro missing']);
  // carry
  const map: FeatureMap = { releases: {}, shared: ['a/shared.cs'], groups: {}, features: {
    x: { what: 'x', paths: ['n/x.cpp'], match: 'kX\\b', rare: [], gain: { kind: 'counter', counter: 'c>=1' }, deps: ['n/helper.cpp'] } as any,
    nog: { what: 'n', paths: ['n/y.cpp'], rare: [] } as any,
    fx: { what: 'f', paths: ['mods/ts3fixes/src/F.cs'], match: 'kF', rare: [], gain: { kind: 'counter', counter: 'c>=1' } } as any } };
  const ci = (o: Partial<CarryIn>): CarryIn => ({ map, feature: 'x', files: [], added: [], sharedLines: [], depFiles: [], ...o });
  assert.equal(carryCheck(ci({})).verdict, 'CARRY');
  assert.equal(carryCheck(ci({ files: ['n/x.cpp'] })).verdict, 'NO-CARRY');
  assert.equal(carryCheck(ci({ files: ['n/other.cpp'], sharedLines: ['+ int kY;'] })).verdict, 'CARRY');
  assert.equal(carryCheck(ci({ sharedLines: ['+ bool kX = 1;'] })).verdict, 'NO-CARRY');
  assert.equal(carryCheck(ci({ added: ['n/x2.cpp'] })).verdict, 'NO-CARRY');                       // something added next to it
  assert.equal(carryCheck(ci({ files: ['n/helper.cpp'], depFiles: ['n/helper.cpp'] })).verdict, 'CARRIED-WITH-DEP-CHANGE');
  assert.equal(carryCheck(ci({ feature: 'nog' })).verdict, 'NO-CARRY');                            // no gain = fail closed
  assert.equal(carryCheck(ci({ feature: 'missing' })).verdict, 'NO-CARRY');
  assert.equal(carryCheck(ci({ files: ['n/x.cpp'], sameCommit: true })).verdict, 'CARRY');
  assert.equal(carryCheck(ci({ feature: 'fx', files: ['mods/ts3fixes/src/F.cs'], sameDigest: true })).verdict, 'CARRY');
  assert.equal(carryCheck(ci({ files: ['n/x.cpp'], sameDigest: true })).verdict, 'NO-CARRY');      // digest only covers pure ts3fixes features
  // check
  const rec = (result: Record_['result']): Record_ => ({ feature: 'x', kind: 'counter', result, why: '', time: '' });
  const chk = (o: any) => checkAll({ map, verified: [], records: {}, defaultOff: [], baseline: [], ...o });
  assert.ok(chk({}).some(f => f.level === 'FAIL' && /nog: no gain/.test(f.msg)));
  assert.ok(chk({ verified: [{ id: 'zz', status: 'unverified' }] }).some(f => /zz: no feature map/.test(f.msg)));
  assert.ok(chk({ verified: [{ id: 'x', status: 'verified' }] }).some(f => f.level === 'WARN' && /legacy/.test(f.msg)));
  assert.ok(chk({ verified: [{ id: 'x', status: 'verified' }], records: { x: rec('not-proven') } }).some(f => f.level === 'FAIL' && /record is not-proven/.test(f.msg)));
  assert.ok(!chk({ verified: [{ id: 'x', status: 'verified' }], records: { x: rec('proven') } }).some(f => /x:/.test(f.msg)));
  assert.ok(chk({ defaultOff: ['kNew'] }).some(f => f.level === 'FAIL' && /kNew/.test(f.msg)));
  assert.ok(!chk({ defaultOff: ['kNew'], baseline: ['kNew'] }).some(f => /kNew/.test(f.msg)));
  assert.ok(!chk({ defaultOff: ['kX'] }).some(f => /kX/.test(f.msg)));                            // covered through match
  assert.deepEqual(defaultOffTunables('[Tunable] public static bool kA = false;\n[Tunable] public static bool kB = true;'), ['kA']);
  // contributor diff
  assert.deepEqual(addedSwitches('+  [Tunable] public static bool kNew = false;\n-  [Tunable] public static bool kOld = false;', '+Foo=1\n-Bar=0'), ['kNew', 'Foo']);
  assert.equal(diffNeeds(map, ['kNew'], {}).length, 1);
  assert.match(diffNeeds(map, ['kX'], {})[0], /returned OFF/);
  assert.equal(diffNeeds(map, ['kX'], { x: rec('proven') }).length, 0);
  console.log('switch-evidence self-test ok');
}

if (import.meta.main) { const a = process.argv.slice(2); if (a.includes('--self-test') || a.includes('--self-check')) selfTest(); else main(a); }
