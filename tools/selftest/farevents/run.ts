// Offline self-check of the far-events interface (docs/1064 F0a): FarEventCore.cs (pure, seeded state(t)) with hand
// mutants, then source rules (all switches default off, stubs answer "as today"). Windows csc, or TS3_CSC (csc-shim).
//   node tools/selftest/farevents/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const read = (...p: string[]) => readFileSync(join(ROOT, ...p), 'latin1');
const fail = (m: string) => { console.error('FAIL ' + m); process.exit(1); };
const core = read('mods', 'ts3fixes', 'src', 'FarEventCore.cs');
const run = (cs: string, name: string, quiet: boolean) => {
  const src = join(out, name + '.cs'), exe = join(out, name + '.exe');
  writeFileSync(src, cs, 'latin1');
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', '/nowarn:649', `/out:${exe}`, src, join(import.meta.dirname, 'FarEventCoreTest.cs')], { stdio: 'inherit' });
  execFileSync(exe, [], { stdio: quiet ? 'pipe' : 'inherit' });
};
run(core, 'farevents-core', false);

const mutants: [string, string, string][] = [
  ['seed ignores the world', 'Mix(0, world)', 'Mix(0, 0)'],
  ['seed ignores the start', 'unchecked((ulong)start)', '0'],
  ['state ignores the seed', 'Mix(r.Seed, ids[i])', 'Mix(0, ids[i])'],
  ['no arrival window', 'Math.Max(0, t.ArriveMin * t.Minute) + 1', '1'],
  ['no leaving window', 'Math.Max(0, t.LeaveMin * t.Minute) + 1', '1'],
  ['never ends', 'now >= r.End ?', 'now > r.End ?'],
  ['ignores slots', 'unchecked((ulong)slot) + 2', '2'],
  ['draw ignores weights', 'x >= Math.Max(0, t.Weight[k])', 'x >= 99'],
  ['household may always be held', 'return now < r.Start - leadTicks;', 'return true;'],
  ['roll ignores the seed', 'Mix(r.Seed, 0x526F6C6CUL)', 'Mix(0, 0x526F6C6CUL)'],
  ['roll ignores the salt', 'unchecked((ulong)salt)', '0'],
  ['every sub clashes', 'return a == b || a < 0 || b < 0;', 'return true;'],
  ['wildcard never clashes', 'return a == b || a < 0 || b < 0;', 'return a == b;'],
  ['null table throws', 'if (t == null) t = kNoTable;', ''],
  ['negative window', 'Math.Max(0, t.ArriveMin * t.Minute)', 't.ArriveMin * t.Minute'],
  ['short activity list', 'Math.Min(t.Activity.Length, t.Weight.Length)', 't.Weight.Length'],
  ['lead edge', 'now < r.Start - leadTicks', 'now <= r.Start - leadTicks'],
  ['ended may be held', 'if (r.Phase == FevPhase.Ended) return false;', ''],
];
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) fail('mutant text gone: ' + name);
  let lived = true;
  try { run(core.replace(from, to), 'farevents-mutant', true); } catch { lived = false; }
  if (lived) fail('mutant survived: ' + name);
}

const src = (f: string) => read('mods', 'ts3fixes', 'src', f);
const fx = src('Fixes.cs'), fe = src('FarEvent.cs'), inst = src('Instantiator.cs');
const bf = read('tools', 'setup', 'build-fixes.ts'), ph = read('mods', 'ts3agent', 'src', 'plugin', 'Handlers', 'PatchHandlers.cs');
for (const s of ['', 'Wedding', 'Festival', 'NpcParty', 'PlayerParty', 'Show', 'Crowd', 'School', 'Misc', 'Trouble', 'Gather', 'Guests', 'Night', 'Future', 'Hold', 'Recloud']) {
  const k = s ? 'kFarEv' + s : 'kFarEvents', n = s ? 'farev' + s.toLowerCase() : 'farevents';
  if (!inst.includes(`public static bool ${k} = false;`)) fail(k + ' default is not false in Instantiator.cs');
  if (!bf.includes(`<${k} value="False" />`)) fail(k + ' is not False in build-fixes.ts');
  if (!fx.includes(`case "${n}": return Instantiator.${k};`)) fail('no ShortcutOn case ' + n);
  if (!ph.includes(`"${n}"`)) fail(n + ' missing in PatchHandlers names');
}
if (!/\n\s+ApplyFarEvents\(\);/.test(fx.slice(fx.indexOf('internal static void ApplyTuned(')))) fail('ApplyFarEvents is not called from ApplyTuned');
// the stub answers that keep the game as it is (F0b replaces them, and this block, with real bodies)
for (const a of ['FevHolds(ulong lot) { return false; }', 'FevOnView(ulong lot) { return false; }', 'FevHh(FevRec r) { return true; }', 'FevTaking(ulong simId) { return false; }'])
  if (!fe.includes(a)) fail('stub changed: ' + a);
// docs/1067 lanes: new kind, its switch, and the hook-only lanes gated by their own switch
// mutant: ["alien switch", "case FevKind.Alien: return \"farevnight\";", ""]
// mutant: ["hold lanes ungated", "if (ShortcutOn(\"farevhold\"))", "if (true)"]
for (const a of ["case FevKind.Alien: return \"farevnight\";", "FevNightRegister(all);", "if (ShortcutOn(\"farevfuture\"))", "if (ShortcutOn(\"farevhold\"))", "static void FevClaim(ulong simId, long until) { }"])
  if (!fe.includes(a)) fail("lane wiring changed: " + a);
console.log(`farevents ok (${mutants.length} mutants killed, switches default off)`);
