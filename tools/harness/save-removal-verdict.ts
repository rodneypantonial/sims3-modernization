// Mod-removal save test: compares the save_census answers of one arm with the unmodded reference arm (docs/handoff/save-removal-1214.md).
//   node tools/harness/save-removal-verdict.ts <van make log> <van day log> <arm make log> <arm day log> [--expect-lost]
//   node tools/harness/save-removal-verdict.ts --self-check
// The logs are the queue's job logs (probe-out/queue/<queue>-<date>-<job>.log). Alarms are compared by the game's callback name:
// LOST = the count goes to 0, or the household's count falls, between the census before the save and the one right after the load,
// and the reference arm does not lose the same name. Names the reference never had are judged only when the household had them.
// --expect-lost (the released v0.3.4): PASS only when a household plant lost its growth alarm and the reference lost none.
// The judged load must have the counter for Sims that start over armed (queue job key "agentArm": "sim_gone_load"), else no verdict.
// Exit: 0 PASS, 1 FAIL, 2 no verdict (a census is missing or cut, or that counter was not armed).
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
// mutant: ["plants stopped growing not judged","if (xs > vs) bad.push('plants stopped growing');",""]
// mutant: ["lost names not judged","if (lost.length) bad.push(`${lost.length} alarm names lost`);",""]
// mutant: ["household plants without alarm not judged","if (noAlarm) bad.push('household plants without a growth alarm');",""]
// mutant: ["expect-lost needs no loss","if (noAlarm < 1) bad.push('the loss does not show');",""]
// mutant: ["reference loss not subtracted","known(n) ? !fell(van, n)","known(n) ? true"]
// mutant: ["partial household loss ignored","|| l[1] < b[1]",""]
// mutant: ["household reset not judged","if (x.loaded.reset_household)","if (false)"]
// mutant: ["unarmed reset count accepted","if (!x.loaded.resets_armed)","if (false)"]
// mutant: ["pregnancy without alarm not judged","if (x.loaded.household_pregnant_no_alarm) bad.push","if (false) bad.push"]
// mutant: ["double plants not judged","if (x.loaded.plants_double || x.day.plants_double)","if (false)"]
// mutant: ["gone plants not judged","if (x.loaded.household_plants < x.before.household_plants)","if (false)"]
// mutant: ["bad reference passes","if (van.before.household_plants < 1 ||","if (false ||"]
// mutant: ["still reference passes","if (vs >= van.loaded.plants.filter(p => p.household).length)","if (false)"]
// mutant: ["cut census accepted","return [JSON.parse(m[1]) as Census];","return [];"]

type Plant = { id: string; household: boolean; state_n: number; progress: number };
type Census = { household_plants: number; household_plants_no_alarm: number; plants_double: number; household_food_spoil_alarms: number; pregnant: { household: boolean; alarms: string[] }[];
  household_pregnant_no_alarm: number; resets_armed: boolean; reset_household: number; reset_other: number; plants: Plant[]; alarms: { by: Record<string, [number, number]> } };
export type Arm = { before: Census; loaded: Census; day: Census };

export function censuses(log: string): Census[] {
  return log.split(/\r?\n/).flatMap(l => {
    const m = /\bstep save_census \{[^}]*\}: (.*)$/.exec(l);
    if (!m) return [];
    if (!m[1].startsWith('{')) throw new Error(`save_census failed: ${m[1].slice(0, 200)}`);
    return [JSON.parse(m[1]) as Census]; // a cut line throws: no verdict
  });
}
export function arm(make: string, day: string): Arm {
  const a = censuses(make), b = censuses(day);
  if (a.length !== 1 || b.length !== 2) throw new Error(`need 1 census in the make log and 2 in the day log, found ${a.length} and ${b.length}`);
  return { before: a[0], loaded: b[0], day: b[1] };
}
const fell = (a: Arm, n: string) => {
  const b = a.before.alarms.by[n] ?? [0, 0], l = a.loaded.alarms.by[n] ?? [0, 0];
  return (b[0] > 0 && l[0] === 0) || l[1] < b[1];
};
export function lostNames(van: Arm, x: Arm) {
  const names = Object.keys(x.before.alarms.by).filter(n => fell(x, n)), known = (n: string) => van.before.alarms.by[n] !== undefined;
  return { lost: names.filter(n => known(n) ? !fell(van, n) : x.before.alarms.by[n][1] > 0), unjudged: names.filter(n => !known(n) && x.before.alarms.by[n][1] === 0) };
}
// household plants that did not grow at all over the day
export const stopped = (a: Arm) => a.loaded.plants.filter(p => p.household).filter(p => {
  const q = a.day.plants.find(y => y.id === p.id);
  return !q || (q.state_n === p.state_n && q.progress === p.progress);
}).length;

export function judge(van: Arm, x: Arm, expectLost = false): { pass: boolean; lines: string[] } {
  if (!x.loaded.resets_armed) throw new Error('the counter for Sims that start over (ObjectStackLoadFailed) was not armed before the load');
  const bad: string[] = [], lines: string[] = [], vs = stopped(van), xs = stopped(x), { lost, unjudged } = lostNames(van, x);
  if (van.before.household_plants < 1 || van.loaded.household_plants_no_alarm > 0 || van.day.household_plants_no_alarm > 0) bad.push('the reference arm itself has no plants or lost plant alarms: no comparison possible');
  if (vs >= van.loaded.plants.filter(p => p.household).length) bad.push('no reference plant grew (dormant?): growth not comparable');
  const noAlarm = Math.max(x.loaded.household_plants_no_alarm, x.day.household_plants_no_alarm);
  lines.push(`household plants without a growth alarm: ${x.loaded.household_plants_no_alarm} of ${x.loaded.household_plants} after the load, ${x.day.household_plants_no_alarm} after a day`,
    `household plants that did not grow in a day: ${xs} (reference ${vs})`, `alarm names lost: ${lost.length}${lost.length ? ': ' + lost.join(', ') : ''}`);
  if (unjudged.length) lines.push(`not judged (the reference never had them, no household alarm): ${unjudged.join(', ')}`);
  if (expectLost) { if (noAlarm < 1) bad.push('the loss does not show'); }
  else {
    if (noAlarm) bad.push('household plants without a growth alarm');
    if (x.loaded.plants_double || x.day.plants_double) bad.push('plants with two growth alarms');
    if (x.loaded.household_plants < x.before.household_plants) bad.push('household plants gone after the load');
    if (lost.length) bad.push(`${lost.length} alarm names lost`);
    if (xs > vs) bad.push('plants stopped growing');
    if (x.loaded.household_pregnant_no_alarm) bad.push('a household pregnancy without an alarm');
    if (x.loaded.reset_household) bad.push(`${x.loaded.reset_household} household Sims reset by the load`);
  }
  const none: string[] = [];
  if (!x.before.household_food_spoil_alarms) none.push('food');
  if (!x.before.pregnant.some(p => p.household && p.alarms.length)) none.push('pregnancy');
  lines.push(`resets by the load: household ${x.loaded.reset_household}, others ${x.loaded.reset_other} (reference ${van.loaded.resets_armed ? `${van.loaded.reset_household}, ${van.loaded.reset_other}` : 'not counted'})`);
  if (none.length) lines.push(`not covered by this run: ${none.join(', ')}`);
  lines.push(bad.length ? `verdict: FAIL: ${bad.join('; ')}` : 'verdict: PASS');
  return { pass: !bad.length, lines };
}

function selfCheck() {
  const c = (o: any = {}): Census => ({ household_plants: 2, household_plants_no_alarm: 0, plants_double: 0, household_food_spoil_alarms: 1, pregnant: [{ household: true, alarms: ['Pregnancy.HourlyCallback'] }], household_pregnant_no_alarm: 0,
    resets_armed: true, reset_household: 0, reset_other: 0, plants: [1, 2].map(i => ({ id: `${i}`, household: true, state_n: 1, progress: 0.1 })), alarms: { by: { 'Plant.EvaluatePlantGrowth': [9, 2], 'Town.Once': [1, 0] } }, ...o });
  const grown = { plants: [1, 2].map(i => ({ id: `${i}`, household: true, state_n: 2, progress: 0 })) }, noOnce = { alarms: { by: { 'Plant.EvaluatePlantGrowth': [9, 2] } } };
  const line = (x: Census) => `12:00:00 step save_census {}: ${JSON.stringify(x)}\n`;
  const van = arm('x\n' + line(c()), line(c(noOnce)) + line(c(grown)));
  const ok = arm(line(c()), line(c(noOnce)) + line(c(grown)));
  assert.ok(judge(van, ok).pass, 'a one-time alarm that ends in both arms is no loss');
  const gone = arm(line(c()), line(c({ household_plants_no_alarm: 2, alarms: { by: { 'Town.Once': [1, 0] } } })) + line(c({ household_plants_no_alarm: 2 })));
  assert.ok(!judge(van, gone).pass); assert.ok(judge(van, gone, true).pass); assert.ok(!judge(van, ok, true).pass, '--expect-lost needs the loss');
  assert.deepEqual(lostNames(van, gone).lost, ['Plant.EvaluatePlantGrowth']); assert.equal(stopped(gone), 2);
  const part = { ...ok, loaded: c({ alarms: { by: { 'Plant.EvaluatePlantGrowth': [8, 1] } } }) };
  assert.deepEqual(lostNames(van, part).lost, ['Plant.EvaluatePlantGrowth'], 'one household alarm of two is a loss');
  const own = (h: number) => ({ ...ok, before: c({ alarms: { by: { 'X.New': [1, h] } } }), loaded: c({ alarms: { by: {} } }) });
  assert.deepEqual(lostNames(van, own(1)).lost, ['X.New']); assert.deepEqual(lostNames(van, own(0)), { lost: [], unjudged: ['X.New'] });
  assert.ok(!judge(van, { ...ok, loaded: c({ ...noOnce, reset_household: 1 }) }).pass, 'a household Sim that starts over');
  for (const lost of [false, true]) assert.throws(() => judge(van, { ...(lost ? gone : ok), loaded: c({ ...(lost ? { household_plants_no_alarm: 2 } : noOnce), resets_armed: false }) }, lost), /not armed/);
  assert.ok(!judge(gone, ok).pass, 'a reference with losses gives no pass');
  assert.throws(() => censuses('step save_census {}: {"household_plants":2,"al'), 'a cut line is no census');
  assert.throws(() => arm(line(c()), line(c())), /found 1 and 1/);
  assert.ok(!judge({ ...van, day: c(noOnce) }, ok).pass, 'a reference whose plants all stand still gives no pass');
  assert.ok(!judge(van, part).pass, 'a lost alarm name alone fails');
  const empty = arm(line(c({ household_plants: 0 })), line(c(noOnce)) + line(c(grown)));
  assert.ok(!judge(empty, ok).pass, 'a reference without plants gives no pass');
  assert.ok(!judge(van, { ...ok, day: c({ ...grown, plants_double: 1 }) }).pass, 'two growth alarms');
  assert.ok(!judge(van, { ...ok, loaded: c({ ...noOnce, household_pregnant_no_alarm: 1 }) }).pass, 'pregnancy without alarm');
  assert.ok(!judge(van, { ...ok, loaded: c({ ...noOnce, household_plants: 1 }) }).pass, 'plants gone');
  assert.ok(!judge(van, { ...ok, day: c(noOnce) }).pass, 'plants that did not grow');
  assert.ok(!judge(van, { ...ok, loaded: c({ household_plants_no_alarm: 1 }) }).pass, 'plant without alarm');
  console.log('save-removal-verdict self-check ok');
}

if (import.meta.main) {
  const a = process.argv.slice(2), f = a.filter(x => !x.startsWith('--'));
  if (a.includes('--self-check')) selfCheck();
  else if (f.length !== 4) { console.error('usage: save-removal-verdict.ts <van make log> <van day log> <arm make log> <arm day log> [--expect-lost] | --self-check'); process.exit(2); }
  else {
    try {
      const t = f.map(x => readFileSync(x, 'utf8')), r = judge(arm(t[0], t[1]), arm(t[2], t[3]), a.includes('--expect-lost'));
      console.log(r.lines.join('\n')); process.exit(r.pass ? 0 : 1);
    } catch (e: any) { console.error(`no verdict: ${e.message}`); process.exit(2); }
  }
}
