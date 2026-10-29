// Mono cost report (PLAN.md "Mono goal 2026-10-29"; queue tools/harness/queues/mono-cost.json): per run, what the Mono script
// engine costs the sim thread, and with [MonoThread] / [AutShadow] on, what the worker and the shadow scorer add. Reads only.
//   node tools/harness/mono-cost-report.ts [probe-out/queue/<queue>-<date>.jsonl | <tag> ...] [--minutes 10]
//     default: the newest probe-out/queue/mono-cost-*.jsonl; a bare tag reads probe-out/queue/<tag>-native.json (no ts3fixes
//     counters) and assumes --minutes for the window
//   node tools/harness/mono-cost-report.ts --self-check
// Sources: sim-budget-report.ts analyze() on the profile files (Mono bucket, managed-sample owners, GC); the queue's /native
// dump {before, after}: ts3native_mtprobe (v4) and ts3native_autshadow (v5) deltas over the play window; ts3fixes autshadow_a0..a5
// (Mode R classes, docs/122 §5) from the queue row's fixActivity. Counter rates use the profile length as the window [inferred
// window]: /native has no clock. Set TS3_REPO=<main checkout> when running from a git worktree.
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { analyze, load, type Run } from './sim-budget-report.ts';

const ROOT = process.env.TS3_REPO ?? join(import.meta.dirname, '..', '..');
const QUEUE = join(ROOT, 'probe-out', 'queue');
export const STOP_MS = 5; // PLAN.md stop rule: the shadow worker alone adds >= ~5 ms/s of sim cost -> no apply step

type Budget = ReturnType<typeof analyze>;
export type Input = { tag: string; minutes: number; budget?: Budget; budgetWhy?: string; native?: { before?: any; after?: any };
  fix?: Record<string, { before?: number; after?: number }> };

const NA = 'n/a';
const f1 = (x: number) => x.toFixed(1);
// delta of one counter in a /native block; undefined when the block or the field is absent
function d(nat: Input['native'], block: string, k: string): number | undefined {
  const a = nat?.after?.[block]?.[k], b = nat?.before?.[block]?.[k];
  return typeof a === 'number' ? a - (typeof b === 'number' ? b : 0) : undefined;
}
const fx = (i: Input, k: string) => { const c = i.fix?.[k]; return typeof c?.after === 'number' ? c.after - (c.before ?? 0) : undefined; };

export function costLines(i: Input): string[] {
  const secs = i.minutes * 60, perS = (us: number | undefined) => us === undefined ? NA : `${f1(us / 1000 / secs)} ms/s`;
  const L: string[] = [`### ${i.tag}`, ''];
  // 1. Mono interpreter and GC on the sim thread (sim-budget)
  const b = i.budget?.secs ? i.budget : undefined;
  if (b) {
    L.push(`- Mono interpreter (sim thread): ${f1(b.ms['Mono script'])} ms/s [inferred split of measured stage timers, ${b.samples.monoN} managed samples]; top owners: ${b.contrib['Mono script']}`,
      `- ICs under script: ${f1(b.ms['ICs (native under script)'])} ms/s [inferred split]; top: ${b.contrib['ICs (native under script)']}`,
      `- GC (mark + finalizers): ${f1(b.ms['GC + finalizers'])} ms/s [measured]; ${b.contrib['GC + finalizers']}`,
      `- run: ${b.secs} s kept, ${f1(b.its)} it/s, ${b.hitches} frames >= 300 ms`);
  } else L.push(`- Mono interpreter: ${NA}; GC: ${NA} (${i.budgetWhy ?? (i.budget ? 'no second rows kept: profile without stage columns or under 61 s' : 'no profile files')})`);
  const N = i.native;
  // 2. ledger probe (autledger.cpp): ticks and meta-scope wall
  const ticks = d(N, 'autshadow', 'lgTicks') ?? (N?.after?.autshadow?.ledger ? N.after.autshadow.ledger.ticks - (N.before?.autshadow?.ledger?.ticks ?? 0) : undefined);
  const scopeUs = N?.after?.autshadow?.ledger ? N.after.autshadow.ledger.scopeUs - (N.before?.autshadow?.ledger?.scopeUs ?? 0) : undefined;
  if (N?.after?.autshadow?.ledger?.on & 1) L.push(`- ledger: ${ticks ?? NA} Simulate ticks [measured]${ticks === 0 ? ' (0 = loop-back hook did not fire: FAIL)' : ''}, meta scopes wall ${perS(scopeUs)} [measured, includes yielded B13 sleep]`);
  // 3. [MonoThread] worker + GC lock
  const mt = N?.after?.mtprobe;
  const starts = d(N, 'mtprobe', 'workerStarts'), runUs = d(N, 'mtprobe', 'workerRunUs'), waitUs = d(N, 'mtprobe', 'lockWaitUs');
  const calls = d(N, 'mtprobe', 'lockedCalls'), callsW = d(N, 'mtprobe', 'lockedWorker');
  const worker = !!mt && (mt.workerStarts > 0 || mt.workerState > 0);
  if (!mt) L.push(`- [MonoThread]: ${NA} (no mtprobe block)`);
  else {
    L.push(`- [MonoThread] p3Sites ${mt.p3Sites}, p4Ready ${mt.p4Ready}, locking ${mt.locking}, workerState ${mt.workerState}; tripwires lockOverflow ${mt.lockOverflow}, workerCtxSet ${mt.workerCtxSet}, n2mOverflow ${mt.n2mOverflow}, lockStale ${mt.lockStale ?? NA}`);
    L.push(`- worker busy: ${worker ? perS(runUs) : NA} [measured], ${d(N, 'mtprobe', 'workerJobs') ?? NA} jobs, ${d(N, 'mtprobe', 'workerExceptions') ?? NA} exceptions`);
    L.push(`- GC lock (covers the hooked GC/alloc entries): waits ${perS(waitUs)} [measured, every thread], ${d(N, 'mtprobe', 'lockWaits') ?? NA} waits, max ${mt.lockMaxWaitUs} us; entries ${calls ?? NA} (worker ${callsW ?? NA})`);
  }
  // 4. [AutShadow]
  const as = N?.after?.autshadow;
  const req = d(N, 'autshadow', 'req'), cutUs = d(N, 'autshadow', 'cutUs'), cutReq = d(N, 'autshadow', 'cutReq');
  if (!as || !(as.mode >= 0 && (req ?? 0) + (d(N, 'autshadow', 'cuts') ?? 0) > 0)) L.push(`- [AutShadow]: ${NA} (${!as ? 'no autshadow block' : as.mode < 0 ? 'mode -1: no Simulate slot stub' : 'no requests or cuts'})`);
  else {
    const runs = d(N, 'autshadow', 'workRuns');
    L.push(`- [AutShadow] mode ${as.mode}, cut site ${as.cutSite}: cut + snapshot ${perS(cutUs)} [measured], ${cutReq ?? NA} request cuts, avg ${cutReq ? f1((cutUs ?? 0) / cutReq) : NA} us, max ${as.cutMaxUs} us, last snapshot ${as.snapBytes} B`,
      `- reference re-score on the sim (Mode R test cost, not paid by an apply step): ${perS(d(N, 'autshadow', 'refUs'))} [measured]; worker scoring ${perS(d(N, 'autshadow', 'workUs'))} [measured]`);
    const a = [0, 1, 2, 3, 4, 5].map(k => fx(i, `autshadow_a${k}`));
    const cmp = a.slice(0, 4).every(x => x !== undefined) ? a.slice(0, 4).reduce((s, x) => s! + x!, 0)! : undefined;
    const fell = a[4] !== undefined && a[5] !== undefined ? a[4]! + a[5]! : undefined;
    L.push(`- jobs: posted ${req ?? NA}, Begin busy ${d(N, 'autshadow', 'busy') ?? NA}, worker runs ${runs ?? NA}, compared ${cmp ?? NA}, fell back ${fell ?? NA} (aborted/skipped ${a[4] ?? NA}, overrun/epoch ${a[5] ?? NA}; native abortTotal ${d(N, 'autshadow', 'abortTotal') ?? NA}, overrun ${d(N, 'autshadow', 'overrun') ?? NA}, noWorker ${d(N, 'autshadow', 'noWorker') ?? NA}) [measured]`);
    L.push(`- Mode R match rate: ${as.mode === 1 && cmp ? `${(a[0]! * 100 / cmp).toFixed(1)}% bit-equal (A0 ${a[0]} of ${cmp}; A1 ${a[1]}, A2 ${a[2]}, A3 ${a[3]}; A2/A3 must be 0)` : NA} [measured]`);
  }
  // stop rule: sim-side cost of the worker path = cut + snapshot + GC lock waits (all threads: conservative); the Mode R
  // reference and the uncontended lock entry cost are left out [inferred small for the latter]
  if (worker || as?.mode >= 1) {
    const x = (cutUs ?? 0) / 1000 / secs + (waitUs ?? 0) / 1000 / secs;
    L.push(`- worker adds ${f1(x)} ms/s to the sim (stop rule: >= ${STOP_MS}) [measured: cut ${cutUs === undefined ? NA : 'yes'} + GC lock waits ${waitUs === undefined ? NA : 'yes'}; uncontended lock entries and Mode R reference left out]${x >= STOP_MS ? ' STOP' : ''}`);
  }
  return L;
}

const jsonl = (f: string) => readFileSync(f, 'utf8').split('\n').filter(Boolean).flatMap(l => { try { return [JSON.parse(l)]; } catch { return []; } });
function withBudget(i: Input): Input {
  try { return { ...i, budget: analyze(load(i.tag)) }; } catch (e) { return { ...i, budgetWhy: String((e as Error).message ?? e) }; }
}
const readJson = (f?: string) => f && existsSync(f) ? JSON.parse(readFileSync(f, 'utf8')) : undefined;
export function inputs(arg: string, minutes: number): Input[] {
  if (arg.endsWith('.jsonl')) return jsonl(arg).filter(r => r.profileTag).map(r => withBudget({ tag: r.profileTag, minutes: r.run?.profile?.minutes ?? minutes,
    native: readJson(r.nativeDump) ?? readJson(join(QUEUE, `${r.profileTag}-native.json`)), fix: r.fixActivity?.counters }));
  return [withBudget({ tag: arg, minutes, native: readJson(join(QUEUE, `${arg}-native.json`)) })];
}

function selfCheck() {
  const row = { iters: 30, script: 10, taskObjects: 80, oneShot: 0, threaded: 600, route: 100, rtPlanWait: 10, rtLock: 50, rtOtherLock: 0, rtJob: 0,
    gcMark: 4, gcForcedMs: 1, fin: 2, animSacs: 20, animPose: 30, locomotion: 40, publish: 10 };
  const run: Run = { tag: 'mono-cost-fx-bp-autshadow-r', ics: new Set(['ScriptCore.World.World_IsOnRoofImpl']),
    rows: [{ t: 0, iters: 1 }, { t: 61_000, ...row }, { t: 62_000, ...row }, { t: 63_000, ...row }], hitches: [],
    managed: [['ScriptCore.World.World_IsOnRoofImpl', 'X.Y'], ['A.B', 'Sims3.Gameplay.Autonomy.AutonomyManager.Simulate', 'ScriptCore.ScriptProxy.Simulate']],
    simstack: [], native: {} };
  const mt0 = { version: 4, workerStarts: 0, workerRunUs: 0, lockWaitUs: 0, lockWaits: 0, lockedCalls: 0, lockedWorker: 0, workerJobs: 0, workerExceptions: 0 };
  const as0 = { version: 5, mode: 1, req: 0, cuts: 0, cutUs: 0, cutReq: 0, refUs: 0, workUs: 0, workRuns: 0, busy: 0, abortTotal: 0, overrun: 0, noWorker: 0 };
  // 10 min window = 600 s: cut 600 ms -> 1.0 ms/s; lock waits 2400 ms -> 4.0 ms/s; total 5.0 = STOP
  const native = { before: { mtprobe: mt0, autshadow: as0 },
    after: { mtprobe: { ...mt0, p3Sites: 19, p4Ready: 15, locking: 1, workerState: 2, lockOverflow: 0, workerCtxSet: 0, n2mOverflow: 0, lockStale: 0, lockMaxWaitUs: 900,
      workerStarts: 1, workerRunUs: 1_200_000, lockWaitUs: 2_400_000, lockWaits: 50, lockedCalls: 1000, lockedWorker: 300, workerJobs: 400, workerExceptions: 0 },
      autshadow: { ...as0, cutSite: 2, cutMaxUs: 4000, snapBytes: 9000, req: 500, cuts: 500, cutUs: 600_000, cutReq: 500, refUs: 3_000_000, workUs: 1_200_000, workRuns: 400, busy: 3, abortTotal: 60, overrun: 40, noWorker: 0 } } };
  const fix = { autshadow_a0: { before: 0, after: 297 }, autshadow_a1: { before: 0, after: 3 }, autshadow_a2: { before: 0, after: 0 }, autshadow_a3: { before: 0, after: 0 },
    autshadow_a4: { before: 0, after: 60 }, autshadow_a5: { before: 0, after: 40 } };
  const out = costLines({ tag: run.tag, minutes: 10, budget: analyze(run), native, fix }).join('\n');
  assert.match(out, /Mono interpreter \(sim thread\): 269\.5 ms\/s .*autonomy search/); // script 690 - route 90 - waits 60 - forced GC 1 = 539, 1 of 2 samples Mono
  assert.match(out, /GC \(mark \+ finalizers\): 6\.0 ms\/s \[measured\]/);
  assert.match(out, /worker busy: 2\.0 ms\/s/);
  assert.match(out, /cut \+ snapshot 1\.0 ms\/s .*avg 1200\.0 us/);
  assert.match(out, /reference re-score .*: 5\.0 ms\/s/);
  assert.match(out, /posted 500, .*compared 300, fell back 100/);
  assert.match(out, /Mode R match rate: 99\.0% bit-equal/);
  assert.match(out, /worker adds 5\.0 ms\/s to the sim \(stop rule: >= 5\).* STOP$/m);
  // absent counters print n/a, never a number; no worker = no stop-rule line
  const bare = costLines({ tag: 'x', minutes: 10, budgetWhy: 'no x-<secs>-seconds.csv' }).join('\n');
  assert.match(bare, /Mono interpreter: n\/a; GC: n\/a/); assert.match(bare, /\[MonoThread\]: n\/a/); assert.match(bare, /\[AutShadow\]: n\/a/);
  assert.doesNotMatch(bare, /worker adds/);
  const count = costLines({ tag: 'y', minutes: 10, native: { before: native.before, after: { autshadow: { ...native.after.autshadow, mode: 0 } } } }).join('\n');
  assert.match(count, /Mode R match rate: n\/a/); assert.match(count, /compared n\/a/); assert.doesNotMatch(count, /worker adds/);
  console.log(out);
  console.log('self-check ok');
}

if (resolve(process.argv[1] ?? '') === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2);
  if (args.includes('--self-check')) selfCheck();
  else {
    const mi = args.indexOf('--minutes'), minutes = mi >= 0 ? Number(args[mi + 1]) : 10;
    let files = args.filter((a, k) => !a.startsWith('--') && !(mi >= 0 && k === mi + 1));
    if (!files.length) {
      const q = existsSync(QUEUE) ? readdirSync(QUEUE).filter(f => /^mono-cost-\d{4}-\d\d-\d\d\.jsonl$/.test(f)).map(f => join(QUEUE, f)).sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs) : [];
      if (!q.length) { console.error(`no mono-cost-*.jsonl in ${QUEUE} (run tools/harness/queues/mono-cost.json, or pass a jsonl or tags)`); process.exit(2); }
      files = [q[0]];
    }
    console.log(files.flatMap(a => inputs(a, minutes)).map(i => costLines(i).join('\n')).join('\n\n'));
  }
}
