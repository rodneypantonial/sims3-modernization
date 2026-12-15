// R12 venue gate repro verdict: a refusal of the gate, then a save right after it; the save's stack dump must hold no frame of a
// venue gate class, on the refused Sim's stack or on any other. Planned as the `--gate` mode of save-stackmap-verdict.ts once this
// branch is rebased onto the integration base that has it (same dump lines: SaveStackDump.cs / SaveStackMapCore.DumpFrame).
//   node tools/harness/venue-gate-verdict.ts <ts3native.log> [--arm pick|fallback]
//   node tools/harness/venue-gate-verdict.ts --self-check
// pick (default): PASS = at least one `venue-gate: refuse|far-take` line before the first dumped stack, the refused Sim's stack is in
//   the dump, and no dumped stack holds a frame of VnTestGate, VnRunGate, VnInst, VnQueue, VnRun or VnImmediate. Other frames of ours
//   (LoopIdleHook, BuRouteHook, ...) are listed, not judged: docs/1016 covers them.
// fallback (kCloudedVenueRunGate on, the negative control): PASS = at least one stack holds a VnRunGate frame (the dump can see the
//   frame the pick removes); none = NOT PROVEN (the town was too quiet at the save).
// Exit: 0 PASS, 1 FAIL, 2 NOT PROVEN (no refusal before the save, no dump, the refused Sim's stack missing, the dump cut).
// mutant: ["a gate frame passes","if (gateOn.length) bad.push","if (false) bad.push"]
// mutant: ["no refusal passes","if (!refused.length) hollow.push","if (false) hollow.push"]
// mutant: ["refused Sim without a stack passes","if (!mine.length) hollow.push","if (false) hollow.push"]
// mutant: ["a refusal after the save counts","l < firstStack","true"]
// mutant: ["fallback without its frame passes","if (!stacks.some(s => s.gate.some(n => /VnRunGate/.test(n)))) hollow.push","if (false) hollow.push"]
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

export const GATE = /^Ts3Fixes\.\S*\b(VnTestGate|VnRunGate|VnInst|VnQueue|VnRun|VnImmediate)\b/;
export const REFUSE = /venue-gate: (refuse|far-take) stage=(insert|test) why=(frozen|loading|far) sim=(.+) simid=0x([0-9A-F]{16}) lot=0x[0-9A-F]{16} ia=\S+/;
const FRAME = /savestackdump: #\d+ (\w+),.*? (?:instance|static) (.*?) ip=/;
const STACK = /savestackdump: stack \d+ task=(\w+) /;
const DUMP_MAX = 300; // kSdStacks in SaveStackDump.cs

export type Stack = { task: string; ours: string[]; gate: string[] };
export type Verdict = { code: 0 | 1 | 2; lines: string[] };

export function verdict(native: string, armName: 'pick' | 'fallback'): Verdict {
  const all = native.split(/\r?\n/), stacks: Stack[] = [], refused: { sim: string; id: string }[] = [];
  let names: string[] = [], firstStack = -1;
  all.forEach((x, l) => {
    const f = FRAME.exec(x), e = STACK.exec(x), r = REFUSE.exec(x);
    if (f) { names.push(f[2]!); if (firstStack < 0) firstStack = l; }
    if (e) { const ours = names.filter(n => /^Ts3Fixes\./.test(n)); stacks.push({ task: e[1]!.toLowerCase(), ours, gate: ours.filter(n => GATE.test(n)) }); names = []; }
    if (r && (firstStack < 0 || l < firstStack)) refused.push({ sim: r[4]!, id: BigInt('0x' + r[5]!).toString(16) });
  });
  const bad: string[] = [], hollow: string[] = [], info: string[] = [];
  if (!stacks.length) hollow.push('no stack dump in the log (savestackdump off, or no save)');
  if (stacks.length >= DUMP_MAX) hollow.push(`the dump is cut at ${DUMP_MAX} stacks`);
  if (armName === 'fallback') {
    if (!stacks.some(s => s.gate.some(n => /VnRunGate/.test(n)))) hollow.push('fallback: no VnRunGate frame on any stack (the dump did not catch a running interaction)');
  } else {
    if (!refused.length) hollow.push('no venue-gate refusal before the save');
    for (const s of stacks) { const gateOn = s.gate; if (gateOn.length) bad.push(`task ${s.task}: venue gate frame on the saved stack: ${gateOn.join(', ')}`); }
    for (const r of refused) {
      const mine = stacks.filter(s => s.task === r.id);
      if (!mine.length) hollow.push(`refused Sim ${r.sim} (${r.id}): no stack in the dump`);
      else info.push(`refused Sim ${r.sim}: frames of ours on its stack: ${mine[0]!.ours.length ? mine[0]!.ours.join(', ') : 'none'}`);
    }
  }
  const code = bad.length ? 1 : hollow.length ? 2 : 0;
  return { code, lines: [`venue-gate verdict (${armName}): ${['PASS', 'FAIL', 'NOT PROVEN'][code]}; stacks ${stacks.length}, refusals ${refused.length}`, ...bad.map(x => 'FAIL ' + x), ...hollow.map(x => 'NOT PROVEN ' + x), ...info] };
}

function selfCheck(): void {
  const fr = (i: number, n: string) => `ts3fixes: savestackdump: #${i} fits, ret=8 args=8 depth=1 area=0 params=0 instance ${n} ip=12`;
  const st = (i: number, t: string) => `ts3fixes: savestackdump: stack ${i} task=${t} frames=2, session: fits=4 off=0 unknown=0`;
  const ref = 'ts3fixes: venue-gate: refuse stage=test why=frozen sim=Bo Npc simid=0x0908001F824947A0 lot=0x6C11001C113080A0 ia=VisitCommunityLot';
  const clean = [ref, fr(0, 'Sims3.Gameplay.Actors.Sim.DoInteraction'), fr(1, 'Ts3Fixes.Fixes+LoopIdleHook.LoopIdle'), st(0, '908001f824947a0'), fr(0, 'Sims3.Gameplay.Actors.Sim.DoInteraction'), st(1, '1f')].join('\n');
  assert.equal(verdict(clean, 'pick').code, 0, 'clean save passes');
  assert.ok(verdict(clean, 'pick').lines.some(l => /LoopIdleHook/.test(l)), 'other frames of ours are listed');
  const gate = clean.replace('Ts3Fixes.Fixes+LoopIdleHook.LoopIdle', 'Ts3Fixes.Fixes+VnTestGate.RunTest');
  assert.equal(verdict(gate, 'pick').code, 1, 'a gate frame fails');
  assert.equal(verdict(clean.replace(ref, 'nothing'), 'pick').code, 2, 'no refusal = not proven');
  assert.equal(verdict([fr(0, 'X.Y'), st(0, '908001f824947a0'), ref].join('\n'), 'pick').code, 2, 'a refusal after the save does not count');
  assert.equal(verdict(clean.replace('task=908001f824947a0', 'task=2a'), 'pick').code, 2, 'refused Sim without a stack = not proven');
  assert.equal(verdict(ref, 'pick').code, 2, 'no dump = not proven');
  assert.equal(verdict(clean, 'fallback').code, 2, 'fallback without its frame = not proven');
  assert.equal(verdict(clean.replace('Ts3Fixes.Fixes+LoopIdleHook.LoopIdle', 'Ts3Fixes.Fixes+VnRunGate.RunInteractionWithoutCleanup'), 'fallback').code, 0, 'fallback sees its frame');
  assert.ok(REFUSE.test(ref) && !REFUSE.test(ref.replace('refuse stage=test', 'pass stage=test')), 'refusal regex');
  assert.ok(GATE.test('Ts3Fixes.Fixes+VnRunGate.RunInteractionWithoutCleanup') && !GATE.test('Ts3Fixes.Fixes+VnRunner.X') && !GATE.test('Sims3.Gameplay.VnQueue.X'), 'gate class regex');
  console.log('venue-gate-verdict self-check ok');
}

if (process.argv.includes('--self-check')) selfCheck();
else {
  const args = process.argv.slice(2), ai = args.indexOf('--arm'), armArg = ai >= 0 ? args[ai + 1] : 'pick';
  const file = args.find((a, i) => !a.startsWith('--') && (ai < 0 || i !== ai + 1));
  if (!file || (armArg !== 'pick' && armArg !== 'fallback')) { console.log('usage: node tools/harness/venue-gate-verdict.ts <ts3native.log> [--arm pick|fallback]'); process.exit(2); }
  const v = verdict(readFileSync(file, 'latin1'), armArg);
  for (const l of v.lines) console.log(l);
  process.exit(v.code);
}
