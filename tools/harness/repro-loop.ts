// Repro loops with a fixed-count stop rule (docs/168 §6): a repros.json entry may carry
//   loop: { steps: [...], arms: ["off","on","on","off"], until: {perArm: N} | {events: N}, maxMinutes? }
// beside (or instead of) its explicit steps. profile-world.ts runs the plain steps first, then the loop body once per arm, the
// arms list over and over (one pass of the list = one ABBA cycle), and ends the profile window early once the rule holds.
// - In loop step args the string "$on" becomes true on an "on" firing and false on an "off" one (e.g. a patches switch).
// - Every loop step's note becomes "<note or cmd> <arm> #<firing>" (e.g. "arm off #1", "fire off #1"), the form the
//   hand-written ABBA repros use; the hitch reports label repro windows by that arm (worst-hitches.ts runContext).
// - Events: a step with count: {counter: name} adds the rise of that ts3fixes counter (agent `patches`, read just before the
//   step and after its waitS); count: {result: field} adds that numeric field of the step's answer. A body with no counted
//   step counts 1 event per firing.
// - The rule is checked only at the end of a whole arms cycle (arms stay balanced) and only against the fixed N written in
//   the repro before the run: never against a p-value or interval (no optional stopping; docs/168 §6).
// - maxMinutes (default: the profile's --minutes) caps the loop; reaching it ends the window too, with "rule not met".
//   node tools/harness/repro-loop.ts     self-check (fixtures, fake agent and clock; no game)
import assert from 'node:assert/strict';

export type Arm = 'on' | 'off';
export type Until = { perArm: number } | { events: number };
export type LoopStep = { cmd: string; args?: unknown; waitS?: number; note?: string; optional?: boolean; count?: { counter: string } | { result: string } };
export type Loop = { steps: LoopStep[]; arms: Arm[]; until: Until; maxMinutes?: number };
export type LoopResult = { why: 'rule' | 'cap' | 'window'; events: Record<Arm, number>; total: number; firings: number; cycles: number; ms: number };

const posInt = (n: unknown) => Number.isInteger(n) && (n as number) > 0;
export function checkLoop(l: any): Loop {
  if (!l || typeof l !== 'object') throw new Error('loop must be an object');
  if (!Array.isArray(l.steps) || !l.steps.length || l.steps.some((s: any) => typeof s?.cmd !== 'string')) throw new Error('loop.steps must be a non-empty list of {cmd, ...}');
  if (!Array.isArray(l.arms) || !l.arms.length || l.arms.some((a: any) => a !== 'on' && a !== 'off')) throw new Error('loop.arms must be a non-empty list of "on" / "off"');
  const u = l.until ?? {}, keys = Object.keys(u);
  if (keys.length !== 1 || !['perArm', 'events'].includes(keys[0]) || !posInt(u[keys[0]])) throw new Error('loop.until must be {perArm: N} or {events: N} with N a positive integer (fixed before the run)');
  if ('perArm' in u && !(l.arms.includes('on') && l.arms.includes('off'))) throw new Error('loop.until.perArm needs both arms in loop.arms');
  if (l.maxMinutes !== undefined && !(Number(l.maxMinutes) > 0)) throw new Error('loop.maxMinutes must be > 0');
  for (const s of l.steps) {
    const c = s.count;
    if (c !== undefined && !(c && Object.keys(c).length === 1 && (typeof c.counter === 'string' || typeof c.result === 'string'))) throw new Error(`loop step ${s.cmd}: count must be {counter: name} or {result: field}`);
  }
  return l as Loop;
}

// "$on" -> arm === 'on', anywhere in the args (nested objects and lists too)
export const subst = (v: unknown, arm: Arm): unknown =>
  v === '$on' ? arm === 'on' : Array.isArray(v) ? v.map(x => subst(x, arm)) : v && typeof v === 'object' ? Object.fromEntries(Object.entries(v).map(([k, x]) => [k, subst(x, arm)])) : v;

export const ruleMet = (u: Until, ev: Record<Arm, number>) => 'perArm' in u ? ev.on >= u.perArm && ev.off >= u.perArm : ev.on + ev.off >= u.events;
export const ruleText = (u: Until) => 'perArm' in u ? `${u.perArm} events per arm` : `${u.events} events`;
// queue.ts reads this line into the result row (STOP_LINE)
export const stopLine = (r: LoopResult, u: Until) => {
  const head = r.why === 'rule' ? `stopped at ${r.total} events after ${(r.ms / 60000).toFixed(1)} min`
    : `loop ${r.why === 'cap' ? 'cap' : 'window end'} reached: ${r.total} events after ${(r.ms / 60000).toFixed(1)} min, rule not met`;
  return `${head} (off ${r.events.off}, on ${r.events.on}; ${r.firings} firings, ${r.cycles} cycles; rule ${ruleText(u)})`;
};
export const STOP_LINE = /((?:stopped at \d+ events|loop (?:cap|window end) reached: \d+ events) after [\d.]+ min[^\r\n]*)/;

export type LoopIO = {
  ag: (cmd: string, args?: unknown) => Promise<any>;   // agent call (patches reads)
  step: (s: LoopStep) => Promise<any>;                 // profile-world's step runner: logs, fail-fast on a failed non-optional step
  sleep: (ms: number) => Promise<unknown>;
  now: () => number;
  halted: () => boolean;                               // window over (cap, clock guard, another stop)
};

export async function runLoop(loop: Loop, capMs: number, io: LoopIO): Promise<LoopResult> {
  const t0 = io.now(), ev: Record<Arm, number> = { on: 0, off: 0 };
  let firings = 0, cycles = 0;
  const done = (why: LoopResult['why']): LoopResult => ({ why, events: { ...ev }, total: ev.on + ev.off, firings, cycles, ms: io.now() - t0 });
  const counted = loop.steps.some(s => s.count);
  for (;;) {
    for (const arm of loop.arms) {
      if (io.halted()) return done('window');
      firings++;
      let n = 0;
      for (const s of loop.steps) {
        if (io.halted()) return done('window'); // a firing cut short still counts what it saw
        const counter = s.count && 'counter' in s.count ? s.count.counter : null;
        const read = async () => {
          const v = (await io.ag('patches'))?.result?.[counter!];
          if (typeof v !== 'number') throw new Error(`loop count: ts3fixes counter ${counter} missing from the patches answer`);
          return v;
        };
        const before = counter ? await read() : 0;
        const r = await io.step({ ...s, args: subst(s.args, arm), note: `${s.note ?? s.cmd} ${arm} #${firings}` });
        if (s.waitS) await io.sleep(s.waitS * 1000);
        if (counter) n += Math.max(0, (await read()) - before);
        else if (s.count && 'result' in s.count) { const v = r?.result?.[s.count.result]; n += typeof v === 'number' ? v : 0; }
      }
      ev[arm] += counted ? n : 1;
    }
    cycles++;
    if (ruleMet(loop.until, ev)) return done('rule');
    if (io.now() - t0 >= capMs) return done('cap');
  }
}

if (import.meta.url === `file:///${process.argv[1]?.replace(/\\/g, '/').replace(/^\//, '')}`) {
  // fake agent: the clock moves only through sleep; patches answers a counter the fire step raises by `per`
  const sim = (per: (arm: boolean) => number, haltAt = Infinity) => {
    let t = 0, ctr = 0, on = false;
    const log: string[] = [];
    const io: LoopIO = {
      now: () => t, sleep: async ms => { t += ms; }, halted: () => t >= haltAt,
      ag: async cmd => ({ ok: true, result: cmd === 'patches' ? { owspread_alarms: ctr } : {} }),
      step: async s => {
        log.push(`${s.cmd} ${s.note} ${JSON.stringify(s.args)}`);
        if (s.cmd === 'patches') on = (s.args as any).overwatchspread;
        if (s.cmd === 'fire') ctr += per(on);
        return { ok: true, result: { n: per(on) } };
      },
    };
    return { io, log };
  };
  const steps = (count?: LoopStep['count']): LoopStep[] => [{ cmd: 'patches', args: { overwatchspread: '$on' }, waitS: 1, note: 'arm' }, { cmd: 'fire', args: ['all', 1], waitS: 45, note: 'fire', ...(count && { count }) }];
  const L = (until: Until, count?: LoopStep['count'], maxMinutes?: number) => checkLoop({ steps: steps(count), arms: ['off', 'on', 'on', 'off'], until, maxMinutes });

  // firings counted: perArm 6 -> 3 ABBA cycles (12 firings), the old 12-firing repro; notes and $on as written by hand there
  let s = sim(() => 1), r = await runLoop(L({ perArm: 6 }), 30 * 60000, s.io);
  assert.deepEqual([r.why, r.events, r.firings, r.cycles], ['rule', { on: 6, off: 6 }, 12, 3]);
  assert.deepEqual(s.log.slice(0, 4), ['patches arm off #1 {"overwatchspread":false}', 'fire fire off #1 ["all",1]', 'patches arm on #2 {"overwatchspread":true}', 'fire fire on #2 ["all",1]']);
  assert.equal(s.log[9], 'fire fire off #5 ["all",1]'); // cycle 2 starts with off again (ABBA repeating)
  assert.equal(stopLine(r, { perArm: 6 }), 'stopped at 12 events after 9.2 min (off 6, on 6; 12 firings, 3 cycles; rule 6 events per arm)');
  assert.ok(STOP_LINE.test(`12:00:00 ${stopLine(r, { perArm: 6 })}`));
  // rule checked only at a cycle end: 5 events total is met after firing 5, but the cycle finishes (8 firings)
  r = await runLoop(L({ events: 5 }), 30 * 60000, sim(() => 1).io);
  assert.deepEqual([r.why, r.total, r.firings], ['rule', 8, 8]);
  // counter: on firings raise it by 3, off by 1 -> perArm 6 needs off to reach 6: 3 cycles (off 6, on 18)
  r = await runLoop(L({ perArm: 6 }, { counter: 'owspread_alarms' }), 30 * 60000, sim(on => on ? 3 : 1).io);
  assert.deepEqual([r.why, r.events, r.cycles], ['rule', { on: 18, off: 6 }, 3]);
  // result field
  r = await runLoop(L({ events: 8 }, { result: 'n' }), 30 * 60000, sim(() => 2).io);
  assert.deepEqual([r.why, r.total, r.cycles], ['rule', 8, 1]);
  // zero events: the cap ends it (checked at cycle ends: 4 firings x 46 s = 3.07 min per cycle, cap 5 min -> 2 cycles)
  r = await runLoop(L({ perArm: 6 }, { counter: 'owspread_alarms' }, 5), 5 * 60000, sim(() => 0).io);
  assert.deepEqual([r.why, r.total, r.cycles], ['cap', 0, 2]);
  assert.ok(stopLine(r, { perArm: 6 }).startsWith('loop cap reached: 0 events after 6.1 min, rule not met'));
  // the window ends first (another stop or the profile cap): ends mid-cycle, events so far kept
  r = await runLoop(L({ perArm: 6 }), 60 * 60000, sim(() => 1, 100_000).io);
  assert.deepEqual([r.why, r.firings, r.events], ['window', 3, { off: 1, on: 2 }]);
  // a counter missing from the answer fails the run (wrong name or old ts3fixes), not a silent 0
  await assert.rejects(runLoop(L({ perArm: 1 }, { counter: 'nope' }), 60000, sim(() => 1).io), /counter nope missing/);
  // validation
  assert.throws(() => checkLoop({ steps: steps(), arms: ['off', 'on'], until: { perArm: 0 } }), /positive integer/);
  assert.throws(() => checkLoop({ steps: steps(), arms: ['off', 'on'], until: { perArm: 2, events: 3 } }), /until/);
  assert.throws(() => checkLoop({ steps: steps(), arms: ['on'], until: { perArm: 2 } }), /both arms/);
  assert.throws(() => checkLoop({ steps: steps(), arms: ['off', 'maybe'], until: { events: 2 } }), /arms/);
  assert.throws(() => checkLoop({ steps: [], arms: ['off', 'on'], until: { events: 2 } }), /steps/);
  assert.throws(() => checkLoop({ steps: [{ cmd: 'x', count: { counter: 1 } }], arms: ['off', 'on'], until: { events: 2 } }), /count/);
  assert.throws(() => checkLoop({ steps: steps(), arms: ['off', 'on'], until: { events: 2 }, maxMinutes: 0 }), /maxMinutes/);
  assert.deepEqual(subst({ a: '$on', b: ['$on', 'x'], c: 1 }, 'off'), { a: false, b: [false, 'x'], c: 1 });
  console.log('repro-loop selftest: PASS');
}
