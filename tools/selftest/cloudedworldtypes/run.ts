// Offline self-check of clouded lever 3, the world-type rules (mods/ts3fixes/src/CloudedWorldTypesCore.cs, docs/370 §45).
// Windows (.NET Framework csc).
//   node tools/selftest/cloudedworldtypes/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const test = join(import.meta.dirname, 'CloudedWorldTypesTest.cs');
const exe = join(out, 'cloudedworldtypes-test.exe');
execFileSync(CSC, ['/nologo', '/optimize+', '/platform:x86', '/langversion:5', `/out:${exe}`, test, join(SRC, 'CloudedWorldTypesCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

// wiring by source text (the game DLLs are not loadable here): mark, live scan, pin, replay and the switch
const fail = (m: string) => { console.log('FAIL ' + m); process.exit(1); };
const born = readFileSync(join(SRC, 'CloudedBorn.cs'), 'utf8'), cen = readFileSync(join(SRC, 'CloudedCensus.cs'), 'utf8');
const glue = readFileSync(join(SRC, 'CloudedWorldTypes.cs'), 'utf8'), inst = readFileSync(join(SRC, 'Instantiator.cs'), 'utf8');
if (!inst.includes('[Tunable] public static bool kCloudedWorldTypes = false;')) fail('kCloudedWorldTypes must exist, default off');
if (!glue.includes('ShortcutOn("cloudedborn") && Instantiator.kCloudedWorldTypes')) fail('lever must need cloudedborn');
if (!born.includes('bool spawnerQuiet = CwtSpawnerQuiet(future);')) fail('mark spawner rule not from CloudedWorldTypes');
if (!born.includes('CldFacts(f, lot, null, active, cam, sims, refs, refsKnown, CwtFutureRefuses(future, lot))')) fail('mark rule 12 not per lot');
if (!born.includes('CloudedWorldTypes.FutureRefuses(future, CwtOn(), sCwtHooked, lot.IsResidentialLot)')) fail('live scan rule 12 differs from the mark (would page every future lot in)');
if (!born.includes('CbWorldStartReplay(lot, k.Flags); CwtReplay(lot);')) fail('arrival-pass replay must follow the world-start replay');
if (!born.includes('ApplyCloudedWorldTypes();')) fail('hook not applied');
if (!cen.includes('string cwt = CwtPin(g);')) fail('mark pin must ask CwtPin first');
const hook = glue.slice(glue.indexOf('public void PassHook()'));
if (!(hook.indexOf('WorldStateDirty') < hook.indexOf('PassOrig();'))) fail('dirty flag must be read before EA clears it');
if (!(hook.indexOf('sCwtBornAtPass[') < hook.indexOf('PassOrig();'))) fail('born set must be taken before the pass');
const rep = glue.slice(glue.indexOf('static void CwtReplay('), glue.indexOf('public class CwtHook'));
if (!(rep.indexOf('"meteor"') < rep.indexOf('lot.CleanUpForMoving()'))) fail('replay order: meteor dispose before CleanUpForMoving (EA order)');
if (!rep.includes('m.LotCurrent == lot') || !rep.includes('r.LotCurrent == lot') || !rep.includes('!r.Collected')) fail('replay must stay on the paged lot, uncollected rocks only');

// mutations: each must turn the selftest red
const core = readFileSync(join(SRC, 'CloudedWorldTypesCore.cs'), 'utf8');
const mutants: [string, string, string][] = [
  ['residential lifted', 'return !FutureOn(future, on, hooked) || residential;', 'return !FutureOn(future, on, hooked);'],
  ['vacation quiet', 'return !vacation && !warnings &&', 'return !warnings &&'],
  ['future quiet without lever', '(!future || FutureOn(future, on, hooked))', 'true'],
  ['cause-effect spawner not pinned', 'if (ceSpawner) return kPinCauseEffect;', ''],
  ['replay ignores page-in before pass', 'if (!bornAtPass || pass < 1) return 0;', 'if (pass < 1) return 0;'],
  ['dystopia disposes meteors', 'return pass == 1 ? kReplayClean | kReplayMeteor : kReplayClean;', 'return kReplayClean | kReplayMeteor;'],
];
let killed = 0;
for (const [name, from, to] of mutants) {
  if (!core.includes(from)) fail('mutant anchor missing: ' + name);
  const mf = join(out, 'CloudedWorldTypesCore.mutant.cs'), me = join(out, 'cloudedworldtypes-mutant.exe');
  writeFileSync(mf, core.replace(from, to));
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${me}`, test, mf], { stdio: 'ignore' });
  try { execFileSync(me, [], { stdio: 'ignore' }); console.log('FAIL mutant survived: ' + name); } catch { killed++; }
}
if (killed !== mutants.length) process.exit(1);
console.log(`mutations killed ${killed}/${mutants.length}`);
