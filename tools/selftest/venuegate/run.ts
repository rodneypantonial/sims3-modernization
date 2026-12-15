// Offline self-check of the R12 venue gate: the pure decision (mods/ts3fixes/src/VenueGateCore.cs), the shape of the hook sketch
// (CloudedVenueGate.cs: no sleep on the gate path, nothing of ours after EA's body, the household predicate) and the log line regex.
//   node tools/selftest/venuegate/run.ts [--mutate]
// --mutate: each rule and shape branch is broken once; every mutant must be caught.
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const read = (f: string) => readFileSync(join(SRC, f), 'latin1');

function rules(core: string, tag: string): { ok: boolean; text: string } {
  const coreFile = join(out, `venuegate-core-${tag}.cs`);
  writeFileSync(coreFile, core, 'latin1');
  const exe = join(out, `venuegate-test-${tag}.exe`);
  execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`,
    join(import.meta.dirname, 'VenueGateTest.cs'), coreFile], { stdio: 'inherit' });
  try { return { ok: true, text: execFileSync(exe, [], { encoding: 'utf8' }) }; }
  catch (e: any) { return { ok: false, text: String(e.stdout ?? '') }; }
}

function body(s: string, sig: string): string {
  const i = s.indexOf(sig);
  if (i < 0) return '';
  let d = 0;
  const j = s.indexOf('{', i);
  for (let k = j; k < s.length; k++) { if (s[k] === '{') d++; else if (s[k] === '}' && --d === 0) return s.slice(j, k + 1); }
  return '';
}
const SLEEPS = /Simulator\.Sleep|SpiWaitLoaded|TgHold\(|WaitForExitReason|YieldIfPossible|RunInteractionWithoutCleanup\(\)/;
export function shape(g: string): string[] {
  const f: string[] = [];
  const hook = body(g, 'public bool TestHook(');
  if (!hook) f.push('VnTestGate.TestHook missing');
  if (!/return TestOrig\(ii\);\s*\/\/[^\n]*\r?\n\s*\}$/.test(hook)) f.push('TestHook: `return TestOrig(ii);` must be its last statement (nothing of ours after EA\'s body)');
  if (!hook.includes('VgGate(ii, VenueGateCore.kStageTest)) return false;')) f.push('TestHook: a refusal returns false before EA\'s body');
  for (const fn of ['static int VgDecide(', 'static bool VgGate(', 'static void VgRun(', 'public bool TestHook(']) {
    const b = body(g, fn);
    if (!b) f.push(fn + ' missing');
    else if (SLEEPS.test(b)) f.push(fn + ' must not sleep or wait (a sleeping frame is what the gate must not leave)');
  }
  const dec = body(g, 'static int VgDecide(');
  if (!dec.includes('f.Player = IsPlayerSim(a);')) f.push('VgDecide: scope must be IsPlayerSim (household, selected, unknown)');
  if (/\bHouseholdExempt\(|\bHouseholdLift\(/.test(g)) f.push('a refusal is a cut: HouseholdExempt / HouseholdToo must not decide it');
  if (!dec.includes('HhLinkedNpc(a, ii)')) f.push('VgDecide: an NPC in a household plan counts as household');
  if (!dec.includes('f.TargetPlayer = ts != null && IsPlayerSim(ts);')) f.push('VgDecide: a household target counts as household');
  if (!dec.includes('VenueGateCore.Decide(f, out why)')) f.push('VgDecide must decide through the core');
  const apply = body(g, 'static void ApplyVenueGateTuned(');
  if (!apply.includes('if (!Instantiator.kCloudedVenues) return;')) f.push('the gate must sit behind kCloudedVenues');
  if (!apply.includes('if (Instantiator.kCloudedVenueRunGate)')) f.push('VnRunGate must stay behind its own switch (fallback, off)');
  if (!body(g, 'static void VgRun(').includes('RcSliceFlushLot(vl, "run");')) f.push('VgRun must flush a frozen or re-clouding lot (the vanilla path)');
  return f;
}

let bad = 0;
const fail = (m: string) => { console.log('FAIL ' + m); bad++; };
const core = read('VenueGateCore.cs'), gate = read('CloudedVenueGate.cs');

const r = rules(core, 'base');
process.stdout.write(r.text.split('\n').filter((l) => !l.startsWith('LINE ')).join('\n'));
if (!r.ok) fail('rules');
for (const m of shape(gate)) fail(m);
if (!/^#if VENUE_GATE_SKETCH\r?\n/.test(gate)) fail('the sketch stays out of the build until the rebase (#if VENUE_GATE_SKETCH)');

// the refusal line, for the repro's logRequire and the verdict
const lines = r.text.split(/\r?\n/).filter((l) => l.startsWith('LINE ')).map((l) => l.slice(5));
export const RE_REFUSE = /venue-gate: (refuse|far-take) stage=(insert|test) why=(frozen|loading|far) sim=.+ simid=0x([0-9A-F]{16}) lot=0x[0-9A-F]{16} ia=\S+/;
const cases: [RegExp, string, boolean][] = [
  [RE_REFUSE, lines[0] ?? '', true],
  [RE_REFUSE, lines[1] ?? '', false],
  [RE_REFUSE, 'venue-gate: pass stage=test why=household sim=Ann Lee simid=0x0908001F82494700 lot=0x6C11001C113080A0 ia=VisitCommunityLot', false],
];
if (lines.length !== 2) fail('expected 2 LINE outputs, got ' + lines.length);
for (const [re, l, want] of cases) if (re.test(l) !== want) fail(`regex ${re} on "${l}" should be ${want}`);

if (process.argv.includes('--mutate')) {
  const ruleMut: [string, string, string][] = [
    ['household refused', 'if (HouseholdScope(f)) { why = kWhyHousehold; return kPass; }', ''],
    ['linked NPC not household', 'return f.Player || f.Linked || f.TargetPlayer || f.UserDirected;', 'return f.Player || f.TargetPlayer || f.UserDirected;'],
    ['household target not household', 'return f.Player || f.Linked || f.TargetPlayer || f.UserDirected;', 'return f.Player || f.Linked || f.UserDirected;'],
    ['player click not household', 'return f.Player || f.Linked || f.TargetPlayer || f.UserDirected;', 'return f.Player || f.Linked || f.TargetPlayer;'],
    ['run stage refuses', 'if (f.Stage == kStageRun || f.NoTestStage) { why = kWhyNoTest; return kPageIn; }', 'if (f.NoTestStage) { why = kWhyNoTest; return kPageIn; }'],
    ['no-test run refuses', 'if (f.Stage == kStageRun || f.NoTestStage) { why = kWhyNoTest; return kPageIn; }', 'if (f.Stage == kStageRun) { why = kWhyNoTest; return kPageIn; }'],
    ['loop unbounded', 'if (f.RefusedBefore >= kMaxRefuse) { why = kWhyLoop; return kPageIn; }', ''],
    ['loop cap off by one', 'f.RefusedBefore >= kMaxRefuse', 'f.RefusedBefore > kMaxRefuse'],
    ['frozen passes', 'if (f.Frozen) { why = kWhyFrozen; return kRefuse; }', ''],
    ['loading passes', 'if (f.Loading) { why = kWhyLoading; return kRefuse; }', ''],
    ['insert takes into far', 'if (f.Stage == kStageInsert) { why = kWhyFar; return kPass; }', ''],
    ['switch off still gates', 'if (!f.On) return kPass;', ''],
    ['memo window ignored', 't.RemoveAll(delegate (int m) { return nowMin - m >= kWindowMin; });', ''],
    ['memo unbounded', 'if (mOrder.Count >= kMax) { mBySim.Remove(mOrder[0]); mOrder.RemoveAt(0); }', ''],
    ['memo done ignored', 'if (mBySim.TryGetValue(sim, out l)) l.Remove(lot);', ''],
  ];
  for (const [n, a, b] of ruleMut) {
    if (!core.includes(a)) { fail('mutant anchor missing: ' + n); continue; }
    if (rules(core.replace(a, b), 'mut').ok) fail('mutant survived: ' + n);
    else console.log('mutant caught: ' + n);
  }
  const srcMut: [string, string, string][] = [
    ['scope by HouseholdExempt', 'f.Player = IsPlayerSim(a);', 'f.Player = HouseholdExempt(a);'],
    ['linked NPC dropped', 'f.Linked = !f.Player && HhLinkedNpc(a, ii);', 'f.Linked = false;'],
    ['work after EA\'s body', 'return TestOrig(ii);   // last statement', 'bool r = TestOrig(ii); VgRun(ii); return r;   // last statement'],
    ['a wait in the gate', 'Sim a = ii.InstanceActor as Sim;\n            if (why ==', 'Sim a = ii.InstanceActor as Sim; TgHold(a, vl, "x");\n            if (why =='],
    ['refusal runs EA\'s body', 'VgGate(ii, VenueGateCore.kStageTest)) return false;', 'VgGate(ii, VenueGateCore.kStageTest)) TestOrig(ii);'],
    ['gate without the venue switch', 'if (!Instantiator.kCloudedVenues) return;   // same switch', '   // same switch'],
    ['fallback always on', 'if (Instantiator.kCloudedVenueRunGate)', 'if (true)'],
    ['no flush at run', 'RcSliceFlushLot(vl, "run");', ''],
  ];
  for (const [n, a, b] of srcMut) {
    const g = gate.replace(/\r\n/g, '\n');
    if (!g.includes(a)) { fail('mutant anchor missing: ' + n); continue; }
    if (shape(g.replace(a, b)).length === 0) fail('mutant survived: ' + n);
    else console.log('mutant caught: ' + n);
  }
}

if (bad) process.exit(1);
console.log('venuegate wiring ok');
