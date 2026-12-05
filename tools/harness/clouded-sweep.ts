// Per-world clouded sweep (docs/370 §77): one born-clouded world load, then every clouded lot in turn, in one session.
// repro.ts runs it as the local step cmd "clouded_sweep" (args below); this module holds the loop and the line parsers, with the
// agent, the ts3native.log reader and the clock injected, so the self-test runs without a game.
//   node tools/harness/clouded-sweep.ts --self-test
// Per lot (ascending lot id, the lots CbIndex says are clouded when the sweep starts):
//   1 page in   CloudedBornCheck "recloud-in:<hex>" (CbPageIn), wait for "cloudedborn: pagein lot=0x<id> ... census=equal"
//   2 re-cloud  "recloud:<hex>", poll "recloud-poll" until "recloud: recloud out lot=0x<id> ..." (a RecloudDecide refusal = SKIP)
//   3 back in   "recloud-in:<hex>", wait for "recloud in lot=0x<id> census=equal ... pose=equal" (no nulled=, Dangling=, problem:, ...)
//   Any ts3native.log line naming the lot between its start and end with a failure word (BAD_RE) also FAILs it (ids, map tags,
//   holders, catch-up and every other per-lot diag line). Household lots (active household's, or any household when the active
//   one cannot be read: unknown scope counts as household) are SKIPped before anything is asked; the native side refuses them
//   too (household-born, RecloudDecide).
// Lane hooks: args.laneSteps [{ name, at: clouded|in|out|back, gate?: {cmd, args, mustMatch}, cmd, args, mustMatch? }]; "{lot}" /
//   "{hex}" in string args become the lot id (decimal / 16-digit hex). A gate that does not match (switch off) makes the step N/A
//   for the world, never FAIL; an answer starting "N/A" is N/A too.
// Collect-all: a failing lot never stops the sweep. Each lot prints "sweep lot i/n 0x<hex> start" first and one result line
//   "sweep 0x<hex>: PASS|FAIL|SKIP <detail>" when done (crash-safe: the job log shows the last lot started); the end prints
//   "summary: clouded-sweep <world>: lots N PASS p FAIL f SKIP s N/A a budget ok|hit" (queue.ts keeps FAIL and summary lines).
// Time: pageInS / recloudS per stage (a stall FAILs that lot, the sweep goes on), budgetS for the world (lots not reached are
//   counted "not reached" and the summary says budget hit; the step's mustMatch then fails).
import assert from 'node:assert/strict';

export type AgRes = { ok: boolean; result?: any; error?: string };
export type Deps = {
  ag: (cmd: string, args?: object) => Promise<AgRes>;
  out: (line: string) => void;
  logEnd: () => number;                 // ts3native.log size now
  logSince: (from: number) => string;   // ts3native.log text from that offset
  sleep: (ms: number) => Promise<void>;
  now: () => number;
};
export type LaneStep = { name: string; at?: 'clouded' | 'in' | 'out' | 'back'; gate?: { cmd: string; args?: any; mustMatch?: string }; cmd: string; args?: any; mustMatch?: string };
export type SweepArgs = { world?: string; pageInS?: number; recloudS?: number; budgetS?: number; pollS?: number; maxLots?: number; laneSteps?: LaneStep[] };
export type LotResult = { id: string; hex: string; kind: 'PASS' | 'FAIL' | 'SKIP'; detail: string; na: number };

const CHECK = 'Ts3Fixes.Fixes.CloudedBornCheck';
export const hexOf = (id: string) => BigInt(id).toString(16).toUpperCase().padStart(16, '0');
// failure words on a log line that names the lot ("differs 0" / "unresolved 0" are fine)
export const BAD_RE = /census=differs|cloudedborn: differs lot=|\bFAIL\b|Dangling=|\bnulled=[1-9]|problem: |unresolved=[1-9]|walk-incomplete|\bthrew\b|pose=differs/;
export const pageInLine = (log: string, hex: string) => log.split(/\r?\n/).find(l => l.includes(`cloudedborn: pagein lot=0x${hex} `));
export const recloudInLine = (log: string, hex: string) => log.split(/\r?\n/).find(l => l.includes(`recloud in lot=0x${hex} `));
export const badLines = (log: string, hex: string) => log.split(/\r?\n/).filter(l => l.includes(`0x${hex}`) && BAD_RE.test(l));
// "recloud in" PASS: census and pose equal, nothing nulled / dangling / unresolved / incomplete / no problem
export const recloudInOk = (l: string) => /census=equal/.test(l) && /pose=equal/.test(l) && !BAD_RE.test(l);
export const pageInOk = (l: string) => / rc=0 /.test(l) && /census=equal\b/.test(l);
export const fill = (v: any, id: string, hex: string): any => typeof v === 'string' ? v.replaceAll('{lot}', id).replaceAll('{hex}', hex)
  : Array.isArray(v) ? v.map(x => fill(x, id, hex)) : v && typeof v === 'object' ? Object.fromEntries(Object.entries(v).map(([k, x]) => [k, fill(x, id, hex)])) : v;
const text = (r: AgRes) => typeof r.result === 'string' ? r.result : JSON.stringify(r.result ?? r.error ?? '');
const one = (s: string, n = 220) => s.replace(/\s+/g, ' ').slice(0, n);

export function summary(world: string, rows: LotResult[], notReached: number): string {
  const c = (k: string) => rows.filter(r => r.kind === k).length, na = rows.reduce((a, r) => a + r.na, 0);
  return `summary: clouded-sweep ${world}: lots ${rows.length + notReached} PASS ${c('PASS')} FAIL ${c('FAIL')} SKIP ${c('SKIP')} N/A ${na} not-reached ${notReached} budget ${notReached ? 'hit' : 'ok'}`;
}
// per-lot table from a job log (verdict.ts): the result lines, in order
export const sweepRows = (log: string): string[] => [...log.matchAll(/sweep (0x[0-9A-F]{16}): (PASS|FAIL|SKIP)\b(.*)/g)].map(m => `${m[1]} ${m[2]}${m[3].slice(0, 140)}`);

export async function cloudedSweep(a: SweepArgs, d: Deps): Promise<{ ok: boolean; result: string; rows: LotResult[] }> {
  const world = a.world ?? '?', pageInMs = (a.pageInS ?? 120) * 1000, recloudMs = (a.recloudS ?? 120) * 1000, budgetMs = (a.budgetS ?? 2700) * 1000;
  const poll = (a.pollS ?? 2) * 1000, t0 = d.now(), call = (op: string) => d.ag('reflect_call', { path: CHECK, args: [op] });
  // lots and households (ids as decimal strings: JSON numbers lose 64-bit ids)
  const lots = await d.ag('list_lots');
  if (!lots.ok || !Array.isArray(lots.result)) return { ok: false, result: `clouded-sweep: REFUSED list_lots failed: ${one(text(lots))}`, rows: [] };
  const act = await d.ag('reflect_get', { path: 'Sims3.Gameplay.CAS.Household.ActiveHousehold.Name' });
  const activeHh = act.ok && typeof act.result === 'string' ? act.result : null;   // null = unknown: every household lot counts as household
  const clouded: { id: string; hh?: string }[] = [];
  for (const l of lots.result) {
    const r = await d.ag('reflect_call', { path: 'Ts3Fixes.Fixes.CbIndex', args: [String(l.id)] });
    if (r.ok && Number(r.result) >= 0) clouded.push({ id: String(l.id), hh: l.household });
  }
  clouded.sort((x, y) => (BigInt(x.id) < BigInt(y.id) ? -1 : 1));
  const todo = clouded.slice(0, a.maxLots ?? clouded.length);
  d.out(`sweep ${world}: ${lots.result.length} lots, ${clouded.length} clouded at start${todo.length < clouded.length ? `, first ${todo.length} swept (maxLots)` : ''}, active household ${activeHh ?? 'unknown'}`);
  const gates = new Map<string, boolean>();
  const gateOn = async (s: LaneStep) => {
    if (!s.gate) return true;
    if (!gates.has(s.name)) { const g = await d.ag(s.gate.cmd, s.gate.args); gates.set(s.name, g.ok && (!s.gate.mustMatch || new RegExp(s.gate.mustMatch).test(text(g)))); }
    return gates.get(s.name)!;
  };
  // wait for a log line (the lot's stage line) since `from`; null on timeout
  const waitLine = async (from: number, find: (log: string) => string | undefined, ms: number) => {
    const end = d.now() + ms;
    for (;;) { const l = find(d.logSince(from)); if (l) return l; if (d.now() > end) return null; await d.sleep(poll); }
  };
  const rows: LotResult[] = [];
  let i = 0;
  for (const lot of todo) {
    i++;
    if (d.now() - t0 > budgetMs) break;
    const hex = hexOf(lot.id), from = d.logEnd(), fails: string[] = [];
    let na = 0;
    d.out(`sweep lot ${i}/${todo.length} 0x${hex} start`);
    const lane = async (at: string) => {
      for (const s of (a.laneSteps ?? []).filter(x => (x.at ?? 'in') === at)) {
        if (!await gateOn(s)) { na++; continue; }
        const r = await d.ag(s.cmd, fill(s.args, lot.id, hex)), t = text(r);
        if (r.ok && /^N\/A/.test(t)) na++;
        else if (!r.ok || (s.mustMatch && !new RegExp(s.mustMatch).test(t))) fails.push(`${s.name}: ${one(t, 120)}`);
      }
    };
    const done = (kind: LotResult['kind'], detail: string) => {
      const bad = kind === 'SKIP' ? [] : badLines(d.logSince(from), hex).filter(l => !detail.includes(l.slice(0, 40)));
      if (kind === 'PASS' && (bad.length || fails.length)) kind = 'FAIL';
      const det = [detail, ...fails, ...bad.slice(0, 3).map(l => `log: ${one(l, 160)}`)].join('; ');
      rows.push({ id: lot.id, hex, kind, detail: det, na });
      d.out(`sweep 0x${hex}: ${kind} ${one(det, 600)}${na ? ` (N/A ${na})` : ''}`);
    };
    if (lot.hh && (activeHh === null || lot.hh === activeHh)) { done('SKIP', `household lot (${lot.hh}${activeHh === null ? ', active household unknown' : ''}): held, never re-clouded`); continue; }
    await lane('clouded');
    // 1 page in (born census against the world file)
    const pi = await call(`recloud-in:${hex}`);
    if (!pi.ok || !/started 1/.test(text(pi))) {
      const hh = d.logSince(from).includes(`household-born lot=0x${hex}`);
      const still = await d.ag('reflect_call', { path: 'Ts3Fixes.Fixes.CbIndex', args: [lot.id] });
      if (hh) done('SKIP', 'household-born: held, never re-clouded');
      else if (still.ok && Number(still.result) < 0) done('SKIP', 'paged in before its turn (fill, move-in or a reader)');
      else done('FAIL', `page-in refused: ${one(text(pi))}`);
      continue;
    }
    const l1 = await waitLine(from, log => pageInLine(log, hex), pageInMs);
    if (!l1) { done('FAIL', `page-in stalled: no pagein line in ${pageInMs / 1000} s`); continue; }
    if (!pageInOk(l1)) { done('FAIL', `page-in ${one(l1.slice(l1.indexOf('pagein')), 300)}`); continue; }
    await lane('in');
    // 2 re-cloud
    const b = await call(`recloud:${hex}`);
    if (!b.ok || !/recloud: begun/.test(text(b))) { done('FAIL', `re-cloud not begun: ${one(text(b))}`); continue; }
    let ans = '', tEnd = d.now() + recloudMs;
    for (;;) { const p = await call('recloud-poll'); ans = text(p); if (p.ok && !/^recloud: running/.test(ans)) break; if (d.now() > tEnd) { ans = ''; break; } await d.sleep(poll); }
    if (!ans) { done('FAIL', `re-cloud stalled: still running after ${recloudMs / 1000} s`); continue; }
    if (/^recloud: REFUSED/.test(ans)) { done('SKIP', `re-cloud refused (RecloudDecide): ${one(ans.slice(17))}`); continue; }
    if (!/^recloud: recloud out lot=/.test(ans)) { done('FAIL', `re-cloud: ${one(ans, 300)}`); continue; }
    await lane('out');
    // 3 back in: census at re-cloud against now
    const from2 = d.logEnd(), pi2 = await call(`recloud-in:${hex}`);
    if (!pi2.ok || !/started 1/.test(text(pi2))) { done('FAIL', `re-cloud page-in refused: ${one(text(pi2))}`); continue; }
    const l2 = await waitLine(from2, log => recloudInLine(log, hex), pageInMs);
    if (!l2) { done('FAIL', `re-cloud page-in stalled: no "recloud in" line in ${pageInMs / 1000} s`); continue; }
    if (!recloudInOk(l2)) { done('FAIL', one(l2.slice(l2.indexOf('recloud in')), 400)); continue; }
    await lane('back');
    done('PASS', one(l2.slice(l2.indexOf('census=')), 160));
  }
  const notReached = todo.length - rows.length, s = summary(world, rows, notReached);
  d.out(s);
  return { ok: true, result: `clouded-sweep: ${s.slice(9)}`, rows };
}

// ---- self-test: fake agent + fake log, no game
async function selfTest() {
  assert.equal(hexOf('255'), '00000000000000FF');
  assert.equal(hexOf('12566732157936628144'), 'AE660050F54A71B0');   // 64-bit exact (a Number would round it)
  // regexes on real line shapes (CloudedBorn.cs CbFinish, CloudedRecloud.cs RcFinish)
  const pin = '12:00:01 cloudedborn: pagein lot=0x00000000000000FF why=recloud-in rc=0 ms=12.5 passes=2 objects=40 vanilla=40 random=0 worth=100 vanilla-worth=100 census=equal';
  assert.ok(pageInOk(pin) && pageInLine(pin, '00000000000000FF') === pin);
  assert.ok(!pageInOk(pin.replace('census=equal', 'census=differs')) && !pageInOk(pin.replace('rc=0', 'rc=-7')));
  const rin = 'recloud in lot=0x00000000000000FF census=equal objects=40/40 same=1 kept=2/2 tokens=3 byref=0 ms=9.0 passes=1 pose=equal';
  assert.ok(recloudInOk(rin));
  for (const bad of [rin.replace('census=equal', 'census=differs'), rin.replace('pose=equal', 'pose=differs'), rin + ' nulled=1 repaired=0 [x]', rin + ' Dangling=2', rin + ' walk-incomplete', rin + ' unresolved=1 first x', rin + ' problem: page-in rc -3'])
    assert.ok(!recloudInOk(bad), bad);
  assert.ok(recloudInOk(rin + ' differs 0 unresolved=0'));
  assert.deepEqual(badLines('clouded-ids: lot=0x00000000000000FF differs 0\ncloudedborn: differs lot=0x00000000000000FF rc=0', '00000000000000FF').length, 1);
  assert.deepEqual(fill({ a: ['x{hex}', 'y{lot}'], n: 3 }, '255', '00000000000000FF'), { a: ['x00000000000000FF', 'y255'], n: 3 });
  assert.deepEqual(sweepRows('09:00:00 sweep 0x00000000000000FF: PASS census=equal\n09:00:01 sweep lot 2/2 0x0000000000000100 start\n09:00:02 sweep 0x0000000000000100: FAIL page-in stalled'),
    ['0x00000000000000FF PASS census=equal', '0x0000000000000100 FAIL page-in stalled']);
  // the summary line must be kept by queue.ts verdicts() (^summary:) and a lot FAIL line must be a fail line (isFail shape)
  assert.match(summary('Sunset Valley', [], 0), /^summary: clouded-sweep Sunset Valley: lots 0 PASS 0 FAIL 0 SKIP 0 N\/A 0 not-reached 0 budget ok$/);
  assert.match('sweep 0x00000000000000FF: FAIL x', /^[\w.\- ]+: (FAIL|UNKNOWN)\b/);

  // fake world: lot 1 passes, 2 fails census at re-cloud page-in, 3 household, 4 RecloudDecide refuses, 5 stalls page-in,
  // 6 paged in before its turn, 7 not clouded (not swept); lane step gated off (N/A) and one gated on
  const lotsW = [1, 2, 3, 4, 5, 6, 7].map(n => ({ id: String(n), household: n === 3 ? 'Goth' : undefined }));
  let log = '', clock = 0;
  const clouded = new Set(['1', '2', '3', '4', '5', '6']), out: string[] = [], hx = (n: number) => hexOf(String(n));
  let pending: string | null = null;
  const ag = async (cmd: string, args?: any): Promise<AgRes> => {
    if (cmd === 'list_lots') return { ok: true, result: lotsW };
    if (cmd === 'reflect_get') return { ok: true, result: 'Goth' };
    if (cmd === 'lane_off') return { ok: true, result: 'off' };
    if (cmd === 'lane_on') return { ok: true, result: 'on' };
    if (cmd === 'lane_check') return { ok: true, result: args.lot === '2' ? 'N/A: no alarms' : 'alarms ok ' + args.lot };
    if (args?.path === 'Ts3Fixes.Fixes.CbIndex') return { ok: true, result: clouded.has(args.args[0]) ? 0 : -1 };
    const op: string = args.args[0];
    if (op.startsWith('recloud-in:')) {
      const id = String(Number(BigInt('0x' + op.slice(11))));
      if (id === '6') { clouded.delete('6'); return { ok: true, result: 'recloud: in asked 1 started 0 pending 0' }; }
      if (id === '5') return { ok: true, result: 'recloud: in asked 1 started 1 pending 0' };   // never logs: stall
      const h = hx(Number(id));
      if (clouded.has(id)) { clouded.delete(id); log += `cloudedborn: pagein lot=0x${h} why=recloud-in rc=0 ms=5.0 passes=1 objects=9 vanilla=9 random=0 worth=1 vanilla-worth=1 census=equal\n`; }
      else log += `recloud in lot=0x${h} census=${id === '2' ? 'differs' : 'equal'} objects=9/9 same=1 kept=0/0 tokens=0 byref=0 ms=3.0 passes=1 pose=equal\n`;
      return { ok: true, result: 'recloud: in asked 1 started 1 pending 0' };
    }
    if (op.startsWith('recloud:')) { pending = op.slice(8); return { ok: true, result: 'recloud: begun ' + op }; }
    if (op === 'recloud-poll') {
      const id = Number(BigInt('0x' + pending));
      return { ok: true, result: id === 4 ? 'recloud: REFUSED pinned: rabbit hole' : `recloud: recloud out lot=0x${pending} objects=9 census=0x1 same=1 kept=0 (detached 0, layout 0) destroyed=9 gone=0 left=0 tokens 0` };
    }
    return { ok: false, error: 'unknown ' + cmd };
  };
  const deps: Deps = { ag, out: l => out.push(l), logEnd: () => log.length, logSince: f => log.slice(f), sleep: async ms => { clock += ms; }, now: () => clock };
  const lane: LaneStep[] = [{ name: 'off', gate: { cmd: 'lane_off', mustMatch: '^on$' }, cmd: 'lane_check', args: { lot: '{lot}' } },
    { name: 'catchup', at: 'back', gate: { cmd: 'lane_on', mustMatch: '^on$' }, cmd: 'lane_check', args: { lot: '{lot}' }, mustMatch: 'alarms ok' }];
  const r = await cloudedSweep({ world: 'Fake', pageInS: 10, laneSteps: lane }, deps);
  const k = Object.fromEntries(r.rows.map(x => [x.id, x.kind]));
  assert.deepEqual(k, { 1: 'PASS', 2: 'FAIL', 3: 'SKIP', 4: 'SKIP', 5: 'FAIL', 6: 'SKIP' }, JSON.stringify(r.rows));
  assert.match(r.rows.find(x => x.id === '5')!.detail, /page-in stalled/);
  assert.match(r.rows.find(x => x.id === '6')!.detail, /before its turn/);
  assert.match(r.rows.find(x => x.id === '4')!.detail, /rabbit hole/);
  assert.equal(r.rows.find(x => x.id === '1')!.na, 1);              // gate off = N/A, never FAIL
  assert.match(r.result, /lots 6 PASS 1 FAIL 2 SKIP 3 N\/A \d+ not-reached 0 budget ok/);
  assert.ok(out.indexOf(`sweep lot 1/6 0x${hx(1)} start`) < out.findIndex(l => l.startsWith(`sweep 0x${hx(1)}: PASS`)));   // start line before the result
  // budget: zero budget reaches no lot and says so
  const r2 = await cloudedSweep({ world: 'Fake', budgetS: -1 }, { ...deps, out: () => {} });
  assert.match(r2.result, /not-reached [1-9]\d* budget hit/);
  console.log('clouded-sweep selftest: PASS');
}

if (process.argv.includes('--self-test') && import.meta.main) await selfTest();   // also imported by repro.ts / verdict.ts
