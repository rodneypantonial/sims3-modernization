// KindDeadlines cuts per KdExemptSeen arm, from ts3native.log (docs/249, household-scope proof):
//   node tools/harness/kd-arm-cuts.ts <ts3native.log> [--expect-on-zero]     --self-check
// The arm comes from the "KdExemptSeen switch now N" line (logged at the first job after a flip); a cut line is a
// "routefail job: ... cut (KindDeadlines" line, "seen" = its trailing flag, household = a follower a "gohere start" line named as an
// active-household Sim. --expect-on-zero: exit 1 when an on arm (mode 1) has any cut of a seen or household Sim (the household rule).
import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';

export type ArmCuts = Record<string, Record<string, number>>;
export function armCuts(lines: string[]): { flips: number[]; arms: ArmCuts } {
  const house = new Set<string>(), arms: ArmCuts = { '0': {}, '1': {} }, flips: number[] = [];
  for (const l of lines) { const m = l.match(/gohere start: .* follower ([0-9A-F]+), household \S+ active/); if (m) house.add(m[1]); }
  let mode = -1;
  for (const l of lines) {
    const f = l.match(/KdExemptSeen switch now (\d)/);
    if (f) { mode = Number(f[1]); flips.push(mode); continue; }
    if (mode < 0 || !/^routefail job:.*cut \(KindDeadlines/.test(l)) continue;
    const id = l.match(/follower ([0-9A-F]+)/)?.[1] ?? '';
    const key = `${house.has(id) ? 'household' : 'other'}/${/, seen$/.test(l.trim()) ? 'seen' : 'notseen'}`;
    arms[mode][key] = (arms[mode][key] ?? 0) + 1;
  }
  return { flips, arms };
}
// the household rule: with the switch on, no cut of a seen or household Sim
export const onArmViolations = (a: ArmCuts): number => Object.entries(a['1']).filter(([k]) => k.startsWith('household/') || k.endsWith('/seen')).reduce((n, [, v]) => n + v, 0);

if (process.argv.includes('--self-check')) {
  const log = ['gohere start: cmd 1 X follower AA, household H active selected', 'KdExemptSeen switch now 0 (cuts so far)',
    'routefail job: route 1, cut (KindDeadlines, mask 2), kind own Plan deadline 50 ms, follower AA, plan, seen',
    'routefail job: route 2, cut (KindDeadlines, mask 2), kind own Plan deadline 50 ms, follower BB, plan', 'KdExemptSeen switch now 1 (x)',
    'routefail job: route 3, cut (KindDeadlines, mask 2), kind own Plan deadline 50 ms, follower BB, plan'];
  const r = armCuts(log);
  assert.deepEqual(r.flips, [0, 1]);
  assert.deepEqual(r.arms['0'], { 'household/seen': 1, 'other/notseen': 1 });
  assert.deepEqual(r.arms['1'], { 'other/notseen': 1 });
  assert.equal(onArmViolations(r.arms), 0, 'an unseen townie cut on an on arm is the pass');
  log.push('routefail job: route 4, cut (KindDeadlines, mask 2), kind own Plan deadline 50 ms, follower AA, plan, seen');
  assert.equal(onArmViolations(armCuts(log).arms), 1, 'a household cut on an on arm is a fail');
  console.log('kd-arm-cuts self-check: PASS');
} else if (process.argv[2]) {
  const r = armCuts(readFileSync(process.argv[2], 'latin1').split('\n'));
  console.log(`flips ${r.flips.join(',')}\noff arms (mode 0): ${JSON.stringify(r.arms['0'])}\non arms (mode 1): ${JSON.stringify(r.arms['1'])}`);
  if (process.argv.includes('--expect-on-zero') && onArmViolations(r.arms)) { console.log(`FAIL: ${onArmViolations(r.arms)} seen or household cuts on an on arm`); process.exit(1); }
}
