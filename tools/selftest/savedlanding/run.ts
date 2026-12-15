// docs/1016 §9: a stack saved by v0.3.4 or older must still load, and no venue hook may sit on a yielding method except the run
// gate VnRunGate on InteractionInstance.RunInteractionWithoutCleanup (merge clouding-1216-main: the gate must refuse runs, so
// with kCloudedVenues on a saved stack can hold its frame; open design question for Rodney, docs/handoff/clouding-1216-main.md).
//   node tools/selftest/savedlanding/run.ts                     source checks and their mutants
//   node tools/selftest/savedlanding/run.ts --dll <file> ...    also the built Ts3Fixes.dll or ts3fixes.package: the landing
//                                                               place has the IL checksum the old builds wrote into saves,
//                                                               no other method has it, and the hooks go in only with the switch
//   ... --dll <file> ... --old <v0.3.4 package> ...             also: the hook frame those builds wrote names a method of the new DLL
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { writeFileSync, mkdtempSync } from 'node:fs';
import assert from 'node:assert/strict';
import { decodeAll, loadStandalone, rva, tokenText } from '../../managed-callgraph.ts';
import { s3saImages } from '../../extract-assemblies.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
// the checksum v0.3.4 wrote for VnInst + RunInteractionWithoutCleanup (read from the built package, printed by --print)
export const LANDING_SUM = 0xb74c8414;
// hooks every build up to v0.3.4 had in, now only with kCloudedVenues: class, hook method, the game's class and method
const OLD_HOOKS = [
  ['VnQueue', 'InsertHook', 'InteractionQueue', 'InsertInteraction'], ['VnService', 'CreateHook', 'Service', 'CreateSituation'],
  ['VnServiceSit', 'RouteHook', 'ServiceSituation', 'DoRouteToLot'], ['VnSim', 'SetLotHook', 'Sim', 'InternalOnSetLotCurrent'],
  ['VnRealEstate', 'ForSaleHook', 'Sims3.Gameplay.UI.RealEstateModel', 'GetPropertiesForSale'], ['VnGig', 'ShowHook', 'Gig', 'PrepareVenueForShow'],
];
const GATE = 'Patch(typeof(InteractionInstance), "RunInteractionWithoutCleanup", Type.EmptyTypes, typeof(VnRunGate), "RunHook", "RunOrig")';
const LANDING = `        public class VnInst
        {
            public bool RunInteractionWithoutCleanup()
            {
                try { InteractionInstance ii = (InteractionInstance)(object)this; VnDest(VnLotOf(ii.Target), "run " + ii.GetType().Name); } catch (Exception) { }
                return RunOrig();
            }
            public bool RunHook() { return RunInteractionWithoutCleanup(); }
            public bool RunOrig() { return ((InteractionInstance)(object)this).RunInteractionWithoutCleanup(); }
        }
`;

// GetMethodChecksum: FNV-1 over the IL without metadata tokens (tools/il-checksum.ts, shared with tools/selftest/ssremap)
import { ilSum } from '../../il-checksum.ts';
export { ilSum };

type Dll = { old: Map<string, number>; vn: Map<string, number>; frame: Map<string, string>; dup: (sum: number) => string[]; hookUsers: string[]; apply: string[]; tuning?: string };
function bodies(file: string): Dll {
  let dll = file, tuning: string | undefined;
  if (!/\.dll$/i.test(file)) {
    const img = s3saImages(file).map((i) => i.img).find((b) => b && b.includes(Buffer.from('VnInst')));
    assert(img, `${file}: no assembly with VnInst`);
    dll = join(mkdtempSync(join(tmpdir(), 'savedlanding-')), 'Ts3Fixes.dll');
    writeFileSync(dll, img);
    tuning = /<kCloudedVenues value="(\w+)"/.exec(readFileSync(file, 'latin1'))?.[1];
  }
  const a = loadStandalone(dll, 'Ts3Fixes'), vn = new Map<string, number>(), old = new Map<string, number>(), all: [string, number][] = [];
  const frame = new Map<string, string>(), hookUsers: string[] = [], apply: string[] = [];
  for (const m of a.methods) {
    if (!m.rva) continue;
    const p = rva(a, m.rva), tiny = (a.buf[p] & 3) === 2;
    const at = tiny ? p + 1 : p + (a.buf.readUInt16LE(p) >> 12) * 4, len = tiny ? a.buf[p] >> 2 : a.buf.readUInt32LE(p + 4);
    const sum = ilSum(a.buf.subarray(at, at + len)), ins = decodeAll(a.buf, at, len).ins;
    for (const i of ins) if (i.op === 0xd0 && /\+Vn(Run|RunGate|Immediate|Inst|Queue|Service|ServiceSit|Sim|RealEstate|Gig)$/.test(tokenText(a, i.tok))) hookUsers.push(`${m.name} ${tokenText(a, i.tok).split('+').pop()}`);
    if (m.name === 'ApplyVnInst') for (const i of ins.slice(0, 3)) apply.push(i.op.toString(16) + (i.tok ? ' ' + tokenText(a, i.tok).split('::').pop() : ''));
    all.push([`${m.type.full}.${m.name}`, sum]);
    for (const [c, h] of OLD_HOOKS) if (m.name === h && m.type.full.endsWith('+' + c)) old.set(c, sum);
    if (m.type.name === 'VnInst' || m.type.full.endsWith('+VnInst')) { vn.set(m.name, sum); frame.set(m.name, `${m.type.full}::${m.name}(${m.params})`); }
  }
  return { old, vn, frame, hookUsers, apply, tuning, dup: (sum) => all.filter(([, s]) => s === sum).map(([n]) => n) };
}

type Src = { venues: string; fixes: string; audit: string };
export function check(s: Src): string[] {
  const bad: string[] = [], code = s.venues.replace(/\/\/.*$/gm, '');
  if (!s.venues.includes(LANDING)) bad.push('the landing place VnInst changed: class, method name and body are frozen');
  if (/typeof\(VnInst\)/.test(code)) bad.push('VnInst is installed again');
  if (/Patch\([^;]*"(RunInteractionWithoutCleanup|RunInteraction|Run|StartInteraction)"/.test(code.replace(GATE, ''))) bad.push('a venue hook other than the run gate VnRunGate sits on a method that yields');
  if (code.split(GATE).length !== 2 || !/static void ApplyVnInst\(\)\s*\{\s*if \(!Instantiator\.kCloudedVenues\) return;\s*TunedLog\("kCloudedVenues", Patch\(typeof\(InteractionInstance\), "RunInteractionWithoutCleanup", Type\.EmptyTypes, typeof\(VnRunGate\), "RunHook", "RunOrig"\)/.test(code))
    bad.push('the run gate VnRunGate must go in once, first in ApplyVnInst, only with kCloudedVenues on');
  // honest row: the gate yields, so only its stub keeps a saved frame landing
  if (!/^VnRunGate\.RunHook,InteractionInstance,RunInteractionWithoutCleanup,CloudedVenues\.cs,RunOrig,yes,/m.test(s.audit)) bad.push('VnRunGate.RunHook: swap-stack-audit.csv must list it as yielding, with its stub RunOrig');
  if (!/GetMethod\("RunInteractionWithoutCleanup", Type\.EmptyTypes\);\s*if \(ran != null\) sStubs\.Add\(ran\);/.test(code)) bad.push('the old stub frame has no landing place: sStubs needs RunInteractionWithoutCleanup');
  const always = code.slice(code.indexOf('static void ApplyCloudedVenues('), code.indexOf('static void VnOldFrame(')), on = code.slice(code.indexOf('static void ApplyVnInst('), code.indexOf('public class VnRun'));
  if (/\bPatch\(/.test(always)) bad.push('ApplyCloudedVenues must not install a hook: it runs with the switch off too');
  for (const [c, h, t, m] of OLD_HOOKS) {
    if (!on.includes(`Patch(typeof(${t}), "${m}", `) || !on.includes(`typeof(${c}), "${h}", "${h.replace('Hook', 'Orig')}")`)) bad.push(`${c}: not installed with the switch on`);
    if (!always.includes(`VnOldFrame(typeof(${t}), "${m}");`)) bad.push(`${c}: the game's frame below an old hook frame has no landing place`);
  }
  if (!/foreach \(MethodInfo m in owner\.GetMethods\(kSsAll\)\) if \(m\.Name == method\) \{ sStubs\.Add\(m\);/.test(code)) bad.push('VnOldFrame must put the game method in sStubs');
  const tuned = s.fixes.slice(s.fixes.indexOf('internal static void ApplyTuned('), s.fixes.indexOf('static void TunedLog('));
  if (!/^\s*ApplyVnInst\(\);/m.test(tuned) || s.fixes.split(/^\s*ApplyVnInst\(\);/m).length !== 2) bad.push('ApplyVnInst must run once, in ApplyTuned (Apply cannot read the package tuning)');
  const part = (a: string, b: string) => code.slice(code.indexOf(a), code.indexOf(b));
  if (!/public bool RunHook\(\)[\s\S]*\} catch \(Exception\) \{ \}\s*return RunOrig\(\);\s*\}\s*public bool RunOrig\(\) \{ return false; \}/.test(part('public class VnRunGate', 'public class VnQueue')))
    bad.push('VnRunGate.RunHook: a refusal returns before it, otherwise always the game code');
  return bad;
}

const rd = (f: string) => readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8').replace(/\r\n/g, '\n');
const src: Src = { venues: rd('CloudedVenues.cs'), fixes: rd('Fixes.cs'), audit: readFileSync(join(ROOT, 'docs', 'data', 'swap-stack-audit.csv'), 'utf8').replace(/\r\n/g, '\n') };
const args = process.argv.slice(2);
if (args[0] === '--print') {
  for (const f of args.slice(1)) for (const [n, s] of bodies(f).vn) console.log(`${n} 0x${s.toString(16)} ${f}`);
  process.exit(0);
}
assert.deepEqual(check(src), []);

// FNV sample by hand: nop, call <token>, ret: the token and the last byte do not count
const il = (tok: number) => Buffer.from([0x00, 0x28, tok, 0, 0, 0x0a, 0x2a]);
assert.equal(ilSum(il(1)), ((Math.imul(Math.imul(0x50c5d1e, 0x1000193) ^ 0, 0x1000193) ^ 0x28) >>> 0));
assert.equal(ilSum(il(1)), ilSum(il(9)));
assert.notEqual(ilSum(Buffer.from([0x01, 0x28, 1, 0, 0, 0x0a, 0x2a])), ilSum(il(1)));

const mut: [string, keyof Src, string, string][] = [
  ['landing body edited', 'venues', 'return RunOrig();', 'bool r = RunOrig(); return r;'],
  ['landing renamed', 'venues', 'public bool RunInteractionWithoutCleanup()', 'public bool RunLanding()'],
  ['old hook name dropped', 'venues', 'public bool RunHook()', 'public bool RunHook2()'],
  ['old stub name dropped', 'venues', 'public bool RunOrig()', 'public bool RunOrig2()'],
  ['landing class renamed', 'venues', 'public class VnInst', 'public class VnInst2'],
  ['another venue hook on the yielding method', 'venues', 'typeof(VnRunGate), "RunHook"', 'typeof(VnQueue), "RunHook"'],
  ['gate on the method that leaves a conversation', 'venues', '"RunInteractionWithoutCleanup", Type.EmptyTypes, typeof(VnRunGate)', '"StartInteraction", Type.EmptyTypes, typeof(VnRunGate)'],
  ['old class installed', 'venues', 'typeof(VnRunGate)', 'typeof(VnInst)'],
  ['gate installed twice', 'venues', '            sVnGigLot = ', '            Patch(typeof(InteractionInstance), "RunInteractionWithoutCleanup", Type.EmptyTypes, typeof(VnRunGate), "RunHook", "RunOrig");\n            sVnGigLot = '],
  ['yielding gate listed as safe', 'audit', 'CloudedVenues.cs,RunOrig,yes,InteractionInstance::RunInteractionWithoutCleanup', 'CloudedVenues.cs,RunOrig,no,InteractionInstance::RunInteractionWithoutCleanup'],
  ['gate skips the game code', 'venues', 'catch (Exception) { }\n                return RunOrig();\n            }\n            public bool RunOrig() { return false; }', 'catch (Exception) { }\n                return true;\n            }\n            public bool RunOrig() { return false; }'],
  ['installed with the switch off', 'venues', 'if (!Instantiator.kCloudedVenues) return;', ''],
  ['old stub frame dropped', 'venues', 'sStubs.Add(ran)', 'ran.ToString()'],
  ['old hook installed with the switch off', 'venues', 'VnOldFrame(typeof(Gig), "PrepareVenueForShow");', 'VnOldFrame(typeof(Gig), "PrepareVenueForShow");\n            Patch(typeof(Gig), "PrepareVenueForShow", typeof(VnGig), "ShowHook", "ShowOrig");'],
  ['game frame below an old hook dropped', 'venues', '            VnOldFrame(typeof(InteractionQueue), "InsertInteraction");\n', ''],
  ['game frames never in the table', 'venues', 'sStubs.Add(m); n++;', 'n++;'],
  ['old hook never installed', 'venues', 'typeof(VnQueue), "InsertHook"', 'typeof(VnSim), "InsertHook"'],
  ['never installed', 'fixes', '            ApplyVnInst();', '            //'],
  ['installed before the tuning', 'fixes', '            ApplyCloudedVenues();', '            ApplyVnInst();\n            ApplyCloudedVenues();'],
];
for (const [name, f, a, b] of mut) {
  assert(src[f].includes(a), `mutant text gone: ${name}`);
  assert(check({ ...src, [f]: src[f].replace(a, () => b) }).length > 0, `mutant lives: ${name}`);
}

const list = (k: string) => { const i = args.indexOf(k); if (i < 0) return []; const r = args.slice(i + 1), e = r.findIndex((x) => x.startsWith('--')); return e < 0 ? r : r.slice(0, e); };
const dlls = list('--dll'), olds = list('--old').map((f) => ({ f, b: bodies(f) }));
assert(!olds.length || dlls.length, '--old needs --dll');
const LAND = 'RunInteractionWithoutCleanup';
for (const f of dlls) {
  const b = bodies(f), sum = b.vn.get(LAND);
  assert.equal(sum, LANDING_SUM, `${f}: landing checksum 0x${sum?.toString(16)}, saves hold 0x${LANDING_SUM.toString(16)}`);
  // a save that names the game's class finds it by checksum alone, and SsRemap refuses a checksum two methods share
  assert.deepEqual(b.dup(LANDING_SUM).length, 1, `${f}: checksum shared by ${b.dup(LANDING_SUM).join(', ')}`);
  // switch off = not installed: one method names the hook classes, it starts with the switch test, and the package has it off
  assert.deepEqual(b.hookUsers.sort(), ['VnRunGate', ...OLD_HOOKS.map(([c]) => c)].sort().map((c) => `ApplyVnInst ${c}`), `${f}: who installs the venue hooks`);
  assert.deepEqual(b.apply, ['7e kCloudedVenues', '2d', '2a'], `${f}: ApplyVnInst must return first when the switch is off`);
  if (b.tuning !== undefined || !/\.dll$/i.test(f)) assert.equal(b.tuning, 'False', `${f}: kCloudedVenues in the package tuning`);
  // a frame of the old hook holds the class, the game's method name (the swap gave the hook the target's header) and the checksum
  for (const [c, h] of OLD_HOOKS) {
    const s = b.old.get(c)!;
    assert.equal(b.dup(s).length, 1, `${f}: checksum of ${c}.${h} shared by ${b.dup(s).join(', ')}`);
    for (const o of olds) assert.equal(s, o.b.old.get(c), `${f}: ${c}.${h} must keep the IL ${o.f} wrote into saves`);
  }
  for (const o of olds) {
    const was = o.b.frame.get('RunHook');
    assert.equal(o.b.vn.get('RunHook'), LANDING_SUM, `${o.f}: the old hook's checksum`);
    assert.equal(b.frame.get(LAND), was?.replace('::RunHook(', `::${LAND}(`), `${f}: the class and signature ${o.f} wrote`);
  }
  console.log(`${f}: landing checksum 0x${sum!.toString(16)} unique, hooks only with the switch, ${olds.length} old build(s) land`);
}
console.log(`savedlanding: source ok, ${mut.length} mutants caught${dlls.length ? ', dll ok' : ''}`);
