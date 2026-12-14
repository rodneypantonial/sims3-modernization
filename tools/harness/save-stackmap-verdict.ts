// Verdict of the savestackmap removal test (queues save-stackmap-1214-ea|steam, docs/handoff/save-stack-map-1214.md): the queue gates judge one
// job, this script compares the loads with each other.
//   node tools/harness/save-stackmap-verdict.ts <van make> <van load> <off make> <off removed> <off kept> <on make> <on removed> <on kept>
//   node tools/harness/save-stackmap-verdict.ts --self-check
// The arguments are the queue's job logs (probe-out/queue/<queue>-<date>-<job>.log). van = never our mod, off = our mod with savestackmap off,
// on = switch on; removed = loaded without our mod, kept = loaded with it. Everything is read at pause right before the save and after the load.
// A household Sim busy at the save must be in the same interaction after the load unless the unmodded game's same Sim is not either
// (review F7) [guess: that sims_activity at pause after a load shows the restored interaction; first game run confirms].
// Exit: 0 PASS, 1 FAIL, 2 no verdict (an answer is missing or cut, too few busy Sims, or the switch-off save restarts nobody).
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
// mutant: ["household restart not judged","if (l.resetHh > van.loads[0].resetHh)","if (false)"]
// mutant: ["restart with the mod not judged","if (kept.resetOther > van.loads[0].resetOther)","if (false)"]
// mutant: ["the switch changes nothing","if (removed.resetOther >= offRemoved.resetOther)","if (false)"]
// mutant: ["missing Sims not judged","if (gone.length)","if (false)"]
// mutant: ["household Sim the reference loses too is excused","!refGone.has(n) || hh.has(n)","!refGone.has(n)"]
// mutant: ["missing objects not judged","if (drop > refDrop)","if (false)"]
// mutant: ["hollow run passes","if (offRemoved.resetOther + offRemoved.resetHh <= van.loads[0].resetOther + van.loads[0].resetHh)","if (false)"]
// mutant: ["quiet town passes","if (a.make.busy < BUSY)","if (false)"]
// mutant: ["unarmed reset count accepted","if (!c.resets_armed)","if (false)"]
// mutant: ["cut Sim list accepted","if (sims.length >= 400)","if (false)"]
// mutant: ["household interaction not judged","if (stop.length)","if (false)"]
// mutant: ["household interaction the reference drops too is not excused","filter(n => !refStop.has(n))","filter(n => true)"]

const BUSY = 20; // "many busy Sims"
type SimRow = { name: string; interaction: string | null; active_household: boolean };
export type Snap = { names: string[]; household: string[]; busy: number; objects: number; resetHh: number; resetOther: number; acts: Record<string, string | null> };
export type Arm = { name: string; make: Snap; loads: Snap[] };

function answer(log: string, cmd: string): any {
  const l = log.split(/\r?\n/).map(x => new RegExp(`\\bstep ${cmd} \\{[^}]*\\}: (.*)$`).exec(x)?.[1]).filter(x => x !== undefined);
  if (l.length !== 1) throw new Error(`need 1 ${cmd} answer, found ${l.length}`);
  return JSON.parse(l[0]!); // a cut or failed answer throws: no verdict
}
export function snap(log: string, load: boolean): Snap {
  const c = answer(log, 'save_census'), sims = answer(log, 'sims_activity') as SimRow[], o = answer(log, 'object_types');
  if (load) if (!c.resets_armed) throw new Error('the restart counter was not armed before the load');
  if (sims.length >= 400) throw new Error('the Sim list is cut at 400');
  return { names: sims.map(s => s.name), household: sims.filter(s => s.active_household).map(s => s.name), busy: sims.filter(s => s.interaction).length, objects: o.total, resetHh: c.reset_household, resetOther: c.reset_other, acts: Object.fromEntries(sims.map(s => [s.name, s.interaction ?? null])) };
}
export const arm = (name: string, make: string, ...loads: string[]): Arm => ({ name, make: snap(make, false), loads: loads.map(l => snap(l, true)) });
const missing = (a: Arm, l: Snap) => { const s = new Set(l.names); return a.make.names.filter(n => !s.has(n)); };
// household Sims busy at the save that are there after the load but no longer in the same interaction (handoff step 2: they go on with it)
const stopped = (a: Arm, l: Snap) => a.make.household.filter(n => a.make.acts[n] && n in l.acts && l.acts[n] !== a.make.acts[n]);

export function judge(van: Arm, off: Arm, on: Arm): { code: 0 | 1 | 2; lines: string[] } {
  const bad: string[] = [], hollow: string[] = [], lines: string[] = [], [offRemoved] = off.loads, [removed, kept] = on.loads;
  for (const a of [van, off, on]) {
    if (a.make.busy < BUSY) hollow.push(`${a.name}: only ${a.make.busy} busy Sims at the save`);
    if (!a.make.household.length) hollow.push(`${a.name}: no household Sim in the world at the save`);
    a.loads.forEach((l, i) => lines.push(`${a.name} ${i ? 'with' : 'without'} the mod: Sims that start over: household ${l.resetHh}, others ${l.resetOther}; Sims ${a.make.names.length} -> ${l.names.length}, objects ${a.make.objects} -> ${l.objects}`));
  }
  const refStop = new Set(stopped(van, van.loads[0])), refGone = new Set(missing(van, van.loads[0])), refDrop = Math.max(0, van.make.objects - van.loads[0].objects), hh = new Set(on.make.household);
  for (const [l, how] of [[removed, 'without the mod'], [kept, 'with the mod']] as const) {
    if (l.resetHh > van.loads[0].resetHh) bad.push(`${how}: ${l.resetHh} household Sims start over, ${van.loads[0].resetHh} in the unmodded game`);
    const gone = missing(on, l).filter(n => !refGone.has(n) || hh.has(n)), drop = on.make.objects - l.objects;
    if (gone.length) bad.push(`${how}: Sims missing after the load: ${gone.join(', ')}`);
    if (drop > refDrop) bad.push(`${how}: ${drop} objects missing after the load, ${refDrop} in the unmodded game`);
    const stop = stopped(on, l).filter(n => !refStop.has(n));
    if (stop.length) bad.push(`${how}: household Sims do not go on with their interaction: ${stop.map(n => `${n} (${on.make.acts[n]} -> ${l.acts[n] ?? 'none'})`).join(', ')}`);
  }
  if (kept.resetOther > van.loads[0].resetOther) bad.push(`with the mod: ${kept.resetOther} other Sims start over, ${van.loads[0].resetOther} in the unmodded game`);
  if (offRemoved.resetOther + offRemoved.resetHh <= van.loads[0].resetOther + van.loads[0].resetHh) hollow.push('the save with the switch off restarts no more Sims than the unmodded game: nothing to compare');
  else if (offRemoved.resetOther > 0) { if (removed.resetOther >= offRemoved.resetOther) bad.push(`without the mod: ${removed.resetOther} other Sims start over, ${offRemoved.resetOther} with the switch off: no gain`); }
  lines.push(bad.length ? `verdict: FAIL: ${bad.join('; ')}` : hollow.length ? `no verdict: ${hollow.join('; ')}` : 'verdict: PASS');
  return { code: bad.length ? 1 : hollow.length ? 2 : 0, lines };
}

function selfCheck() {
  const log = (o: any = {}) => {
    const sims = Array.from({ length: o.sims ?? 30 }, (_, i) => ({ name: `S${i}`, interaction: `S${i}` in (o.acts ?? {}) ? o.acts[`S${i}`] : i < (o.busy ?? 25) ? 'Read' : null, active_household: i < 2 })).filter(s => !(o.gone ?? []).includes(s.name));
    const c = { resets_armed: o.armed ?? true, reset_household: o.hh ?? 0, reset_other: o.other ?? 0 };
    return `12:00:00 step save_census {}: ${JSON.stringify(c)}\n12:00:01 step sims_activity {}: ${JSON.stringify(sims)}\n12:00:02 step object_types {}: ${JSON.stringify({ total: o.objects ?? 500 })}\n`;
  };
  const van = arm('van', log({ armed: false }), log()), off = arm('off', log(), log({ hh: 1, other: 9 }), log());
  const on = (removed: any = {}, kept: any = {}, make: any = {}) => arm('on', log(make), log(removed), log(kept));
  const code = (x: Arm, v = van, f = off) => judge(v, f, x).code;
  assert.equal(code(on()), 0); assert.equal(code(on({ other: 8 })), 0, 'fewer restarts than with the switch off');
  assert.equal(code(on({ other: 9 })), 1, 'as many restarts as with the switch off'); assert.equal(code(on({ hh: 1 })), 1); assert.equal(code(on({}, { hh: 1 })), 1);
  assert.equal(code(on({}, { other: 1 })), 1, 'a restart with the mod');
  assert.equal(code(on({ hh: 1 }), arm('van', log(), log({ hh: 1 }))), 0, 'the unmodded game restarts that one too');
  assert.equal(code(on({ gone: ['S20'] })), 1); assert.equal(code(on({}, { gone: ['S20'] })), 1);
  const leaver = arm('van', log(), log({ gone: ['S20', 'S1'] }));
  assert.equal(code(on({ gone: ['S20'] }), leaver), 0, 'the unmodded game loses the same Sim'); assert.equal(code(on({ gone: ['S1'] }), leaver), 1, 'a household Sim is never excused');
  assert.equal(code(on({ objects: 499 })), 1); assert.equal(code(on({ objects: 499 }), arm('van', log(), log({ objects: 498 }))), 0); assert.equal(code(on({ objects: 501 })), 0);
  assert.equal(code(on({ objects: 499 }), arm('van', log(), log({ objects: 510 }))), 1, 'more objects in the reference excuse nothing');
  assert.equal(code(on(), van, arm('off', log(), log(), log())), 2, 'the switch-off save restarts nobody'); assert.equal(code(on({}, {}, { busy: 19 })), 2); assert.equal(code(on({}, {}, { busy: 20 })), 0);
  assert.equal(code(on({ hh: 1 }), van, arm('off', log(), log(), log())), 1, 'a fault counts in a hollow run too');
  assert.equal(code(on(), van, arm('off', log(), log({ hh: 1 }), log())), 0, 'only household Sims restarted with the switch off');
  assert.equal(code(on({ acts: { S0: 'Sleep' } })), 1, 'without the mod a household Sim is in another interaction'); assert.equal(code(on({}, { acts: { S1: null } })), 1, 'with the mod a household Sim stops');
  assert.equal(code(on({ acts: { S5: null } })), 0, 'an NPC that stops: not judged here'); assert.equal(code(on({ acts: { S0: 'Read' } }, {}, { acts: { S0: null } })), 0, 'idle at the save: nothing to go on with');
  assert.equal(code(on({ acts: { S0: 'Sleep' } }), arm('van', log(), log({ acts: { S0: 'Sleep' } }))), 0, 'the unmodded game does the same');
  assert.throws(() => arm('x', log(), log({ armed: false })), /not armed/); assert.throws(() => snap(log({ sims: 400 }), false), /cut at 400/);
  assert.throws(() => snap(log().replace(/step object_types.*/, ''), false), /found 0/); assert.throws(() => snap(log() + log(), false), /found 2/);
  assert.throws(() => snap(log().replace('"reset_other":0}', ''), false), 'a cut answer is no verdict');
  console.log('save-stackmap-verdict self-check ok');
}

if (import.meta.main) {
  const a = process.argv.slice(2);
  if (a.includes('--self-check')) selfCheck();
  else if (a.length !== 8) { console.error('usage: save-stackmap-verdict.ts <van make> <van load> <off make> <off removed> <off kept> <on make> <on removed> <on kept> | --self-check'); process.exit(2); }
  else {
    try {
      const t = a.map(x => readFileSync(x, 'utf8')), r = judge(arm('van', t[0], t[1]), arm('off', t[2], t[3], t[4]), arm('on', t[5], t[6], t[7]));
      console.log(r.lines.join('\n')); process.exit(r.code);
    } catch (e: any) { console.error(`no verdict: ${e.message}`); process.exit(2); }
  }
}
