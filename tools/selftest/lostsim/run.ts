// Offline self-check of the lost-Sim list (mods/ts3fixes/src/LostSimCore.cs, LostSim.cs). Windows (.NET Framework csc).
//   node tools/selftest/lostsim/run.ts
import { execFileSync, CSC } from '../csc-shim.ts';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..', '..', '..');
const SRC = join(ROOT, 'mods', 'ts3fixes', 'src');
const out = join(ROOT, 'build', 'selftest');
mkdirSync(out, { recursive: true });
const exe = join(out, 'lostsim-test.exe');
execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${exe}`, join(import.meta.dirname, 'LostSimTest.cs'), join(SRC, 'LostSimCore.cs')], { stdio: 'inherit' });
execFileSync(exe, [], { stdio: 'inherit' });

const src = (f: string) => readFileSync(join(SRC, f), 'latin1').replace(/\r/g, '');
const shapes = (patch: Record<string, string> = {}): [string, boolean][] => {
  const get = (f: string) => patch[f] ?? src(f);
  const born = get('CloudedBorn.cs'), loaded = born.indexOf('static void CbWorldLoaded(');
  return [
    ['noted at the end of DsBeforeSave', get('DesimSave.cs').includes('LsRecord(hhLost, n.Lost, desc);')],
    ['noted when DsBeforeSave throws', /noSim = DsBeforeSave\(travel, kind\); \} catch \(Exception x\) \{[^\n]*LsRecordThrown\(\);/.test(get('CloudedSaveBarrier.cs'))],
    ['written only after a good non-travel save', born.includes('if (r == 0 && !travel) try { LsWrite(); }')],
    ['load hook runs with clouding off too', born.indexOf('LsWorldLoaded();', loaded) > 0 && born.indexOf('LsWorldLoaded();', loaded) < born.indexOf('if (!CbLive()) return;', loaded)],
    ['switch ON by default', get('Instantiator.cs').includes('kLostSimKeep = true;') && get('Fixes.cs').includes('case "lostsimkeep": return Instantiator.kLostSimKeep;')],
  ];
};
let bad = 0;
for (const [name, ok] of shapes()) if (!ok) { bad++; console.log(`FAIL ${name}`); }
console.log(`lostsim source: ${shapes().length} checks, ${bad} FAIL`);

// mutants: the source shapes, then the pure decisions against the compiled test
const wiring: [string, string, string][] = [
  ['DesimSave.cs', 'LsRecord(hhLost, n.Lost, desc);', ''],
  ['CloudedSaveBarrier.cs', 'LsRecordThrown();', ''],
  ['CloudedBorn.cs', 'if (r == 0 && !travel) try { LsWrite(); }', 'try { LsWrite(); }'],
  ['CloudedBorn.cs', 'try { LsWorldLoaded(); }', 'try { }'],
  ['Instantiator.cs', 'kLostSimKeep = true;', 'kLostSimKeep = false;'],
];
const core: [string, string][] = [
  ['if (hasSim || gone) return kDrop;', 'if (gone) return kDrop;'],
  ['if (hasSim || gone) return kDrop;', 'if (hasSim) return kDrop;'],
  ['if (away) return kKept;', ''],
  ['return make() ? kBuilt : kFailed;', 'make(); return kBuilt;'],
  ['if (!hasSim(id)) r.Add(id);', 'r.Add(id);'],
  ['catch (Exception) { r.Add(id); }', 'catch (Exception) { }'],
  ['travelling || moving ? "1 "', 'travelling ? "1 "'],
  ['live && !travelling && household && !udPending', 'live && household && !udPending'],
  ['live && !travelling && household && !udPending', 'live && !travelling && household'],
  ['(noted && readable)', 'noted'],
];
let killed = 0;
for (const [f, a, b] of wiring) {
  const t = src(f);
  if (t.includes(a) && shapes({ [f]: t.replace(a, b) }).some(([, ok]) => !ok)) killed++; else console.log(`FAIL mutant lives: ${f} ${a}`);
}
const mutated = join(out, 'LostSimCore.mutant.cs'), mexe = join(out, 'lostsim-mutant.exe');
for (const [a, b] of core) {
  const t = src('LostSimCore.cs');
  if (!t.includes(a)) { console.log(`FAIL mutant text gone: ${a}`); continue; }
  writeFileSync(mutated, t.replace(a, b));
  execFileSync(CSC, ['/nologo', '/platform:x86', '/langversion:5', `/out:${mexe}`, join(import.meta.dirname, 'LostSimTest.cs'), mutated], { stdio: 'ignore' });
  try { execFileSync(mexe, [], { stdio: 'ignore' }); console.log(`FAIL mutant lives: ${a}`); } catch { killed++; }
}
console.log(`lostsim mutants killed ${killed}/${wiring.length + core.length}`);
process.exit(bad || killed < wiring.length + core.length ? 1 : 0);
