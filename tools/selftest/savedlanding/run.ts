// docs/1016 §9: a saved Sim stack must not hold a frame of the venue hook, and a stack saved by v0.3.4 or older must still load.
//   node tools/selftest/savedlanding/run.ts                     source checks and their mutants
//   node tools/selftest/savedlanding/run.ts --dll <file> ...    also the built Ts3Fixes.dll or ts3fixes.package: the landing
//                                                               place has the IL checksum the old builds wrote into saves
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { writeFileSync, mkdtempSync } from 'node:fs';
import assert from 'node:assert/strict';
import { decodeAll, loadStandalone, rva } from '../../managed-callgraph.ts';
import { s3saImages } from '../../extract-assemblies.ts';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
// the checksum v0.3.4 wrote for VnInst + RunInteractionWithoutCleanup (read from the built package, printed by --print)
export const LANDING_SUM = 0xb74c8414;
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

// GetMethodChecksum 0xD83680 (1.67) [verified]: FNV-1 over the IL without metadata tokens; the last byte is never read
export function ilSum(il: Buffer): number {
  let h = 0x50c5d1e;
  for (const i of decodeAll(il, 0, il.length).ins) {
    if (il.length - i.at <= 1) break;
    const end = i.tok ? i.next - 4 : i.next;
    for (let p = i.at; p < end; p++) h = (Math.imul(h, 0x1000193) ^ il[p]) >>> 0;
  }
  return h;
}

function bodies(file: string): { vn: Map<string, number>; dup: (sum: number) => string[] } {
  let dll = file;
  if (!/\.dll$/i.test(file)) {
    const img = s3saImages(file).map((i) => i.img).find((b) => b && b.includes(Buffer.from('VnInst')));
    assert(img, `${file}: no assembly with VnInst`);
    dll = join(mkdtempSync(join(tmpdir(), 'savedlanding-')), 'Ts3Fixes.dll');
    writeFileSync(dll, img);
  }
  const a = loadStandalone(dll, 'Ts3Fixes'), vn = new Map<string, number>(), all: [string, number][] = [];
  for (const m of a.methods) {
    if (!m.rva) continue;
    const p = rva(a, m.rva), tiny = (a.buf[p] & 3) === 2;
    const at = tiny ? p + 1 : p + (a.buf.readUInt16LE(p) >> 12) * 4, len = tiny ? a.buf[p] >> 2 : a.buf.readUInt32LE(p + 4);
    const sum = ilSum(a.buf.subarray(at, at + len));
    all.push([`${m.type.full}.${m.name}`, sum]);
    if (m.type.name === 'VnInst' || m.type.full.endsWith('+VnInst')) vn.set(m.name, sum);
  }
  return { vn, dup: (sum) => all.filter(([, s]) => s === sum).map(([n]) => n) };
}

type Src = { venues: string; fixes: string };
export function check(s: Src): string[] {
  const bad: string[] = [], code = s.venues.replace(/\/\/.*$/gm, '');
  if (!s.venues.includes(LANDING)) bad.push('the landing place VnInst changed: class, method name and body are frozen');
  if (/typeof\(VnInst\)/.test(code)) bad.push('VnInst is installed again');
  if (/Patch\([^;]*"(RunInteractionWithoutCleanup|RunInteraction|Run)"/.test(code)) bad.push('a venue hook sits on a method that yields');
  if (!/static void ApplyVnInst\(\)\s*\{\s*if \(!Instantiator\.kCloudedVenues\) return;\s*TunedLog\("kCloudedVenues", Patch\(typeof\(InteractionInstance\), "StartInteraction", Type\.EmptyTypes, typeof\(VnStart\), "StartHook", "StartOrig"\)/.test(code))
    bad.push('VnStart must go in only with kCloudedVenues on');
  if (!/GetMethod\("RunInteractionWithoutCleanup", Type\.EmptyTypes\);\s*if \(ran != null\) sStubs\.Add\(ran\);/.test(code)) bad.push('the old stub frame has no landing place: sStubs needs RunInteractionWithoutCleanup');
  const tuned = s.fixes.slice(s.fixes.indexOf('internal static void ApplyTuned('), s.fixes.indexOf('static void TunedLog('));
  if (!/^\s*ApplyVnInst\(\);/m.test(tuned) || s.fixes.split(/^\s*ApplyVnInst\(\);/m).length !== 2) bad.push('ApplyVnInst must run once, in ApplyTuned (Apply cannot read the package tuning)');
  const hook = code.slice(code.indexOf('public void StartHook()'), code.indexOf('public void StartOrig()'));
  if (!/VnDest\(VnLotOf\(ii\.Target\)[^}]*\} catch \(Exception\) \{ \}\s*StartOrig\(\);/.test(hook)) bad.push('StartHook: page in, then always the game code');
  return bad;
}

const rd = (f: string) => readFileSync(join(ROOT, 'mods', 'ts3fixes', 'src', f), 'utf8').replace(/\r\n/g, '\n');
const src: Src = { venues: rd('CloudedVenues.cs'), fixes: rd('Fixes.cs') };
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
  ['hook back on the yielding method', 'venues', '"StartInteraction", Type.EmptyTypes', '"RunInteractionWithoutCleanup", Type.EmptyTypes'],
  ['old class installed', 'venues', 'typeof(VnStart)', 'typeof(VnInst)'],
  ['installed with the switch off', 'venues', 'if (!Instantiator.kCloudedVenues) return;', ''],
  ['old stub frame dropped', 'venues', 'sStubs.Add(ran)', 'ran.ToString()'],
  ['page-in after the game code', 'venues', 'catch (Exception) { }\n                StartOrig();', 'catch (Exception) { }'],
  ['never installed', 'fixes', '            ApplyVnInst();', '            //'],
  ['installed before the tuning', 'fixes', '            ApplyCloudedVenues();', '            ApplyVnInst();\n            ApplyCloudedVenues();'],
];
for (const [name, f, a, b] of mut) {
  assert(src[f].includes(a), `mutant text gone: ${name}`);
  assert(check({ ...src, [f]: src[f].replace(a, () => b) }).length > 0, `mutant lives: ${name}`);
}

const di = args.indexOf('--dll');
for (const f of di < 0 ? [] : args.slice(di + 1)) {
  const b = bodies(f), sum = b.vn.get('RunInteractionWithoutCleanup');
  assert.equal(sum, LANDING_SUM, `${f}: landing checksum 0x${sum?.toString(16)}, saves hold 0x${LANDING_SUM.toString(16)}`);
  // a save that names the game's class finds it by checksum alone, and SsRemap refuses a checksum two methods share
  assert.deepEqual(b.dup(LANDING_SUM).length, 1, `${f}: checksum shared by ${b.dup(LANDING_SUM).join(', ')}`);
  console.log(`${f}: landing checksum 0x${sum!.toString(16)} ok`);
}
console.log(`savedlanding: source ok, ${mut.length} mutants caught${di < 0 ? '' : ', dll ok'}`);
