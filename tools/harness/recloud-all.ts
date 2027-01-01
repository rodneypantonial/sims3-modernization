// recloud_all repro step (docs/270 §51): re-cloud every eligible loaded lot at runtime, one "recloud" op at a time (the managed op
// takes one lot: changed lots first, then lots with a born baseline, then the rest; RecloudPick in CloudedRecloud.cs), until it
// answers "REFUSED no lot RecloudDecide accepts". Used to build snapshot S2 (= S1 + every eligible lot clouded at runtime).
//   args: { max?: lots (default 400), want?: stop once this many are out, lotS?: s per op (default 90), pollS?: s (default 2), busyS?: s one job may hold the slot (default 300) }
// The born passes of a new game hold the single op slot (waited out, busyS), and a busy PC refuses single lots ("retry", a Sim walked
// near): the loop goes on until 10 refusals in a row (pagein-maxreq-smoke 12-31).
//   result: "recloud_all: out <n> lots, refused <r>, stop: <last answer>"; a FAIL/threw answer, a stall or no stop line -> ok false
//   node tools/harness/recloud-all.ts --self-check
import assert from 'node:assert/strict';

type AgRes = { ok: boolean; result?: any; error?: string };
export type Deps = { ag: (cmd: string, args?: object) => Promise<AgRes>; sleep: (ms: number) => Promise<void>; now: () => number; out: (l: string) => void };
const PATH = 'Ts3Fixes.Fixes.CloudedBornCheck';
const text = (r: AgRes) => typeof r.result === 'string' ? r.result : JSON.stringify(r.result ?? r.error ?? '');
export const DONE = /^recloud: REFUSED no lot RecloudDecide accepts/, OUT = /^recloud: recloud out lot=0x[0-9A-F]{16} /,
  LOT_REFUSED = /^recloud: recloud refused lot=0x[0-9A-F]{16}: /;

export async function recloudAll(args: { max?: number; want?: number; lotS?: number; pollS?: number; busyS?: number } = {}, d: Deps): Promise<AgRes> {
  const max = args.max ?? 400, lotMs = (args.lotS ?? 90) * 1000, poll = (args.pollS ?? 2) * 1000, call = (op: string) => d.ag('reflect_call', { path: PATH, args: [op] });
  const busyMs = (args.busyS ?? 300) * 1000;
  let n = 0, refused = 0, row = 0, last = '';
  for (let i = 0; i < max; i++) {
    let b = await call('recloud');
    // the born second pass feeds one lot after another (64 lots of ~8 s, pagein-maxreq-smoke 01-01): the limit counts per lot, not for the pass
    for (let who = '', until = 0; b.ok && /^recloud: REFUSED busy with /.test(text(b)); b = await call('recloud')) {
      if (text(b) !== who) { who = text(b); until = d.now() + busyMs; }
      if (d.now() >= until) break;
      await d.sleep(poll);
    }
    if (!b.ok || !/^recloud: begun recloud$/.test(text(b))) return { ok: false, error: `recloud_all: op ${i + 1} not begun: ${text(b).slice(0, 300)} (out ${n})` };
    const end = d.now() + lotMs;
    for (;;) { const p = await call('recloud-poll'); last = text(p); if (p.ok && !/^recloud: running/.test(last)) break; if (d.now() > end) return { ok: false, error: `recloud_all: op ${i + 1} still running after ${lotMs / 1000} s (out ${n})` }; await d.sleep(poll); }
    if (DONE.test(last)) return { ok: true, result: `recloud_all: out ${n} lots, refused ${refused}, stop: ${last.slice(0, 200)}` };
    if (OUT.test(last)) {
      n++; row = 0; d.out(`recloud_all: ${n}: ${last.slice(0, 160)}`);
      if (n === args.want) return { ok: true, result: `recloud_all: out ${n} lots, refused ${refused}, stop: want ${n}` };
      continue;
    }
    // shortcut: no skip list; a lot the pick takes again and again ends the loop through the 10 in a row
    if (LOT_REFUSED.test(last) && ++row < 10) { refused++; d.out(`recloud_all: refused ${refused}: ${last.slice(0, 160)}`); continue; }
    return { ok: false, error: `recloud_all: op ${i + 1}: ${last.slice(0, 300)} (out ${n})` };
  }
  return { ok: false, error: `recloud_all: ${max} lots re-clouded and the op still picks one (max reached; last ${last.slice(0, 160)})` };
}

async function selfCheck() {
  const fake = (answers: string[], beginOk = true) => {
    const q = [...answers];
    let t = 0;
    const d: Deps = { now: () => t, sleep: async ms => { t += ms; }, out: () => {}, ag: async (_c, a: any) => {
      const op = a.args[0];
      if (op === 'recloud') return beginOk ? { ok: true, result: 'recloud: begun recloud' } : { ok: true, result: 'recloud: REFUSED busy with recloud:1' };
      return { ok: true, result: q.shift() ?? 'recloud: running recloud' };
    } };
    return d;
  };
  const out = (id: string) => `recloud: recloud out lot=0x${id} objects=12 census=0x0000ABCD same=0 `;
  let r = await recloudAll({}, fake([out('6C11001AFEEEF710'), 'recloud: running recloud', out('6C11001AF257C5D0'), 'recloud: REFUSED no lot RecloudDecide accepts']));
  assert.equal(r.ok, true); assert.match(r.result, /^recloud_all: out 2 lots/);
  r = await recloudAll({}, fake(['recloud: REFUSED no lot RecloudDecide accepts']));
  assert.equal(r.ok, true, 'no eligible lot: done, 0 out (the step mustMatch decides)'); assert.match(r.result, /out 0 lots/);
  r = await recloudAll({}, fake([], false));
  assert.equal(r.ok, false, 'mutation: a busy op is a failure'); assert.match(r.error!, /not begun/);
  r = await recloudAll({ lotS: 10 }, fake([]));
  assert.equal(r.ok, false, 'mutation: a stalled op fails'); assert.match(r.error!, /still running/);
  r = await recloudAll({}, fake(['recloud: FAIL threw NullReferenceException: x']));
  assert.equal(r.ok, false, 'mutation: a threw answer fails');
  r = await recloudAll({ max: 2 }, fake([out('6C11001AFEEEF710'), out('6C11001AF257C5D0')]));
  assert.equal(r.ok, false, 'mutation: max reached fails'); assert.match(r.error!, /max reached/);
  const no = 'recloud: recloud refused lot=0x6C11001BA64BDAF0: the Sim check ran out of time (retry)';
  r = await recloudAll({ want: 1 }, fake([no, out('6C11001AFEEEF710')]));
  assert.equal(r.ok, true); assert.match(r.result, /^recloud_all: out 1 lots, refused 1, stop: want 1/);
  r = await recloudAll({}, fake(Array(10).fill(no)));
  assert.equal(r.ok, false, 'mutation: 10 refusals in a row fail');
  let busy = 2;
  const d = fake([out('6C11001AFEEEF710')]), ag = d.ag;
  d.ag = async (c, a: any) => a.args[0] === 'recloud' && busy-- > 0 ? { ok: true, result: 'recloud: REFUSED busy with recloud:0x7D6F001A00D62480' } : ag(c, a);
  r = await recloudAll({ want: 1 }, d);
  assert.equal(r.ok, true, 'a busy slot is waited out');
  // 01-01 smoke: "op 1 not begun: recloud: REFUSED busy with recloud:0x6C11001BA64BDBA0" after 300 s, lot 39 of the 64 of the born pass
  const pass = (lotMs: number) => {
    const e = fake([out('6C11001AFEEEF710')]), ag2 = e.ag;
    e.ag = async (c, a: any) => a.args[0] === 'recloud' && e.now() < 64 * 7600
      ? { ok: true, result: `recloud: REFUSED busy with recloud:0x${(0x6C11001BA64BDBA0n + BigInt(Math.floor(e.now() / lotMs))).toString(16).toUpperCase()}` } : ag2(c, a);
    return e;
  };
  r = await recloudAll({ want: 1 }, pass(7600));
  assert.equal(r.ok, true, 'a born pass that moves from lot to lot is waited out past 300 s');
  r = await recloudAll({ want: 1 }, pass(1e9));
  assert.equal(r.ok, false, 'mutation: one lot that holds the slot 300 s fails'); assert.match(r.error!, /op 1 not begun: recloud: REFUSED busy with recloud:0x6C11001BA64BDBA0 \(out 0\)/);
  assert.ok(!LOT_REFUSED.test('recloud: REFUSED busy with recloud:1') && !LOT_REFUSED.test('recloud: FAIL threw X'));
  assert.ok(!OUT.test('recloud: recloud out lot=0x6C11 objects=1') && !DONE.test('recloud: REFUSED busy'));
  console.log('recloud-all self-check ok');
}
if (import.meta.main && process.argv.includes('--self-check')) await selfCheck();
